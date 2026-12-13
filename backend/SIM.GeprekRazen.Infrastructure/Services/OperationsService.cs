using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Exceptions;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Domain.Enums;
using SIM.GeprekRazen.Domain.Rules;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

internal sealed record ShiftCashTotals(
    decimal CashSales,
    decimal CashExpenses,
    decimal CashPurchases,
    decimal ExpectedCash);

internal static class ShiftCashCalculator
{
    public static async Task<ShiftCashTotals> CalculateAsync(
        AppDbContext dbContext,
        DailyShift shift,
        DateTime asOf,
        CancellationToken cancellationToken)
    {
        var cashSales = await dbContext.Orders
            .Where(order => order.DailyShiftId == shift.Id
                && order.Status == OrderStatus.COMPLETED
                && order.PaymentMethod == OrderPaymentMethod.CASH)
            .SumAsync(order => (decimal?)order.TotalAmount, cancellationToken) ?? 0;
        var cashExpenses = await dbContext.Expenses
            .Where(expense => expense.DailyShiftId == shift.Id)
            .SumAsync(expense => (decimal?)expense.Amount, cancellationToken) ?? 0;
        var cashPurchases = await dbContext.Purchases
            .Where(purchase => purchase.BranchId == shift.BranchId
                && purchase.PaymentMethod == PaymentMethod.CASH
                && purchase.PurchaseDate >= shift.OpenedAt
                && purchase.PurchaseDate <= asOf)
            .SumAsync(purchase => (decimal?)purchase.TotalAmount, cancellationToken) ?? 0;
        var expectedCash = shift.OpeningCash + cashSales - cashExpenses - cashPurchases;
        return new ShiftCashTotals(cashSales, cashExpenses, cashPurchases, expectedCash);
    }
}

public sealed class DailyShiftService(AppDbContext dbContext) : IDailyShiftService
{
    public async Task<IReadOnlyList<DailyShiftResponse>> GetAllAsync(
        Guid? branchId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var query = ShiftQuery();
        if (branchId.HasValue)
        {
            query = query.Where(shift => shift.BranchId == branchId.Value);
        }
        if (from.HasValue)
        {
            query = query.Where(shift => shift.OpenedAt >= from.Value.UtcDateTime);
        }
        if (to.HasValue)
        {
            query = query.Where(shift => shift.OpenedAt <= to.Value.UtcDateTime);
        }

        var shifts = await query.OrderByDescending(shift => shift.OpenedAt).ToListAsync(cancellationToken);
        var responses = new List<DailyShiftResponse>(shifts.Count);
        foreach (var shift in shifts)
        {
            responses.Add(await ToResponseAsync(shift, cancellationToken));
        }
        return responses;
    }

    public async Task<DailyShiftResponse?> GetCurrentAsync(
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var shift = await ShiftQuery()
            .SingleOrDefaultAsync(
                value => value.BranchId == branchId && value.Status == DailyShiftStatus.OPEN,
                cancellationToken);
        return shift is null ? null : await ToResponseAsync(shift, cancellationToken);
    }

