namespace SIM.GeprekRazen.Domain.Entities;

public class Recipe
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid RawMaterialId { get; set; }
    public decimal QuantityRequired { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Product Product { get; set; } = null!;
    public RawMaterial RawMaterial { get; set; } = null!;
}
