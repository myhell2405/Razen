using FluentValidation;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Application.Validation;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Username).NotEmpty().MaximumLength(80);
        RuleFor(request => request.Password).NotEmpty().MaximumLength(72);
    }
}

public sealed class CreateBranchRequestValidator : AbstractValidator<CreateBranchRequest>
{
    public CreateBranchRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(150);
        RuleFor(request => request.Address).NotEmpty().MaximumLength(500);
    }
}

public sealed class UpdateBranchRequestValidator : AbstractValidator<UpdateBranchRequest>
{
    public UpdateBranchRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(150);
        RuleFor(request => request.Address).NotEmpty().MaximumLength(500);
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(200);
        RuleFor(request => request.Username).NotEmpty().MaximumLength(80);
        RuleFor(request => request.Password).NotEmpty().MinimumLength(8).MaximumLength(72);
        RuleFor(request => request.Role).IsInEnum();
        RuleFor(request => request.BranchIds).NotNull();
        RuleFor(request => request.BranchIds)
            .Must((request, branchIds) => UserBranchRules.HasValidBranchCount(request.Role, branchIds))
            .WithMessage("Owner tidak boleh memilih cabang, Manajer wajib memilih 1 atau 2 cabang, dan Kasir wajib memilih tepat 1 cabang.");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(200);
        RuleFor(request => request.Username).NotEmpty().MaximumLength(80);
        RuleFor(request => request.Password)
            .Must(password => string.IsNullOrEmpty(password) || password.Length >= 8)
            .WithMessage("A replacement password must contain at least 8 characters.")
            .MaximumLength(72);
        RuleFor(request => request.Role).IsInEnum();
        RuleFor(request => request.BranchIds).NotNull();
        RuleFor(request => request.BranchIds)
            .Must((request, branchIds) => UserBranchRules.HasValidBranchCount(request.Role, branchIds))
            .WithMessage("Owner tidak boleh memilih cabang, Manajer wajib memilih 1 atau 2 cabang, dan Kasir wajib memilih tepat 1 cabang.");
    }
}

internal static class UserBranchRules
{
    public static bool HasValidBranchCount(UserRole role, IReadOnlyList<Guid>? branchIds)
    {
        if (branchIds is null || branchIds.Distinct().Count() != branchIds.Count) return false;
        return role switch
        {
            UserRole.Owner => branchIds.Count == 0,
            UserRole.Admin => branchIds.Count is >= 1 and <= 2,
            UserRole.Employee => branchIds.Count == 1,
            _ => false
        };
    }
}

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(150);
        RuleFor(request => request.ImageUrl).MaximumLength(500);
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(150);
        RuleFor(request => request.ImageUrl).MaximumLength(500);
    }
}

public sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(request => request.CategoryId).NotEmpty();
        RuleFor(request => request.Name).NotEmpty().MaximumLength(200);
        RuleFor(request => request.Price).GreaterThan(0).PrecisionScale(12, 2, false);
        RuleFor(request => request.ImageUrl).MaximumLength(500);
    }
}

public sealed class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(request => request.CategoryId).NotEmpty();
        RuleFor(request => request.Name).NotEmpty().MaximumLength(200);
        RuleFor(request => request.Price).GreaterThan(0).PrecisionScale(12, 2, false);
        RuleFor(request => request.ImageUrl).MaximumLength(500);
    }
}

public sealed class CreateUnitRequestValidator : AbstractValidator<CreateUnitRequest>
{
    public CreateUnitRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(50);
    }
}

public sealed class UpdateUnitRequestValidator : AbstractValidator<UpdateUnitRequest>
{
    public UpdateUnitRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(50);
    }
}

public sealed class CreateRawMaterialRequestValidator : AbstractValidator<CreateRawMaterialRequest>
{
    public CreateRawMaterialRequestValidator()
    {
        RuleFor(request => request.UnitId).NotEmpty();
        RuleFor(request => request.Name).NotEmpty().MaximumLength(200);
        RuleFor(request => request.MinimumStock).GreaterThanOrEqualTo(0).PrecisionScale(10, 2, false);
    }
}

public sealed class UpdateRawMaterialRequestValidator : AbstractValidator<UpdateRawMaterialRequest>
{
    public UpdateRawMaterialRequestValidator()
    {
        RuleFor(request => request.UnitId).NotEmpty();
        RuleFor(request => request.Name).NotEmpty().MaximumLength(200);
        RuleFor(request => request.MinimumStock).GreaterThanOrEqualTo(0).PrecisionScale(10, 2, false);
    }
}