    public async Task<DailyShiftResponse> OpenAsync(
        OpenDailyShiftRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        if (await dbContext.DailyShifts.AnyAsync(
                shift => shift.BranchId == branch.Id && shift.Status == DailyShiftStatus.OPEN,
                cancellationToken))
        {
            throw new ResourceConflictException("This branch already has an open cashier shift.");
        }

        var shift = new DailyShift
        {
            BranchId = branch.Id,
            Branch = branch,
            OpenedByUserId = user.Id,
            OpenedByUser = user,
            OpenedAt = DateTime.UtcNow,
            OpeningCash = request.OpeningCash,
            Status = DailyShiftStatus.OPEN,
            Notes = CleanOptional(request.Notes)
        };
        dbContext.DailyShifts.Add(shift);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            throw new ResourceConflictException("This branch already has an open cashier shift.");
        }
        await transaction.CommitAsync(cancellationToken);
        return await ToResponseAsync(shift, cancellationToken);
    }

    public async Task<DailyShiftResponse?> CloseAsync(
        Guid id,
        CloseDailyShiftRequest request,
        Guid userId,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var query = dbContext.DailyShifts
            .Include(shift => shift.Branch)
            .Include(shift => shift.OpenedByUser)
            .Include(shift => shift.ClosedByUser)
            .Where(shift => shift.Id == id);
        if (allowedBranchId.HasValue)
        {
            query = query.Where(shift => shift.BranchId == allowedBranchId.Value);
        }
        var shift = await query.SingleOrDefaultAsync(cancellationToken);
        if (shift is null)
        {
            return null;
        }
        if (shift.Status != DailyShiftStatus.OPEN)
        {
            throw new ResourceConflictException("Only an open cashier shift can be closed.");
        }

        var user = await GetActiveUserAsync(userId, cancellationToken);
        var closedAt = DateTime.UtcNow;
        var totals = await ShiftCashCalculator.CalculateAsync(dbContext, shift, closedAt, cancellationToken);
        shift.ClosedByUserId = user.Id;
        shift.ClosedByUser = user;
        shift.ClosedAt = closedAt;
        shift.ExpectedCash = totals.ExpectedCash;
        shift.ActualCash = request.ActualCash;
        shift.CashDifference = request.ActualCash - totals.ExpectedCash;
        shift.Status = DailyShiftStatus.CLOSED;
        var closingNotes = CleanOptional(request.Notes);
        if (closingNotes is not null)
        {
            shift.Notes = string.IsNullOrWhiteSpace(shift.Notes)
                ? closingNotes
                : $"{shift.Notes}\n{closingNotes}";
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(shift, totals);
    }

    internal async Task RefreshClosedShiftAsync(
        DailyShift shift,
        CancellationToken cancellationToken)
    {
        if (shift.Status != DailyShiftStatus.CLOSED || !shift.ClosedAt.HasValue)
        {
            return;
        }
        var totals = await ShiftCashCalculator.CalculateAsync(
            dbContext,
            shift,
            shift.ClosedAt.Value,
            cancellationToken);
        shift.ExpectedCash = totals.ExpectedCash;
        shift.CashDifference = shift.ActualCash - totals.ExpectedCash;
    }

    private IQueryable<DailyShift> ShiftQuery() =>
        dbContext.DailyShifts.AsNoTracking()
            .Include(shift => shift.Branch)
            .Include(shift => shift.OpenedByUser)
            .Include(shift => shift.ClosedByUser);

    private async Task<DailyShiftResponse> ToResponseAsync(
        DailyShift shift,
        CancellationToken cancellationToken)
    {
        var asOf = shift.ClosedAt ?? DateTime.UtcNow;
        var totals = await ShiftCashCalculator.CalculateAsync(dbContext, shift, asOf, cancellationToken);
        return ToResponse(shift, totals);
    }

    private static DailyShiftResponse ToResponse(DailyShift shift, ShiftCashTotals totals) =>
        new(
            shift.Id,
            shift.BranchId,
            shift.Branch.Name,
            shift.OpenedByUserId,
            shift.OpenedByUser.FullName,
            shift.ClosedByUserId,
            shift.ClosedByUser?.FullName,
            UtcDateTime.ToOffset(shift.OpenedAt),
            shift.ClosedAt.HasValue ? UtcDateTime.ToOffset(shift.ClosedAt.Value) : null,
            shift.OpeningCash,
            totals.CashSales,
            totals.CashExpenses,
            totals.CashPurchases,
            shift.Status == DailyShiftStatus.CLOSED ? shift.ExpectedCash : totals.ExpectedCash,
            shift.ActualCash,
            shift.CashDifference,
            shift.Status,
            shift.Notes);

    private async Task<Branch> GetActiveBranchAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(
            value => value.Id == branchId,
            cancellationToken) ?? throw new KeyNotFoundException("The selected branch was not found.");
        if (!branch.IsActive)
        {
            throw new ResourceConflictException("The selected branch is inactive.");
        }
        return branch;
    }

    private async Task<User> GetActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(
            value => value.Id == userId,
            cancellationToken) ?? throw new KeyNotFoundException("The authenticated user was not found.");
        if (!user.IsActive)
        {
            throw new BranchAccessDeniedException("The authenticated user is inactive.");
        }
        return user;
    }

    private static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class OrderService(AppDbContext dbContext) : IOrderService
{
    private const decimal MaximumStockQuantity = 999_999_999.999m;
    private const decimal MaximumMoneyAmount = 9_999_999_999.99m;

    public async Task<IReadOnlyList<OrderResponse>> GetAllAsync(
        Guid? branchId,
        Guid? shiftId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        OrderStatus? status,
        CancellationToken cancellationToken)
    {
        var query = OrderQuery();
        if (branchId.HasValue) query = query.Where(order => order.BranchId == branchId.Value);
        if (shiftId.HasValue) query = query.Where(order => order.DailyShiftId == shiftId.Value);
        if (from.HasValue) query = query.Where(order => order.CreatedAt >= from.Value.UtcDateTime);
        if (to.HasValue) query = query.Where(order => order.CreatedAt <= to.Value.UtcDateTime);
        if (status.HasValue) query = query.Where(order => order.Status == status.Value);
        var orders = await query.OrderByDescending(order => order.CreatedAt).ToListAsync(cancellationToken);
        return orders.Select(ToResponse).ToList();
    }

    public async Task<OrderResponse?> GetByIdAsync(
        Guid id,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        var query = OrderQuery().Where(order => order.Id == id);
        if (allowedBranchId.HasValue)
        {
            query = query.Where(order => order.BranchId == allowedBranchId.Value);
        }
        var order = await query.SingleOrDefaultAsync(cancellationToken);
        return order is null ? null : ToResponse(order);
    }

    public async Task<OrderResponse> CreateAsync(
        CreateOrderRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var shift = await dbContext.DailyShifts.SingleOrDefaultAsync(
            value => value.BranchId == branch.Id && value.Status == DailyShiftStatus.OPEN,
            cancellationToken)
            ?? throw new ResourceConflictException("Open a cashier shift before creating an order.");

        var productIds = request.Items.Select(item => item.ProductId).ToArray();
        var products = await dbContext.Products
            .Include(product => product.Recipes)
            .ThenInclude(recipe => recipe.RawMaterial)
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        if (products.Count != productIds.Length)
        {
            throw new KeyNotFoundException("One or more selected products were not found.");
        }
        foreach (var product in products.Values)
        {
            if (!ProductBranchAvailability.IsAvailableAtBranch(product.Name, branch.Name))
            {
                throw new ResourceConflictException(
                    $"The product '{product.Name}' is not available at branch '{branch.Name}'.");
            }
            if (!product.IsActive)
            {
                throw new ResourceConflictException($"The product '{product.Name}' is inactive.");
            }
        }

        var rawMaterialIds = products.Values
            .SelectMany(product => product.Recipes)
            .Select(recipe => recipe.RawMaterialId)
            .Distinct()
            .ToArray();
        var stocks = await dbContext.BranchStocks
            .Where(stock => stock.BranchId == branch.Id && rawMaterialIds.Contains(stock.RawMaterialId))
            .ToDictionaryAsync(stock => stock.RawMaterialId, cancellationToken);
        foreach (var rawMaterialId in rawMaterialIds)
        {
            if (stocks.ContainsKey(rawMaterialId)) continue;
            var stock = new BranchStock
            {
                BranchId = branch.Id,
                RawMaterialId = rawMaterialId,
                CurrentStock = 0,
                AverageCost = 0,
                UpdatedAt = DateTime.UtcNow
            };
            dbContext.BranchStocks.Add(stock);
            stocks.Add(rawMaterialId, stock);
        }

        var order = new Order
        {
            OrderNumber = await CreateOrderNumberAsync(cancellationToken),
            BranchId = branch.Id,
            Branch = branch,
            DailyShiftId = shift.Id,
            DailyShift = shift,
            UserId = user.Id,
            User = user,
            OrderType = request.OrderType,
            PaymentMethod = request.PaymentMethod,
            DiscountAmount = request.DiscountAmount,
            Status = OrderStatus.COMPLETED,
            CreatedAt = DateTime.UtcNow
        };
        var materialQuantities = new Dictionary<Guid, decimal>();
        var materialNames = products.Values
            .SelectMany(product => product.Recipes)
            .GroupBy(recipe => recipe.RawMaterialId)
            .ToDictionary(group => group.Key, group => group.First().RawMaterial.Name);

        foreach (var requestedItem in request.Items)
        {
            var product = products[requestedItem.ProductId];
            if (product.Recipes.Count == 0) order.HasUncostedItems = true;
            var unitCogs = decimal.Round(
                product.Recipes.Sum(recipe =>
                    recipe.QuantityRequired * stocks[recipe.RawMaterialId].AverageCost),
                2,
                MidpointRounding.AwayFromZero);
            var subtotal = decimal.Round(
                product.Price * requestedItem.Quantity,
                2,
                MidpointRounding.AwayFromZero);
            order.Subtotal += subtotal;
            order.TotalCogs += unitCogs * requestedItem.Quantity;
            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                Product = product,
                Quantity = requestedItem.Quantity,
                UnitPrice = product.Price,
                UnitCogs = unitCogs,
                Subtotal = subtotal
            });
            foreach (var recipe in product.Recipes)
            {
                materialQuantities[recipe.RawMaterialId] =
                    materialQuantities.GetValueOrDefault(recipe.RawMaterialId)
                    + (recipe.QuantityRequired * requestedItem.Quantity);
            }
        }

        order.Subtotal = decimal.Round(order.Subtotal, 2, MidpointRounding.AwayFromZero);
        order.TotalCogs = decimal.Round(order.TotalCogs, 2, MidpointRounding.AwayFromZero);
        if (order.Subtotal > MaximumMoneyAmount
            || order.TotalCogs > MaximumMoneyAmount
            || request.DiscountAmount > order.Subtotal)
        {
            throw new ArgumentException("The order totals exceed the supported amount or discount range.");
        }
        order.TotalAmount = order.Subtotal - request.DiscountAmount;
        if (request.PaidAmount < order.TotalAmount)
        {
            throw new ArgumentException("The paid amount must cover the order total.");
        }
        if (request.PaymentMethod != OrderPaymentMethod.CASH
            && request.PaidAmount != order.TotalAmount)
        {
            throw new ArgumentException("Non-cash payments must equal the order total.");
        }
        order.PaidAmount = request.PaidAmount;
        order.ChangeAmount = request.PaymentMethod == OrderPaymentMethod.CASH
            ? request.PaidAmount - order.TotalAmount
            : 0;

        var createdAt = order.CreatedAt;
        foreach (var (rawMaterialId, quantity) in materialQuantities)
        {
            if (quantity > MaximumStockQuantity)
            {
                throw new ArgumentException("The order exceeds the supported stock quantity range.");
            }
            var stock = stocks[rawMaterialId];
            var nextStock = stock.CurrentStock - quantity;
            if (nextStock < -MaximumStockQuantity)
            {
                throw new ArgumentException(
                    $"The sale of '{materialNames[rawMaterialId]}' exceeds the supported stock range.");
            }
            if (stock.CurrentStock < quantity)
            {
                order.HasStockWarning = true;
            }
            stock.CurrentStock = nextStock;
            stock.UpdatedAt = createdAt;
            dbContext.StockMovements.Add(new StockMovement
            {
                BranchId = branch.Id,
                Branch = branch,
                RawMaterialId = rawMaterialId,
                UserId = user.Id,
                User = user,
                MovementType = StockMovementType.SALE_OUT,
                Quantity = -quantity,
                UnitCost = stock.AverageCost,
                ReferenceId = order.Id,
                Notes = $"Penjualan {order.OrderNumber}",
                CreatedAt = createdAt
            });
        }
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(order);
    }

    public async Task<OrderResponse?> VoidAsync(
        Guid id,
        VoidOrderRequest request,
        Guid userId,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var query = dbContext.Orders
            .Include(order => order.Branch)
            .Include(order => order.DailyShift)
            .Include(order => order.User)
            .Include(order => order.Items)
            .ThenInclude(item => item.Product)
            .Where(order => order.Id == id);
        if (allowedBranchId.HasValue)
        {
            query = query.Where(order => order.BranchId == allowedBranchId.Value);
        }
        var order = await query.SingleOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return null;
        }
        if (order.Status != OrderStatus.COMPLETED)
        {
            throw new ResourceConflictException("Only a completed order can be voided.");
        }

        var user = await GetActiveUserAsync(userId, cancellationToken);
        var saleMovements = await dbContext.StockMovements
            .Where(movement => movement.ReferenceId == order.Id
                && movement.MovementType == StockMovementType.SALE_OUT)
            .ToListAsync(cancellationToken);
        if (saleMovements.Count == 0)
        {
            throw new ResourceConflictException("The stock movements for this order are missing.");
        }

        var stocks = await dbContext.BranchStocks
            .Where(stock => stock.BranchId == order.BranchId
                && saleMovements.Select(movement => movement.RawMaterialId).Contains(stock.RawMaterialId))
            .ToDictionaryAsync(stock => stock.RawMaterialId, cancellationToken);
        var occurredAt = DateTime.UtcNow;
        foreach (var saleMovement in saleMovements)
        {
            if (!stocks.TryGetValue(saleMovement.RawMaterialId, out var stock))
            {
                throw new ResourceConflictException("A branch stock balance for this order is missing.");
            }
            var restoredQuantity = -saleMovement.Quantity;
            if (stock.CurrentStock + restoredQuantity > MaximumStockQuantity)
            {
                throw new ResourceConflictException("Restoring this order would exceed the supported stock range.");
            }
            stock.CurrentStock += restoredQuantity;
            stock.UpdatedAt = occurredAt;
            dbContext.StockMovements.Add(new StockMovement
            {
                BranchId = order.BranchId,
                RawMaterialId = saleMovement.RawMaterialId,
                UserId = user.Id,
                MovementType = StockMovementType.OPNAME_ADJUST,
                Quantity = restoredQuantity,
                UnitCost = saleMovement.UnitCost,
                ReferenceId = order.Id,
                Notes = $"Void {order.OrderNumber}: {request.VoidReason.Trim()}",
                CreatedAt = occurredAt
            });
        }
        order.Status = OrderStatus.VOIDED;
        order.VoidReason = request.VoidReason.Trim();
        await dbContext.SaveChangesAsync(cancellationToken);
        await new DailyShiftService(dbContext).RefreshClosedShiftAsync(order.DailyShift, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(order);
    }

    private IQueryable<Order> OrderQuery() =>
        dbContext.Orders.AsNoTracking()
            .Include(order => order.Branch)
            .Include(order => order.User)
            .Include(order => order.Items)
            .ThenInclude(item => item.Product);

    private async Task<string> CreateOrderNumberAsync(CancellationToken cancellationToken)
    {
        var datePrefix = $"INV-{DateTime.UtcNow:yyyyMMdd}-";
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var candidate = $"{datePrefix}{RandomNumberGenerator.GetInt32(0, 10000):D4}";
            if (!await dbContext.Orders.AnyAsync(
                    order => order.OrderNumber == candidate,
                    cancellationToken))
            {
                return candidate;
            }
        }
        throw new ResourceConflictException("Could not allocate a unique order number. Please retry.");
    }

    private async Task<Branch> GetActiveBranchAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(
            value => value.Id == branchId,
            cancellationToken) ?? throw new KeyNotFoundException("The selected branch was not found.");
        if (!branch.IsActive)
        {
            throw new ResourceConflictException("The selected branch is inactive.");
        }
        return branch;
    }

    private async Task<User> GetActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(
            value => value.Id == userId,
            cancellationToken) ?? throw new KeyNotFoundException("The authenticated user was not found.");
        if (!user.IsActive)
        {
            throw new BranchAccessDeniedException("The authenticated user is inactive.");
        }
        return user;
    }

    private static OrderResponse ToResponse(Order order) =>
        new(
            order.Id,
            order.OrderNumber,
            order.BranchId,
            order.Branch.Name,
            order.DailyShiftId,
            order.UserId,
            order.User.FullName,
            order.OrderType,
            order.PaymentMethod,
            order.Subtotal,
            order.DiscountAmount,
            order.TotalAmount,
            order.TotalCogs,
            order.PaidAmount,
            order.ChangeAmount,
            order.Status,
            order.VoidReason,
            order.HasStockWarning,
            order.HasUncostedItems,
            UtcDateTime.ToOffset(order.CreatedAt),
            order.Items.Select(item => new OrderItemResponse(
                    item.Id,
                    item.ProductId,
                    item.Product.Name,
                    item.Quantity,
                    item.UnitPrice,
                    item.UnitCogs,
                    item.Subtotal))
                .ToList());
}

