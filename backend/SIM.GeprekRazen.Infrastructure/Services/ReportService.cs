using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Domain.Enums;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

internal sealed record ReportPeriod(
    DateOnly StartDate,
    DateOnly EndDate,
    DateTime StartUtc,
    DateTime EndExclusiveUtc);

internal sealed record FinancialTotals(
    decimal Revenue,
    decimal Cogs,
    decimal OperatingExpenses,
    decimal WasteAndStaffMealCost)
{
    public decimal GrossProfit => Revenue - Cogs;
    public decimal NetProfit => GrossProfit - OperatingExpenses - WasteAndStaffMealCost;
}

public sealed class ReportService(AppDbContext dbContext) : IReportService
{
    private static readonly TimeSpan BusinessOffset = TimeSpan.FromHours(7);

    public async Task<DashboardReportResponse> GetDashboardAsync(
        Guid? branchId,
        DateOnly? startDate,
        DateOnly? endDate,
        bool includeFinancials,
        CancellationToken cancellationToken)
    {
        var period = CreatePeriod(startDate, endDate);
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(BusinessOffset).DateTime);
        var todayPeriod = CreatePeriod(today, today);
        var periodBounds = ToBounds(period);
        var todayBounds = ToBounds(todayPeriod);

        var completedOrders = ApplyBranch(
            dbContext.Orders.AsNoTracking()
                .Where(order => order.Status == OrderStatus.COMPLETED
                    && order.CreatedAt >= periodBounds.StartUtc
                    && order.CreatedAt < periodBounds.EndExclusiveUtc),
            branchId);
        var periodRevenue = await completedOrders.SumAsync(
            order => (decimal?)order.TotalAmount,
            cancellationToken) ?? 0;
        var totalOrders = await completedOrders.CountAsync(cancellationToken);
        var uncostedOrderCount = await completedOrders.CountAsync(
            order => order.HasUncostedItems,
            cancellationToken);
        var activeOpenShifts = await ApplyBranch(
                dbContext.DailyShifts.AsNoTracking()
                    .Where(shift => shift.Status == DailyShiftStatus.OPEN),
                branchId)
            .CountAsync(cancellationToken);

        decimal? periodCogs = null;
        decimal? todayCogs = null;
        decimal? periodNetProfit = null;
        decimal? todayNetProfit = null;
        IReadOnlyList<LowStockAlertResponse> lowStockAlerts = Array.Empty<LowStockAlertResponse>();
        IReadOnlyList<TopSellingProductResponse> topProducts = Array.Empty<TopSellingProductResponse>();

        if (includeFinancials)
        {
            var periodTotals = await GetFinancialTotalsAsync(periodBounds, branchId, cancellationToken);
            var todayTotals = await GetFinancialTotalsAsync(todayBounds, branchId, cancellationToken);
            periodRevenue = periodTotals.Revenue;
            periodCogs = periodTotals.Cogs;
            todayCogs = todayTotals.Cogs;
            periodNetProfit = periodTotals.NetProfit;
            todayNetProfit = todayTotals.NetProfit;
            lowStockAlerts = await GetLowStockAlertsAsync(branchId, cancellationToken);
            topProducts = await GetTopProductsAsync(periodBounds, branchId, cancellationToken);
        }

        var todayRevenue = await ApplyBranch(
                dbContext.Orders.AsNoTracking()
                    .Where(order => order.Status == OrderStatus.COMPLETED
                        && order.CreatedAt >= todayBounds.StartUtc
                        && order.CreatedAt < todayBounds.EndExclusiveUtc),
                branchId)
            .SumAsync(order => (decimal?)order.TotalAmount, cancellationToken) ?? 0;
        var dailyRevenueTrend = await GetDailyRevenueTrendAsync(periodBounds, branchId, cancellationToken);

