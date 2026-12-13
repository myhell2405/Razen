using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Payload for opening a branch's daily cashier shift.</summary>
public sealed record OpenDailyShiftRequest
{
    /// <summary>Branch where the cashier shift will be opened.</summary>
    public required Guid BranchId { get; init; }

    /// <summary>Cash physically present when the shift opens.</summary>
    public required decimal OpeningCash { get; init; }

    /// <summary>Optional opening notes.</summary>
    public string? Notes { get; init; }
}

/// <summary>Payload for closing a cashier shift with its physical cash count.</summary>
public sealed record CloseDailyShiftRequest
{
    /// <summary>Cash physically counted when the shift closes.</summary>
    public required decimal ActualCash { get; init; }

    /// <summary>Optional closing notes appended to the shift notes.</summary>
    public string? Notes { get; init; }
}

/// <summary>Cashier shift details and calculated reconciliation totals.</summary>
public sealed record DailyShiftResponse(
    Guid Id,
    Guid BranchId,
    string BranchName,
    Guid OpenedByUserId,
    string OpenedByUserName,
    Guid? ClosedByUserId,
    string? ClosedByUserName,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    decimal OpeningCash,
    decimal CashSales,
    decimal CashExpenses,
    decimal CashPurchases,
    decimal ExpectedCash,
    decimal ActualCash,
    decimal CashDifference,
    DailyShiftStatus Status,
    string? Notes);

/// <summary>One product and quantity submitted for a POS order.</summary>
public sealed record OrderItemRequest
{
    /// <summary>Product to sell.</summary>
    public required Guid ProductId { get; init; }

    /// <summary>Number of product units sold.</summary>
    public required int Quantity { get; init; }
}

/// <summary>Payload for creating a completed POS order.</summary>
public sealed record CreateOrderRequest
{
    /// <summary>Branch processing the order.</summary>
    public required Guid BranchId { get; init; }

    /// <summary>Order service channel.</summary>
    public required OrderType OrderType { get; init; }

    /// <summary>Payment method used by the customer.</summary>
    public required OrderPaymentMethod PaymentMethod { get; init; }

    /// <summary>Optional discount amount applied to the order.</summary>
    public decimal DiscountAmount { get; init; }

    /// <summary>Amount tendered by the customer.</summary>
    public required decimal PaidAmount { get; init; }

    /// <summary>Products and quantities in this order.</summary>
    public required IReadOnlyList<OrderItemRequest> Items { get; init; }
}

/// <summary>A product line stored on a POS order.</summary>
public sealed record OrderItemResponse(
    Guid Id,
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal UnitCogs,
    decimal Subtotal);

/// <summary>POS order details including its receipt lines.</summary>
public sealed record OrderResponse(
    Guid Id,
    string OrderNumber,
    Guid BranchId,
    string BranchName,
    Guid DailyShiftId,
    Guid UserId,
    string UserName,
    OrderType OrderType,
    OrderPaymentMethod PaymentMethod,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal TotalCogs,
    decimal PaidAmount,
    decimal ChangeAmount,
    OrderStatus Status,
    string? VoidReason,
    bool HasStockWarning,
    bool HasUncostedItems,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemResponse> Items);

/// <summary>Payload for voiding an order with an audit reason.</summary>
public sealed record VoidOrderRequest
{
    /// <summary>Required reason for voiding the order.</summary>
    public required string VoidReason { get; init; }
}

/// <summary>Payload for creating an operational expense.</summary>
public sealed record CreateExpenseRequest
{
    /// <summary>Branch that incurred the expense.</summary>
    public required Guid BranchId { get; init; }

    /// <summary>Expense classification.</summary>
    public required ExpenseCategory Category { get; init; }

    /// <summary>Brief expense description.</summary>
    public required string Description { get; init; }

    /// <summary>Expense amount in local currency.</summary>
    public required decimal Amount { get; init; }

    /// <summary>Date and time the expense was incurred.</summary>
    public required DateTimeOffset ExpenseDate { get; init; }

    /// <summary>Optional receipt URL or relative upload path.</summary>
    public string? ReceiptImageUrl { get; init; }
}

/// <summary>Payload for updating an operational expense.</summary>
public sealed record UpdateExpenseRequest
{
    /// <summary>Expense classification.</summary>
    public required ExpenseCategory Category { get; init; }

    /// <summary>Brief expense description.</summary>
    public required string Description { get; init; }

    /// <summary>Expense amount in local currency.</summary>
    public required decimal Amount { get; init; }

    /// <summary>Date and time the expense was incurred.</summary>
    public required DateTimeOffset ExpenseDate { get; init; }

    /// <summary>Optional receipt URL or relative upload path.</summary>
    public string? ReceiptImageUrl { get; init; }
}

/// <summary>Operational expense details.</summary>
public sealed record ExpenseResponse(
    Guid Id,
    Guid BranchId,
    string BranchName,
    Guid? DailyShiftId,
    Guid UserId,
    string UserName,
    ExpenseCategory Category,
    string Description,
    decimal Amount,
    DateTimeOffset ExpenseDate,
    string? ReceiptImageUrl,
    DateTimeOffset CreatedAt);