public sealed class ExpenseService(AppDbContext dbContext) : IExpenseService
{
    public async Task<IReadOnlyList<ExpenseResponse>> GetAllAsync(
        Guid? branchId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        ExpenseCategory? category,
        CancellationToken cancellationToken)
    {
        var query = ExpenseQuery();
        if (branchId.HasValue) query = query.Where(expense => expense.BranchId == branchId.Value);
        if (from.HasValue) query = query.Where(expense => expense.ExpenseDate >= from.Value.UtcDateTime);
        if (to.HasValue) query = query.Where(expense => expense.ExpenseDate <= to.Value.UtcDateTime);
        if (category.HasValue) query = query.Where(expense => expense.Category == category.Value);
        var expenses = await query.OrderByDescending(expense => expense.ExpenseDate)
            .ToListAsync(cancellationToken);
        return expenses.Select(ToResponse).ToList();
    }

    public async Task<ExpenseResponse?> GetByIdAsync(
        Guid id,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        var query = ExpenseQuery().Where(expense => expense.Id == id);
        if (allowedBranchId.HasValue)
        {
            query = query.Where(expense => expense.BranchId == allowedBranchId.Value);
        }
        var expense = await query.SingleOrDefaultAsync(cancellationToken);
        return expense is null ? null : ToResponse(expense);
    }

