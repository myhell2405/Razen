using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Dashboard KPIs and sales analytics for a selected period.</summary>
public sealed record DashboardReportResponse(
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? BranchId,
    bool CanViewFinancials,
    decimal TodayGrossRevenue,
    decimal PeriodGrossRevenue,
    decimal? TodayCogs,
    decimal? PeriodCogs,
    decimal? TodayNetProfit,
    decimal? PeriodNetProfit,
    int TotalOrders,
    int UncostedOrderCount,
    int ActiveOpenShifts,
    IReadOnlyList<LowStockAlertResponse> LowStockAlerts,
    IReadOnlyList<TopSellingProductResponse> TopProducts,
    IReadOnlyList<DailyRevenueTrendResponse> DailyRevenueTrend);

/// <summary>Raw material stock at or below its configured minimum level.</summary>
public sealed record LowStockAlertResponse(
    Guid BranchId,
    string BranchName,
    Guid RawMaterialId,
    string RawMaterialName,
    string UnitName,
    decimal CurrentStock,
    decimal MinimumStock);

/// <summary>Product sales volume and revenue within the selected period.</summary>
public sealed record TopSellingProductResponse(
    Guid ProductId,
    string ProductName,
    int QuantitySold,
    decimal Revenue);

/// <summary>Gross sales for one branch on one local business date.</summary>
public sealed record DailyRevenueTrendResponse(
    DateOnly Date,
    Guid BranchId,
    string BranchName,
    decimal Revenue);

/// <summary>Revenue and order count grouped by POS order channel.</summary>
public sealed record RevenueByOrderTypeResponse(
    OrderType OrderType,
    int OrderCount,
    decimal Revenue);

/// <summary>Revenue and order count grouped by POS payment method.</summary>
public sealed record RevenueByPaymentMethodResponse(
    OrderPaymentMethod PaymentMethod,
    int OrderCount,
    decimal Revenue);

/// <summary>Operational expense amount grouped by category.</summary>
public sealed record ExpenseCategoryBreakdownResponse(
    ExpenseCategory Category,
    decimal Amount);

/// <summary>Stock waste or staff-meal cost grouped by movement type.</summary>
public sealed record StockCostBreakdownResponse(
    StockMovementType MovementType,
    decimal Cost);

/// <summary>Daily completed sales summary grouped by branch.</summary>
public sealed record DailySalesSummaryResponse(
    DateOnly Date,
    Guid BranchId,
    string BranchName,
    int OrderCount,
    decimal Revenue);

/// <summary>Profit and loss statement, supporting breakdowns, and daily sales.</summary>
public sealed record ProfitLossReportResponse(
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? BranchId,
    decimal Revenue,
    IReadOnlyList<RevenueByOrderTypeResponse> RevenueByOrderType,
    IReadOnlyList<RevenueByPaymentMethodResponse> RevenueByPaymentMethod,
    decimal TotalCogs,
    decimal GrossProfit,
    decimal GrossMarginPercentage,
    int UncostedOrderCount,
    decimal OperatingExpenses,
    IReadOnlyList<ExpenseCategoryBreakdownResponse> ExpensesByCategory,
    decimal WasteAndStaffMealCost,
    IReadOnlyList<StockCostBreakdownResponse> StockCostsByMovementType,
    decimal NetProfit,
    IReadOnlyList<DailySalesSummaryResponse> DailySalesSummary);

/// <summary>Cash variance from a closed cashier shift.</summary>
public sealed record ShiftCashDiscrepancyResponse(
    Guid ShiftId,
    Guid BranchId,
    string BranchName,
    DateTimeOffset OpenedAt,
    DateTimeOffset ClosedAt,
    string OpenedByUserName,
    string? ClosedByUserName,
    decimal ExpectedCash,
    decimal ActualCash,
    decimal CashDifference,
    string? Notes);

/// <summary>Physical-versus-system stock variance from a stock opname.</summary>
public sealed record StockOpnameDiscrepancyResponse(
    Guid StockOpnameId,
    Guid BranchId,
    string BranchName,
    DateTimeOffset OpnameDate,
    Guid RawMaterialId,
    string RawMaterialName,
    string UnitName,
    decimal SystemStock,
    decimal PhysicalStock,
    decimal Difference,
    string Reason,
    string UserName);

/// <summary>Audit report containing cashier and stock-opname variances.</summary>
public sealed record DiscrepanciesReportResponse(
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? BranchId,
    IReadOnlyList<ShiftCashDiscrepancyResponse> ShiftCashDiscrepancies,
    IReadOnlyList<StockOpnameDiscrepancyResponse> StockOpnameDiscrepancies);
