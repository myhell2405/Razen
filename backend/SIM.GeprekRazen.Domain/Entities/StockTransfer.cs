using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Domain.Entities;

public class StockTransfer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FromBranchId { get; set; }
    public Guid ToBranchId { get; set; }
    public Guid RawMaterialId { get; set; }
    public decimal Quantity { get; set; }
    public StockTransferStatus Status { get; set; } = StockTransferStatus.PENDING;
    public Guid SentByUserId { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public DateTime TransferDate { get; set; }
    public string? Notes { get; set; }
    public Branch FromBranch { get; set; } = null!;
    public Branch ToBranch { get; set; } = null!;
    public RawMaterial RawMaterial { get; set; } = null!;
    public User SentByUser { get; set; } = null!;
    public User? ReceivedByUser { get; set; }
}