public sealed class RecipeItemRequestValidator : AbstractValidator<RecipeItemRequest>
{
    public RecipeItemRequestValidator()
    {
        RuleFor(item => item.RawMaterialId).NotEmpty();
        RuleFor(item => item.QuantityRequired).GreaterThan(0).PrecisionScale(10, 3, false);
    }
}

public sealed class BatchUpsertRecipesRequestValidator : AbstractValidator<BatchUpsertRecipesRequest>
{
    public BatchUpsertRecipesRequestValidator()
    {
        RuleFor(request => request.Items).NotNull();
        RuleForEach(request => request.Items).SetValidator(new RecipeItemRequestValidator());
        RuleFor(request => request.Items)
            .Must(items => items.Select(item => item.RawMaterialId).Distinct().Count() == items.Count)
            .WithMessage("Each raw material can only appear once in a product recipe.");
    }
}

public sealed class PurchaseItemRequestValidator : AbstractValidator<PurchaseItemRequest>
{
    public PurchaseItemRequestValidator()
    {
        RuleFor(item => item.RawMaterialId).NotEmpty();
        RuleFor(item => item.UnitId).NotEmpty();
        RuleFor(item => item.Quantity).GreaterThan(0).PrecisionScale(12, 3, false);
        RuleFor(item => item.UnitPrice).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, false);
    }
}

public sealed class CreatePurchaseRequestValidator : AbstractValidator<CreatePurchaseRequest>
{
    public CreatePurchaseRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.PurchaseDate).NotEmpty();
        RuleFor(request => request.PaymentMethod).IsInEnum();
        RuleFor(request => request.SupplierName).MaximumLength(200);
        RuleFor(request => request.Notes).MaximumLength(1000);
        RuleFor(request => request.Items).NotNull().NotEmpty();
        RuleForEach(request => request.Items).SetValidator(new PurchaseItemRequestValidator());
        RuleFor(request => request.Items)
            .Must(items => items is not null
                && items.Select(item => item.RawMaterialId).Distinct().Count() == items.Count)
            .WithMessage("A raw material can only appear once in a purchase.");
    }
}

public sealed class CreateStockAdjustmentRequestValidator : AbstractValidator<CreateStockAdjustmentRequest>
{
    public CreateStockAdjustmentRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.RawMaterialId).NotEmpty();
        RuleFor(request => request.MovementType)
            .Must(type => type is StockMovementType.WASTE_SPOILAGE or StockMovementType.STAFF_MEAL)
            .WithMessage("Only waste/spoilage and staff-meal adjustments are supported.");
        RuleFor(request => request.Quantity).GreaterThan(0).PrecisionScale(12, 3, false);
        RuleFor(request => request.Reason)
            .Must(reason => !string.IsNullOrWhiteSpace(reason))
            .WithMessage("A reason is required.")
            .MaximumLength(500);
    }
}

public sealed class CreateProductionConsumptionRequestValidator : AbstractValidator<CreateProductionConsumptionRequest>
{
    public CreateProductionConsumptionRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.ProductId).NotEmpty();
        RuleFor(request => request.ProductQuantity).GreaterThan(0);
        RuleFor(request => request.ReferenceId).Must(id => !id.HasValue || id.Value != Guid.Empty);
        RuleFor(request => request.Notes).MaximumLength(1000);
    }
}

public sealed class StockOpnameItemRequestValidator : AbstractValidator<StockOpnameItemRequest>
{
    public StockOpnameItemRequestValidator()
    {
        RuleFor(item => item.RawMaterialId).NotEmpty();
        RuleFor(item => item.PhysicalStock).GreaterThanOrEqualTo(0).PrecisionScale(12, 3, false);
        RuleFor(item => item.Reason).MaximumLength(500);
    }
}

public sealed class CreateStockOpnameRequestValidator : AbstractValidator<CreateStockOpnameRequest>
{
    public CreateStockOpnameRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.OpnameDate).NotEmpty();
        RuleFor(request => request.Notes).MaximumLength(1000);
        RuleFor(request => request.Items).NotNull().NotEmpty();
        RuleForEach(request => request.Items).SetValidator(new StockOpnameItemRequestValidator());
        RuleFor(request => request.Items)
            .Must(items => items is not null
                && items.Select(item => item.RawMaterialId).Distinct().Count() == items.Count)
            .WithMessage("A raw material can only appear once in a stock opname.");
    }
}

