namespace SIM.GeprekRazen.Domain.Entities;

public class BranchStock
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid RawMaterialId { get; set; }
    public decimal CurrentStock { get; set; }
    public decimal AverageCost { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Branch Branch { get; set; } = null!;
    public RawMaterial RawMaterial { get; set; } = null!;
}
