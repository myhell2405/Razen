using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Domain.Entities;

public class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid? DailyShiftId { get; set; }
    public Guid UserId { get; set; }
    public ExpenseCategory Category { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; }
    public string? ReceiptImageUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Branch Branch { get; set; } = null!;
    public DailyShift? DailyShift { get; set; }
    public User User { get; set; } = null!;
}