public sealed class CreateStockTransferRequestValidator : AbstractValidator<CreateStockTransferRequest>
{
    public CreateStockTransferRequestValidator()
    {
        RuleFor(request => request.FromBranchId).NotEmpty();
        RuleFor(request => request.ToBranchId).NotEmpty();
        RuleFor(request => request.ToBranchId)
            .NotEqual(request => request.FromBranchId)
            .WithMessage("Source and destination branches must be different.");
        RuleFor(request => request.RawMaterialId).NotEmpty();
        RuleFor(request => request.Quantity).GreaterThan(0).PrecisionScale(12, 3, false);
        RuleFor(request => request.Notes).MaximumLength(1000);
    }
}

public sealed class OpenDailyShiftRequestValidator : AbstractValidator<OpenDailyShiftRequest>
{
    public OpenDailyShiftRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.OpeningCash)
            .GreaterThanOrEqualTo(0)
            .PrecisionScale(12, 2, false);
        RuleFor(request => request.Notes).MaximumLength(1000);
    }
}

public sealed class CloseDailyShiftRequestValidator : AbstractValidator<CloseDailyShiftRequest>
{
    public CloseDailyShiftRequestValidator()
    {
        RuleFor(request => request.ActualCash)
            .GreaterThanOrEqualTo(0)
            .PrecisionScale(12, 2, false);
        RuleFor(request => request.Notes).MaximumLength(1000);
    }
}

public sealed class OrderItemRequestValidator : AbstractValidator<OrderItemRequest>
{
    public OrderItemRequestValidator()
    {
        RuleFor(item => item.ProductId).NotEmpty();
        RuleFor(item => item.Quantity).GreaterThan(0).LessThanOrEqualTo(10000);
    }
}

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.OrderType).IsInEnum();
        RuleFor(request => request.PaymentMethod).IsInEnum();
        RuleFor(request => request.DiscountAmount)
            .GreaterThanOrEqualTo(0)
            .PrecisionScale(12, 2, false);
        RuleFor(request => request.PaidAmount)
            .GreaterThanOrEqualTo(0)
            .PrecisionScale(12, 2, false);
        RuleFor(request => request.Items).NotNull().NotEmpty().Must(items =>
            items is not null
            && items.GroupBy(item => item.ProductId).All(group => group.Count() == 1));
        RuleForEach(request => request.Items).SetValidator(new OrderItemRequestValidator());
    }
}

public sealed class VoidOrderRequestValidator : AbstractValidator<VoidOrderRequest>
{
    public VoidOrderRequestValidator()
    {
        RuleFor(request => request.VoidReason).NotEmpty().MaximumLength(500);
    }
}

public sealed class CreateExpenseRequestValidator : AbstractValidator<CreateExpenseRequest>
{
    public CreateExpenseRequestValidator()
    {
        RuleFor(request => request.BranchId).NotEmpty();
        RuleFor(request => request.Category).IsInEnum();
        RuleFor(request => request.Description).NotEmpty().MaximumLength(300);
        RuleFor(request => request.Amount).GreaterThan(0).PrecisionScale(12, 2, false);
        RuleFor(request => request.ExpenseDate).NotEmpty();
        RuleFor(request => request.ReceiptImageUrl)
            .MaximumLength(500)
            .Must(ReceiptUrlValidation.IsSafe)
            .WithMessage("ReceiptImageUrl must use HTTP(S) or a local /uploads/ path.");
    }
}

public sealed class UpdateExpenseRequestValidator : AbstractValidator<UpdateExpenseRequest>
{
    public UpdateExpenseRequestValidator()
    {
        RuleFor(request => request.Category).IsInEnum();
        RuleFor(request => request.Description).NotEmpty().MaximumLength(300);
        RuleFor(request => request.Amount).GreaterThan(0).PrecisionScale(12, 2, false);
        RuleFor(request => request.ExpenseDate).NotEmpty();
        RuleFor(request => request.ReceiptImageUrl)
            .MaximumLength(500)
            .Must(ReceiptUrlValidation.IsSafe)
            .WithMessage("ReceiptImageUrl must use HTTP(S) or a local /uploads/ path.");
    }
}

internal static class ReceiptUrlValidation
{
    public static bool IsSafe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }
        if (value.StartsWith("/uploads/", StringComparison.Ordinal))
        {
            var decodedPath = Uri.UnescapeDataString(value);
            return decodedPath.StartsWith("/uploads/", StringComparison.Ordinal)
                && !decodedPath.Contains('\\')
                && !decodedPath.Contains('\0')
                && !decodedPath.Split('/').Contains("..", StringComparer.Ordinal);
        }
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }
}
