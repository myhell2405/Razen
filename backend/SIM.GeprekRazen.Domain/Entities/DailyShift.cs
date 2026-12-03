using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Domain.Entities;

public class DailyShift
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid OpenedByUserId { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }
    public decimal OpeningCash { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal ActualCash { get; set; }
    public decimal CashDifference { get; set; }
    public DailyShiftStatus Status { get; set; } = DailyShiftStatus.OPEN;
    public string? Notes { get; set; }
    public Branch Branch { get; set; } = null!;
    public User OpenedByUser { get; set; } = null!;
    public User? ClosedByUser { get; set; }
    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public ICollection<Expense> Expenses { get; set; } = new List<Expense>();
}
