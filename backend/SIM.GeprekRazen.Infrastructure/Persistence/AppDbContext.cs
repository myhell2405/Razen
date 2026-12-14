using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Domain.Entities;

namespace SIM.GeprekRazen.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<RawMaterial> RawMaterials => Set<RawMaterial>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<BranchStock> BranchStocks => Set<BranchStock>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StockOpname> StockOpnames => Set<StockOpname>();
    public DbSet<StockOpnameItem> StockOpnameItems => Set<StockOpnameItem>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<DailyShift> DailyShifts => Set<DailyShift>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Branch>(entity =>
        {
            entity.ToTable("branches");
            entity.HasKey(branch => branch.Id);
            entity.Property(branch => branch.Name).HasMaxLength(150).IsRequired();
            entity.Property(branch => branch.Address).HasMaxLength(500).IsRequired();
            entity.Property(branch => branch.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.FullName).HasMaxLength(200).IsRequired();
            entity.Property(user => user.Username).HasMaxLength(80).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(100).IsRequired();
            entity.Property(user => user.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(user => user.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(user => user.Username).IsUnique();
            entity.HasOne(user => user.Branch)
                .WithMany(branch => branch.Users)
                .HasForeignKey(user => user.BranchId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasMany(user => user.BranchAssignments)
                .WithOne(assignment => assignment.User)
                .HasForeignKey(assignment => assignment.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserBranch>(entity =>
        {
            entity.ToTable("user_branches");
            entity.HasKey(assignment => new { assignment.UserId, assignment.BranchId });
            entity.HasOne(assignment => assignment.Branch)
                .WithMany(branch => branch.UserAssignments)
                .HasForeignKey(assignment => assignment.BranchId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(assignment => assignment.BranchId);
        });

        modelBuilder.Entity<ProductCategory>(entity =>
        {
            entity.ToTable("product_categories");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Name).HasMaxLength(150).IsRequired();
            entity.Property(category => category.ImageUrl).HasMaxLength(500);
            entity.Property(category => category.IsActive).HasDefaultValue(true);
            entity.Property(category => category.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Name).HasMaxLength(200).IsRequired();
            entity.Property(product => product.ImageUrl).HasMaxLength(500);
            entity.Property(product => product.Price).HasPrecision(12, 2);
            entity.Property(product => product.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasOne(product => product.Category)
                .WithMany(category => category.Products)
                .HasForeignKey(product => product.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Unit>(entity =>
        {
            entity.ToTable("units");
            entity.HasKey(unit => unit.Id);
            entity.Property(unit => unit.Name).HasMaxLength(50).IsRequired();
            entity.Property(unit => unit.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<RawMaterial>(entity =>
        {
            entity.ToTable("raw_materials");
            entity.HasKey(material => material.Id);
            entity.Property(material => material.Name).HasMaxLength(200).IsRequired();
            entity.Property(material => material.MinimumStock).HasPrecision(10, 2);
            entity.Property(material => material.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasOne(material => material.Unit)
                .WithMany(unit => unit.RawMaterials)
                .HasForeignKey(material => material.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Recipe>(entity =>
        {
            entity.ToTable("recipes");
            entity.HasKey(recipe => recipe.Id);
            entity.Property(recipe => recipe.QuantityRequired).HasPrecision(10, 3);
            entity.Property(recipe => recipe.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(recipe => new { recipe.ProductId, recipe.RawMaterialId }).IsUnique();
            entity.HasOne(recipe => recipe.Product)
                .WithMany(product => product.Recipes)
                .HasForeignKey(recipe => recipe.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(recipe => recipe.RawMaterial)
                .WithMany(material => material.Recipes)
                .HasForeignKey(recipe => recipe.RawMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BranchStock>(entity =>
        {
            entity.ToTable("branch_stocks");
            entity.HasKey(stock => stock.Id);
            entity.Property(stock => stock.CurrentStock).HasPrecision(12, 3);
            entity.Property(stock => stock.AverageCost).HasPrecision(12, 2);
            entity.Property(stock => stock.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(stock => new { stock.BranchId, stock.RawMaterialId }).IsUnique();
            entity.HasOne(stock => stock.Branch)
                .WithMany()
                .HasForeignKey(stock => stock.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(stock => stock.RawMaterial)
                .WithMany()
                .HasForeignKey(stock => stock.RawMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Purchase>(entity =>
        {
            entity.ToTable("purchases");
            entity.HasKey(purchase => purchase.Id);
            entity.Property(purchase => purchase.SupplierName).HasMaxLength(200);
            entity.Property(purchase => purchase.PaymentMethod).HasConversion<string>().HasMaxLength(20);
            entity.Property(purchase => purchase.TotalAmount).HasPrecision(12, 2);
            entity.Property(purchase => purchase.ReceiptImageUrl).HasMaxLength(500);
            entity.Property(purchase => purchase.Notes).HasMaxLength(1000);
            entity.Property(purchase => purchase.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(purchase => new { purchase.BranchId, purchase.PurchaseDate });
            entity.HasOne(purchase => purchase.Branch)
                .WithMany()
                .HasForeignKey(purchase => purchase.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(purchase => purchase.User)
                .WithMany()
                .HasForeignKey(purchase => purchase.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(purchase => purchase.Items)
                .WithOne(item => item.Purchase)
                .HasForeignKey(item => item.PurchaseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PurchaseItem>(entity =>
        {
            entity.ToTable("purchase_items");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Quantity).HasPrecision(12, 3);
            entity.Property(item => item.UnitPrice).HasPrecision(12, 2);
            entity.Property(item => item.Subtotal).HasPrecision(12, 2);
            entity.HasOne(item => item.RawMaterial)
                .WithMany()
                .HasForeignKey(item => item.RawMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Unit)
                .WithMany()
                .HasForeignKey(item => item.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("stock_movements");
            entity.HasKey(movement => movement.Id);
            entity.Property(movement => movement.MovementType).HasConversion<string>().HasMaxLength(30);
            entity.Property(movement => movement.Quantity).HasPrecision(12, 3);
            entity.Property(movement => movement.UnitCost).HasPrecision(12, 2);
            entity.Property(movement => movement.Notes).HasMaxLength(1000);
            entity.Property(movement => movement.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(movement => new { movement.BranchId, movement.CreatedAt });
            entity.HasIndex(movement => movement.ReferenceId);
            entity.HasOne(movement => movement.Branch)
                .WithMany()
                .HasForeignKey(movement => movement.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(movement => movement.RawMaterial)
                .WithMany()
                .HasForeignKey(movement => movement.RawMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(movement => movement.User)
                .WithMany()
                .HasForeignKey(movement => movement.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockOpname>(entity =>
        {
            entity.ToTable("stock_opnames");
            entity.HasKey(opname => opname.Id);
            entity.Property(opname => opname.Notes).HasMaxLength(1000);
            entity.Property(opname => opname.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(opname => new { opname.BranchId, opname.OpnameDate });
            entity.HasOne(opname => opname.Branch)
                .WithMany()
                .HasForeignKey(opname => opname.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(opname => opname.User)
                .WithMany()
                .HasForeignKey(opname => opname.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(opname => opname.Items)
                .WithOne(item => item.StockOpname)
                .HasForeignKey(item => item.StockOpnameId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StockOpnameItem>(entity =>
        {
            entity.ToTable("stock_opname_items");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.SystemStock).HasPrecision(12, 3);
            entity.Property(item => item.PhysicalStock).HasPrecision(12, 3);
            entity.Property(item => item.Difference).HasPrecision(12, 3);
            entity.Property(item => item.Reason).HasMaxLength(500).IsRequired();
            entity.HasOne(item => item.RawMaterial)
                .WithMany()
                .HasForeignKey(item => item.RawMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockTransfer>(entity =>
        {
            entity.ToTable("stock_transfers");
            entity.HasKey(transfer => transfer.Id);
            entity.Property(transfer => transfer.Quantity).HasPrecision(12, 3);
            entity.Property(transfer => transfer.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(transfer => transfer.Notes).HasMaxLength(1000);
            entity.HasIndex(transfer => new { transfer.FromBranchId, transfer.TransferDate });
            entity.HasIndex(transfer => new { transfer.ToBranchId, transfer.TransferDate });
            entity.HasOne(transfer => transfer.FromBranch)
                .WithMany()
                .HasForeignKey(transfer => transfer.FromBranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(transfer => transfer.ToBranch)
                .WithMany()
                .HasForeignKey(transfer => transfer.ToBranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(transfer => transfer.RawMaterial)
                .WithMany()
                .HasForeignKey(transfer => transfer.RawMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(transfer => transfer.SentByUser)
                .WithMany()
                .HasForeignKey(transfer => transfer.SentByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(transfer => transfer.ReceivedByUser)
                .WithMany()
                .HasForeignKey(transfer => transfer.ReceivedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DailyShift>(entity =>
        {
            entity.ToTable("daily_shifts");
            entity.HasKey(shift => shift.Id);
            entity.Property(shift => shift.OpeningCash).HasPrecision(12, 2);
            entity.Property(shift => shift.ExpectedCash).HasPrecision(12, 2);
            entity.Property(shift => shift.ActualCash).HasPrecision(12, 2);
            entity.Property(shift => shift.CashDifference).HasPrecision(12, 2);
            entity.Property(shift => shift.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(shift => shift.Notes).HasMaxLength(1000);
            entity.HasIndex(shift => shift.BranchId)
                .IsUnique()
                .HasFilter("\"Status\" = 'OPEN'");
            entity.HasIndex(shift => new { shift.BranchId, shift.OpenedAt });
            entity.HasOne(shift => shift.Branch)
                .WithMany()
                .HasForeignKey(shift => shift.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(shift => shift.OpenedByUser)
                .WithMany()
                .HasForeignKey(shift => shift.OpenedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(shift => shift.ClosedByUser)
                .WithMany()
                .HasForeignKey(shift => shift.ClosedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.OrderNumber).HasMaxLength(32).IsRequired();
            entity.Property(order => order.OrderType).HasConversion<string>().HasMaxLength(20);
            entity.Property(order => order.PaymentMethod).HasConversion<string>().HasMaxLength(30);
            entity.Property(order => order.Subtotal).HasPrecision(12, 2);
            entity.Property(order => order.DiscountAmount).HasPrecision(12, 2);
            entity.Property(order => order.TotalAmount).HasPrecision(12, 2);
            entity.Property(order => order.TotalCogs).HasPrecision(12, 2);
            entity.Property(order => order.PaidAmount).HasPrecision(12, 2);
            entity.Property(order => order.ChangeAmount).HasPrecision(12, 2);
            entity.Property(order => order.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(order => order.VoidReason).HasMaxLength(500);
            entity.Property(order => order.HasUncostedItems).HasDefaultValue(false);
            entity.Property(order => order.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(order => order.OrderNumber).IsUnique();
            entity.HasIndex(order => new { order.BranchId, order.CreatedAt });
            entity.HasIndex(order => order.DailyShiftId);
            entity.HasOne(order => order.Branch)
                .WithMany()
                .HasForeignKey(order => order.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.DailyShift)
                .WithMany(shift => shift.Orders)
                .HasForeignKey(order => order.DailyShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(order => order.User)
                .WithMany()
                .HasForeignKey(order => order.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(order => order.Items)
                .WithOne(item => item.Order)
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("order_items");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.UnitPrice).HasPrecision(12, 2);
            entity.Property(item => item.UnitCogs).HasPrecision(12, 2);
            entity.Property(item => item.Subtotal).HasPrecision(12, 2);
            entity.HasOne(item => item.Product)
                .WithMany()
                .HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.ToTable("expenses");
            entity.HasKey(expense => expense.Id);
            entity.Property(expense => expense.Category).HasConversion<string>().HasMaxLength(20);
            entity.Property(expense => expense.Description).HasMaxLength(300).IsRequired();
            entity.Property(expense => expense.Amount).HasPrecision(12, 2);
            entity.Property(expense => expense.ReceiptImageUrl).HasMaxLength(500);
            entity.Property(expense => expense.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.HasIndex(expense => new { expense.BranchId, expense.ExpenseDate });
            entity.HasIndex(expense => expense.DailyShiftId);
            entity.HasOne(expense => expense.Branch)
                .WithMany()
                .HasForeignKey(expense => expense.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(expense => expense.DailyShift)
                .WithMany(shift => shift.Expenses)
                .HasForeignKey(expense => expense.DailyShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(expense => expense.User)
                .WithMany()
                .HasForeignKey(expense => expense.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
