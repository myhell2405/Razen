namespace SIM.GeprekRazen.Domain.Entities;

public class Unit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<RawMaterial> RawMaterials { get; set; } = new List<RawMaterial>();
}
