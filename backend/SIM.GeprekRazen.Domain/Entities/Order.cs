using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Domain.Entities;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OrderNumber { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public Guid DailyShiftId { get; set; }
    public Guid UserId { get; set; }
    public OrderType OrderType { get; set; }
    public OrderPaymentMethod PaymentMethod { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalCogs { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.COMPLETED;
    public string? VoidReason { get; set; }
    public bool HasStockWarning { get; set; }
    public bool HasUncostedItems { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Branch Branch { get; set; } = null!;
    public DailyShift DailyShift { get; set; } = null!;
    public User User { get; set; } = null!;
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}
