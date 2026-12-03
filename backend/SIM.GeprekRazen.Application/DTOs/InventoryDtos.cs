using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Current stock and minimum-stock status for one branch and material.</summary>
public sealed record BranchStockResponse(
    Guid? Id,
    Guid BranchId,
    string BranchName,
    Guid RawMaterialId,
    string RawMaterialName,
    Guid UnitId,
    string UnitName,
    decimal CurrentStock,
    decimal MinimumStock,
    decimal AverageCost,
    bool IsLowStock,
    DateTimeOffset? UpdatedAt);

/// <summary>A stock card entry with signed quantity and transaction reference.</summary>
public sealed record StockMovementResponse(
    Guid Id,
    Guid BranchId,
    string BranchName,
    Guid RawMaterialId,
    string RawMaterialName,
    string UnitName,
    Guid UserId,
    string UserName,
    StockMovementType MovementType,
    decimal Quantity,
    decimal UnitCost,
    Guid? ReferenceId,
    string? Notes,
    DateTimeOffset CreatedAt);

/// <summary>A single material line submitted with a purchase.</summary>
public sealed record PurchaseItemRequest
{
    public required Guid RawMaterialId { get; init; }
    public required Guid UnitId { get; init; }
    public required decimal Quantity { get; init; }
    public required decimal UnitPrice { get; init; }
}

/// <summary>Payload for recording a purchase and its stock-receiving items.</summary>
public sealed record CreatePurchaseRequest
{
    public required Guid BranchId { get; init; }
    public string? SupplierName { get; init; }
    public required DateTimeOffset PurchaseDate { get; init; }
    public required PaymentMethod PaymentMethod { get; init; }
    public string? Notes { get; init; }
    public required IReadOnlyList<PurchaseItemRequest> Items { get; init; }
}

/// <summary>A purchase line returned with its material and unit names.</summary>
public sealed record PurchaseItemResponse(
    Guid Id,
    Guid RawMaterialId,
    string RawMaterialName,
    Guid UnitId,
    string UnitName,
    decimal Quantity,
    decimal UnitPrice,
    decimal Subtotal);

/// <summary>A purchase header and its itemized stock receipt.</summary>
public sealed record PurchaseResponse(
    Guid Id,
    Guid BranchId,
    string BranchName,
    Guid UserId,
    string UserName,
    string? SupplierName,
    DateTimeOffset PurchaseDate,
    PaymentMethod PaymentMethod,
    decimal TotalAmount,
    string? ReceiptImageUrl,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PurchaseItemResponse> Items);

/// <summary>Payload for recording waste, spoilage, or staff consumption.</summary>
public sealed record CreateStockAdjustmentRequest
{
    public required Guid BranchId { get; init; }
    public required Guid RawMaterialId { get; init; }
    public required StockMovementType MovementType { get; init; }
    public required decimal Quantity { get; init; }
    public required string Reason { get; init; }
}

/// <summary>A recorded stock adjustment returned as a stock-card entry.</summary>
public sealed record StockAdjustmentResponse(
    Guid Id,
    Guid BranchId,
    Guid RawMaterialId,
    StockMovementType MovementType,
    decimal Quantity,
    decimal UnitCost,
    string Notes,
    DateTimeOffset CreatedAt);

/// <summary>Payload for consuming recipe ingredients during production.</summary>
public sealed record CreateProductionConsumptionRequest
{
    public required Guid BranchId { get; init; }
    public required Guid ProductId { get; init; }
    public required int ProductQuantity { get; init; }
    public Guid? ReferenceId { get; init; }
    public string? Notes { get; init; }
}

/// <summary>A recipe-based production consumption linked to its stock-card entries.</summary>
public sealed record ProductionConsumptionResponse(
    Guid ReferenceId,
    Guid BranchId,
    string BranchName,
    Guid ProductId,
    string ProductName,
    int ProductQuantity,
    Guid UserId,
    string UserName,
    DateTimeOffset CreatedAt,
    IReadOnlyList<StockMovementResponse> Movements);

/// <summary>A physical count for one raw material during stock opname.</summary>
public sealed record StockOpnameItemRequest
{
    public required Guid RawMaterialId { get; init; }
    public required decimal PhysicalStock { get; init; }
    public string? Reason { get; init; }
}

/// <summary>Payload for submitting a branch stock count.</summary>
public sealed record CreateStockOpnameRequest
{
    public required Guid BranchId { get; init; }
    public required DateTimeOffset OpnameDate { get; init; }
    public string? Notes { get; init; }
    public required IReadOnlyList<StockOpnameItemRequest> Items { get; init; }
}

/// <summary>A material's system count, physical count, and variance.</summary>
public sealed record StockOpnameItemResponse(
    Guid Id,
    Guid RawMaterialId,
    string RawMaterialName,
    string UnitName,
    decimal SystemStock,
    decimal PhysicalStock,
    decimal Difference,
    string Reason);

/// <summary>A submitted branch stock opname with itemized variances.</summary>
public sealed record StockOpnameResponse(
    Guid Id,
    Guid BranchId,
    string BranchName,
    Guid UserId,
    string UserName,
    DateTimeOffset OpnameDate,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<StockOpnameItemResponse> Items);

/// <summary>Payload for moving stock from one branch to another.</summary>
public sealed record CreateStockTransferRequest
{
    public required Guid FromBranchId { get; init; }
    public required Guid ToBranchId { get; init; }
    public required Guid RawMaterialId { get; init; }
    public required decimal Quantity { get; init; }
    public string? Notes { get; init; }
}

/// <summary>A transfer's source, destination, status, and item details.</summary>
public sealed record StockTransferResponse(
    Guid Id,
    Guid FromBranchId,
    string FromBranchName,
    Guid ToBranchId,
    string ToBranchName,
    Guid RawMaterialId,
    string RawMaterialName,
    string UnitName,
    decimal Quantity,
    StockTransferStatus Status,
    Guid SentByUserId,
    string SentByUserName,
    Guid? ReceivedByUserId,
    string? ReceivedByUserName,
    DateTimeOffset TransferDate,
    string? Notes);