    public async Task<ExpenseResponse> CreateAsync(
        CreateExpenseRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var branch = await GetActiveBranchAsync(request.BranchId, cancellationToken);
        var user = await GetActiveUserAsync(userId, cancellationToken);
        var shift = await dbContext.DailyShifts.SingleOrDefaultAsync(
            value => value.BranchId == branch.Id && value.Status == DailyShiftStatus.OPEN,
            cancellationToken);
        var expense = new Expense
        {
            BranchId = branch.Id,
            Branch = branch,
            DailyShiftId = shift?.Id,
            DailyShift = shift,
            UserId = user.Id,
            User = user,
            Category = request.Category,
            Description = request.Description.Trim(),
            Amount = request.Amount,
            ExpenseDate = request.ExpenseDate.UtcDateTime,
            ReceiptImageUrl = CleanOptional(request.ReceiptImageUrl),
            CreatedAt = DateTime.UtcNow
        };
        dbContext.Expenses.Add(expense);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(expense);
    }

    public async Task<ExpenseResponse?> UpdateAsync(
        Guid id,
        UpdateExpenseRequest request,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var query = dbContext.Expenses
            .Include(expense => expense.Branch)
            .Include(expense => expense.User)
            .Include(expense => expense.DailyShift)
            .Where(expense => expense.Id == id);
        if (allowedBranchId.HasValue)
        {
            query = query.Where(expense => expense.BranchId == allowedBranchId.Value);
        }
        var expense = await query.SingleOrDefaultAsync(cancellationToken);
        if (expense is null)
        {
            return null;
        }
        expense.Category = request.Category;
        expense.Description = request.Description.Trim();
        expense.Amount = request.Amount;
        expense.ExpenseDate = request.ExpenseDate.UtcDateTime;
        expense.ReceiptImageUrl = CleanOptional(request.ReceiptImageUrl);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (expense.DailyShift is not null)
        {
            await new DailyShiftService(dbContext)
                .RefreshClosedShiftAsync(expense.DailyShift, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(expense);
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        Guid? allowedBranchId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var query = dbContext.Expenses
            .Include(expense => expense.DailyShift)
            .Where(expense => expense.Id == id);
        if (allowedBranchId.HasValue)
        {
            query = query.Where(expense => expense.BranchId == allowedBranchId.Value);
        }
        var expense = await query.SingleOrDefaultAsync(cancellationToken);
        if (expense is null)
        {
            return false;
        }
        var shift = expense.DailyShift;
        dbContext.Expenses.Remove(expense);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (shift is not null)
        {
            await new DailyShiftService(dbContext).RefreshClosedShiftAsync(shift, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private IQueryable<Expense> ExpenseQuery() =>
        dbContext.Expenses.AsNoTracking()
            .Include(expense => expense.Branch)
            .Include(expense => expense.User);

    private async Task<Branch> GetActiveBranchAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.SingleOrDefaultAsync(
            value => value.Id == branchId,
            cancellationToken) ?? throw new KeyNotFoundException("The selected branch was not found.");
        if (!branch.IsActive)
        {
            throw new ResourceConflictException("The selected branch is inactive.");
        }
        return branch;
    }

    private async Task<User> GetActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(
            value => value.Id == userId,
            cancellationToken) ?? throw new KeyNotFoundException("The authenticated user was not found.");
        if (!user.IsActive)
        {
            throw new BranchAccessDeniedException("The authenticated user is inactive.");
        }
        return user;
    }

    private static ExpenseResponse ToResponse(Expense expense) =>
        new(
            expense.Id,
            expense.BranchId,
            expense.Branch.Name,
            expense.DailyShiftId,
            expense.UserId,
            expense.User.FullName,
            expense.Category,
            expense.Description,
            expense.Amount,
            UtcDateTime.ToOffset(expense.ExpenseDate),
            expense.ReceiptImageUrl,
            UtcDateTime.ToOffset(expense.CreatedAt));

    private static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
