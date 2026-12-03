namespace SIM.GeprekRazen.Domain.Entities;

public class StockOpnameItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StockOpnameId { get; set; }
    public Guid RawMaterialId { get; set; }
    public decimal SystemStock { get; set; }
    public decimal PhysicalStock { get; set; }
    public decimal Difference { get; set; }
    public string Reason { get; set; } = string.Empty;
    public StockOpname StockOpname { get; set; } = null!;
    public RawMaterial RawMaterial { get; set; } = null!;
}
