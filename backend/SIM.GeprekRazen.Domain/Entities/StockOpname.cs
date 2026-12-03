namespace SIM.GeprekRazen.Domain.Entities;

public class StockOpname
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid UserId { get; set; }
    public DateTime OpnameDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Branch Branch { get; set; } = null!;
    public User User { get; set; } = null!;
    public ICollection<StockOpnameItem> Items { get; set; } = new List<StockOpnameItem>();
}
