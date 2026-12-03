namespace SIM.GeprekRazen.Domain.Entities;

public class RawMaterial
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UnitId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MinimumStock { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Unit Unit { get; set; } = null!;
    public ICollection<Recipe> Recipes { get; set; } = new List<Recipe>();
}