        return new DashboardReportResponse(
            period.StartDate,
            period.EndDate,
            branchId,
            includeFinancials,
            todayRevenue,
            periodRevenue,
            todayCogs,
            periodCogs,
            todayNetProfit,
            periodNetProfit,
            totalOrders,
            uncostedOrderCount,
            activeOpenShifts,
            lowStockAlerts,
            topProducts,
            dailyRevenueTrend);
    }

    public async Task<ProfitLossReportResponse> GetProfitLossAsync(
        Guid? branchId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var period = CreatePeriod(startDate, endDate);
        var bounds = ToBounds(period);
        var orders = ApplyBranch(
            dbContext.Orders.AsNoTracking()
                .Where(order => order.Status == OrderStatus.COMPLETED
                    && order.CreatedAt >= bounds.StartUtc
                    && order.CreatedAt < bounds.EndExclusiveUtc),
            branchId);

        var revenue = await orders.SumAsync(order => (decimal?)order.TotalAmount, cancellationToken) ?? 0;
        var totalCogs = await orders.SumAsync(order => (decimal?)order.TotalCogs, cancellationToken) ?? 0;
        var uncostedOrderCount = await orders.CountAsync(order => order.HasUncostedItems, cancellationToken);
        var orderTypeTotals = await orders
            .GroupBy(order => order.OrderType)
            .Select(group => new
            {
                OrderType = group.Key,
                Count = group.Count(),
                Revenue = group.Sum(order => order.TotalAmount)
            })
            .ToListAsync(cancellationToken);
        var paymentTotals = await orders
            .GroupBy(order => order.PaymentMethod)
            .Select(group => new
            {
                PaymentMethod = group.Key,
                Count = group.Count(),
                Revenue = group.Sum(order => order.TotalAmount)
            })
            .ToListAsync(cancellationToken);

        var expenses = ApplyBranch(
            dbContext.Expenses.AsNoTracking()
                .Where(expense => expense.ExpenseDate >= bounds.StartUtc
                    && expense.ExpenseDate < bounds.EndExclusiveUtc),
            branchId);
        var expenseTotals = await expenses
            .GroupBy(expense => expense.Category)
            .Select(group => new { Category = group.Key, Amount = group.Sum(expense => expense.Amount) })
            .ToListAsync(cancellationToken);

        var stockCosts = ApplyBranch(
            dbContext.StockMovements.AsNoTracking()
                .Where(movement => movement.CreatedAt >= bounds.StartUtc
                    && movement.CreatedAt < bounds.EndExclusiveUtc
                    && (movement.MovementType == StockMovementType.WASTE_SPOILAGE
                        || movement.MovementType == StockMovementType.STAFF_MEAL)),
            branchId);
        var stockCostTotals = await stockCosts
            .GroupBy(movement => movement.MovementType)
            .Select(group => new
            {
                MovementType = group.Key,
                Cost = group.Sum(movement => Math.Abs(movement.Quantity) * movement.UnitCost)
            })
            .ToListAsync(cancellationToken);

        var dailySalesRows = await orders
            .GroupBy(order => new
            {
                LocalDate = order.CreatedAt.AddHours(7).Date,
                order.BranchId,
                BranchName = order.Branch.Name
            })
            .Select(group => new
            {
                group.Key.LocalDate,
                group.Key.BranchId,
                group.Key.BranchName,
                Count = group.Count(),
                Revenue = group.Sum(order => order.TotalAmount)
            })
            .OrderBy(row => row.LocalDate)
            .ThenBy(row => row.BranchName)
            .ToListAsync(cancellationToken);

        var revenueByOrderType = Enum.GetValues<OrderType>()
            .Select(type =>
            {
                var totals = orderTypeTotals.SingleOrDefault(value => value.OrderType == type);
                return new RevenueByOrderTypeResponse(type, totals?.Count ?? 0, totals?.Revenue ?? 0);
            })
            .ToList();
        var revenueByPaymentMethod = Enum.GetValues<OrderPaymentMethod>()
            .Select(method =>
            {
                var totals = paymentTotals.SingleOrDefault(value => value.PaymentMethod == method);
                return new RevenueByPaymentMethodResponse(method, totals?.Count ?? 0, totals?.Revenue ?? 0);
            })
            .ToList();
        var expenseBreakdown = Enum.GetValues<ExpenseCategory>()
            .Select(category => new ExpenseCategoryBreakdownResponse(
                category,
                expenseTotals.SingleOrDefault(value => value.Category == category)?.Amount ?? 0))
            .ToList();
        var stockCostBreakdown = new[]
            {
                StockMovementType.WASTE_SPOILAGE,
                StockMovementType.STAFF_MEAL
            }
            .Select(type => new StockCostBreakdownResponse(
                type,
                stockCostTotals.SingleOrDefault(value => value.MovementType == type)?.Cost ?? 0))
            .ToList();

        var totalExpenses = expenseBreakdown.Sum(item => item.Amount);
        var wasteAndStaffMealCost = stockCostBreakdown.Sum(item => item.Cost);
        var grossProfit = revenue - totalCogs;
        var grossMarginPercentage = revenue == 0
            ? 0
            : decimal.Round(grossProfit / revenue * 100, 2, MidpointRounding.AwayFromZero);

        return new ProfitLossReportResponse(
            period.StartDate,
            period.EndDate,
            branchId,
            revenue,
            revenueByOrderType,
            revenueByPaymentMethod,
            totalCogs,
            grossProfit,
            grossMarginPercentage,
            uncostedOrderCount,
            totalExpenses,
            expenseBreakdown,
            wasteAndStaffMealCost,
            stockCostBreakdown,
            grossProfit - totalExpenses - wasteAndStaffMealCost,
            dailySalesRows.Select(row => new DailySalesSummaryResponse(
                    DateOnly.FromDateTime(row.LocalDate),
                    row.BranchId,
                    row.BranchName,
                    row.Count,
                    row.Revenue))
                .ToList());
    }

    public async Task<DiscrepanciesReportResponse> GetDiscrepanciesAsync(
        Guid? branchId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var period = CreatePeriod(startDate, endDate);
        var bounds = ToBounds(period);
        var shifts = await ApplyBranch(
                dbContext.DailyShifts.AsNoTracking()
                    .Include(shift => shift.Branch)
                    .Include(shift => shift.OpenedByUser)
                    .Include(shift => shift.ClosedByUser)
                    .Where(shift => shift.ClosedAt.HasValue
                        && shift.ClosedAt.Value >= bounds.StartUtc
                        && shift.ClosedAt.Value < bounds.EndExclusiveUtc
                        && shift.CashDifference != 0),
                branchId)
            .OrderByDescending(shift => shift.ClosedAt)
            .ToListAsync(cancellationToken);

        var opnameItems = await ApplyBranch(
                dbContext.StockOpnameItems.AsNoTracking()
                    .Include(item => item.StockOpname)
                    .ThenInclude(opname => opname.Branch)
                    .Include(item => item.StockOpname)
                    .ThenInclude(opname => opname.User)
                    .Include(item => item.RawMaterial)
                    .ThenInclude(material => material.Unit)
                    .Where(item => item.StockOpname.OpnameDate >= bounds.StartUtc
                        && item.StockOpname.OpnameDate < bounds.EndExclusiveUtc
                        && item.Difference != 0),
                branchId)
            .OrderByDescending(item => item.StockOpname.OpnameDate)
            .ThenBy(item => item.RawMaterial.Name)
            .ToListAsync(cancellationToken);

        return new DiscrepanciesReportResponse(
            period.StartDate,
            period.EndDate,
            branchId,
            shifts.Select(shift => new ShiftCashDiscrepancyResponse(
                    shift.Id,
                    shift.BranchId,
                    shift.Branch.Name,
                    UtcDateTime.ToOffset(shift.OpenedAt),
                    UtcDateTime.ToOffset(shift.ClosedAt!.Value),
                    shift.OpenedByUser.FullName,
                    shift.ClosedByUser?.FullName,
                    shift.ExpectedCash,
                    shift.ActualCash,
                    shift.CashDifference,
                    shift.Notes))
                .ToList(),
            opnameItems.Select(item => new StockOpnameDiscrepancyResponse(
                    item.StockOpnameId,
                    item.StockOpname.BranchId,
                    item.StockOpname.Branch.Name,
                    UtcDateTime.ToOffset(item.StockOpname.OpnameDate),
                    item.RawMaterialId,
                    item.RawMaterial.Name,
                    item.RawMaterial.Unit.Name,
                    item.SystemStock,
                    item.PhysicalStock,
                    item.Difference,
                    item.Reason,
                    item.StockOpname.User.FullName))
                .ToList());
    }

    private async Task<FinancialTotals> GetFinancialTotalsAsync(
        ReportPeriod bounds,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var orders = ApplyBranch(
            dbContext.Orders.AsNoTracking()
                .Where(order => order.Status == OrderStatus.COMPLETED
                    && order.CreatedAt >= bounds.StartUtc
                    && order.CreatedAt < bounds.EndExclusiveUtc),
            branchId);
        var revenue = await orders.SumAsync(order => (decimal?)order.TotalAmount, cancellationToken) ?? 0;
        var cogs = await orders.SumAsync(order => (decimal?)order.TotalCogs, cancellationToken) ?? 0;
        var operatingExpenses = await ApplyBranch(
                dbContext.Expenses.AsNoTracking()
                    .Where(expense => expense.ExpenseDate >= bounds.StartUtc
                        && expense.ExpenseDate < bounds.EndExclusiveUtc),
                branchId)
            .SumAsync(expense => (decimal?)expense.Amount, cancellationToken) ?? 0;
        var wasteCost = await ApplyBranch(
                dbContext.StockMovements.AsNoTracking()
                    .Where(movement => movement.CreatedAt >= bounds.StartUtc
                        && movement.CreatedAt < bounds.EndExclusiveUtc
                        && (movement.MovementType == StockMovementType.WASTE_SPOILAGE
                            || movement.MovementType == StockMovementType.STAFF_MEAL)),
                branchId)
            .SumAsync(
                movement => (decimal?)(Math.Abs(movement.Quantity) * movement.UnitCost),
                cancellationToken) ?? 0;
        return new FinancialTotals(revenue, cogs, operatingExpenses, wasteCost);
    }

    private async Task<IReadOnlyList<TopSellingProductResponse>> GetTopProductsAsync(
        ReportPeriod bounds,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var items = dbContext.OrderItems.AsNoTracking()
            .Where(item => item.Order.Status == OrderStatus.COMPLETED
                && item.Order.CreatedAt >= bounds.StartUtc
                && item.Order.CreatedAt < bounds.EndExclusiveUtc);
        if (branchId.HasValue)
        {
            items = items.Where(item => item.Order.BranchId == branchId.Value);
        }
        var topProducts = await items
            .GroupBy(item => new { item.ProductId, item.Product.Name })
            .Select(group => new
            {
                group.Key.ProductId,
                ProductName = group.Key.Name,
                QuantitySold = group.Sum(item => item.Quantity),
                Revenue = group.Sum(item => item.Subtotal)
            })
            .OrderByDescending(product => product.QuantitySold)
            .ThenByDescending(product => product.Revenue)
            .Take(5)
            .ToListAsync(cancellationToken);
        return topProducts
            .Select(product => new TopSellingProductResponse(
                product.ProductId,
                product.ProductName,
                product.QuantitySold,
                product.Revenue))
            .ToList();
    }

    private async Task<IReadOnlyList<DailyRevenueTrendResponse>> GetDailyRevenueTrendAsync(
        ReportPeriod bounds,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var orders = ApplyBranch(
            dbContext.Orders.AsNoTracking()
                .Where(order => order.Status == OrderStatus.COMPLETED
                    && order.CreatedAt >= bounds.StartUtc
                    && order.CreatedAt < bounds.EndExclusiveUtc),
            branchId);
        var rows = await orders
            .GroupBy(order => new
            {
                LocalDate = order.CreatedAt.AddHours(7).Date,
                order.BranchId,
                BranchName = order.Branch.Name
            })
            .Select(group => new
            {
                group.Key.LocalDate,
                group.Key.BranchId,
                group.Key.BranchName,
                Revenue = group.Sum(order => order.TotalAmount)
            })
            .OrderBy(row => row.LocalDate)
            .ThenBy(row => row.BranchName)
            .ToListAsync(cancellationToken);
        return rows.Select(row => new DailyRevenueTrendResponse(
                DateOnly.FromDateTime(row.LocalDate),
                row.BranchId,
                row.BranchName,
                row.Revenue))
            .ToList();
    }

    private async Task<IReadOnlyList<LowStockAlertResponse>> GetLowStockAlertsAsync(
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var branchesQuery = dbContext.Branches.AsNoTracking().Where(branch => branch.IsActive);
        if (branchId.HasValue)
        {
            branchesQuery = branchesQuery.Where(branch => branch.Id == branchId.Value);
        }
        var branches = await branchesQuery.OrderBy(branch => branch.Name).ToListAsync(cancellationToken);
        var materials = await dbContext.RawMaterials.AsNoTracking()
            .Include(material => material.Unit)
            .OrderBy(material => material.Name)
            .ToListAsync(cancellationToken);
        var branchIds = branches.Select(branch => branch.Id).ToArray();
        var stocks = await dbContext.BranchStocks.AsNoTracking()
            .Where(stock => branchIds.Contains(stock.BranchId))
            .ToDictionaryAsync(stock => (stock.BranchId, stock.RawMaterialId), cancellationToken);

        var alerts = new List<LowStockAlertResponse>();
        foreach (var branch in branches)
        {
            foreach (var material in materials)
            {
                stocks.TryGetValue((branch.Id, material.Id), out var stock);
                var currentStock = stock?.CurrentStock ?? 0;
                if (currentStock <= material.MinimumStock)
                {
                    alerts.Add(new LowStockAlertResponse(
                        branch.Id,
                        branch.Name,
                        material.Id,
                        material.Name,
                        material.Unit.Name,
                        currentStock,
                        material.MinimumStock));
                }
            }
        }
        return alerts;
    }

    private static ReportPeriod CreatePeriod(DateOnly? requestedStart, DateOnly? requestedEnd)
    {
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(BusinessOffset).DateTime);
        var start = requestedStart ?? new DateOnly(today.Year, today.Month, 1);
        var end = requestedEnd ?? today;
        if (start > end)
        {
            throw new ArgumentException("startDate must be earlier than or equal to endDate.");
        }
        if (end == DateOnly.MaxValue)
        {
            throw new ArgumentException("endDate is outside the supported reporting range.");
        }
        return ToBounds(new ReportPeriod(start, end, default, default));
    }

    private static ReportPeriod ToBounds(ReportPeriod period)
    {
        var startLocal = period.StartDate.ToDateTime(TimeOnly.MinValue);
        var endLocal = period.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return period with
        {
            StartUtc = DateTime.SpecifyKind(startLocal.AddHours(-BusinessOffset.TotalHours), DateTimeKind.Utc),
            EndExclusiveUtc = DateTime.SpecifyKind(endLocal.AddHours(-BusinessOffset.TotalHours), DateTimeKind.Utc)
        };
    }

    private static IQueryable<Order> ApplyBranch(IQueryable<Order> query, Guid? branchId) =>
        branchId.HasValue ? query.Where(order => order.BranchId == branchId.Value) : query;

    private static IQueryable<Expense> ApplyBranch(IQueryable<Expense> query, Guid? branchId) =>
        branchId.HasValue ? query.Where(expense => expense.BranchId == branchId.Value) : query;

    private static IQueryable<StockMovement> ApplyBranch(IQueryable<StockMovement> query, Guid? branchId) =>
        branchId.HasValue ? query.Where(movement => movement.BranchId == branchId.Value) : query;

    private static IQueryable<DailyShift> ApplyBranch(IQueryable<DailyShift> query, Guid? branchId) =>
        branchId.HasValue ? query.Where(shift => shift.BranchId == branchId.Value) : query;

    private static IQueryable<StockOpnameItem> ApplyBranch(
        IQueryable<StockOpnameItem> query,
        Guid? branchId) =>
        branchId.HasValue
            ? query.Where(item => item.StockOpname.BranchId == branchId.Value)
            : query;
}
