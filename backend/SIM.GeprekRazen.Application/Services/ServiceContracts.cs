using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Application.Services;

public interface IAuthService
{
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}

public interface IBranchService
{
    Task<IReadOnlyList<BranchResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<BranchResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<BranchResponse> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken);
    Task<BranchResponse?> UpdateAsync(Guid id, UpdateBranchRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IUserService
{
    Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<UserResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<UserResponse?> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<CategoryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<CategoryResponse> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken);
    Task<CategoryResponse?> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(Guid? categoryId, CancellationToken cancellationToken);
    Task<ProductResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken);
    Task<ProductResponse?> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IUnitService
{
    Task<IReadOnlyList<UnitResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<UnitResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<UnitResponse> CreateAsync(CreateUnitRequest request, CancellationToken cancellationToken);
    Task<UnitResponse?> UpdateAsync(Guid id, UpdateUnitRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IRawMaterialService
{
    Task<IReadOnlyList<RawMaterialResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<RawMaterialResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<RawMaterialResponse> CreateAsync(CreateRawMaterialRequest request, CancellationToken cancellationToken);
    Task<RawMaterialResponse?> UpdateAsync(Guid id, UpdateRawMaterialRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IRecipeService
{
    Task<IReadOnlyList<RecipeResponse>?> GetForProductAsync(Guid productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RecipeResponse>?> UpsertForProductAsync(
        Guid productId,
        BatchUpsertRecipesRequest request,
        CancellationToken cancellationToken);
}

public interface IInventoryService
{
    Task<IReadOnlyList<BranchStockResponse>> GetStocksAsync(
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<StockMovementResponse>> GetMovementsAsync(
        Guid? branchId,
        Guid? rawMaterialId,
        Guid? referenceId,
        CancellationToken cancellationToken);
    Task<StockMovementResponse?> GetMovementByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<PurchaseResponse>> GetPurchasesAsync(
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<PurchaseResponse?> GetPurchaseByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<PurchaseResponse> CreatePurchaseAsync(
        CreatePurchaseRequest request,
        Guid userId,
        string? receiptImageUrl,
        CancellationToken cancellationToken);
    Task<StockAdjustmentResponse> CreateAdjustmentAsync(
        CreateStockAdjustmentRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<ProductionConsumptionResponse> CreateProductionConsumptionAsync(
        CreateProductionConsumptionRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<StockOpnameResponse>> GetStockOpnamesAsync(
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<StockOpnameResponse?> GetStockOpnameByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<StockOpnameResponse> CreateStockOpnameAsync(
        CreateStockOpnameRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<StockTransferResponse>> GetStockTransfersAsync(
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<StockTransferResponse?> GetStockTransferByIdAsync(
        Guid id,
        Guid? branchId,
        CancellationToken cancellationToken);
    Task<StockTransferResponse> CreateStockTransferAsync(
        CreateStockTransferRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<StockTransferResponse> ReceiveStockTransferAsync(
        Guid transferId,
        Guid userId,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
}

public interface IDailyShiftService
{
    Task<IReadOnlyList<DailyShiftResponse>> GetAllAsync(
        Guid? branchId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken);
    Task<DailyShiftResponse?> GetCurrentAsync(Guid branchId, CancellationToken cancellationToken);
    Task<DailyShiftResponse> OpenAsync(
        OpenDailyShiftRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<DailyShiftResponse?> CloseAsync(
        Guid id,
        CloseDailyShiftRequest request,
        Guid userId,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
}

public interface IOrderService
{
    Task<IReadOnlyList<OrderResponse>> GetAllAsync(
        Guid? branchId,
        Guid? shiftId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        OrderStatus? status,
        CancellationToken cancellationToken);
    Task<OrderResponse?> GetByIdAsync(
        Guid id,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
    Task<OrderResponse> CreateAsync(
        CreateOrderRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<OrderResponse?> VoidAsync(
        Guid id,
        VoidOrderRequest request,
        Guid userId,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
}

public interface IExpenseService
{
    Task<IReadOnlyList<ExpenseResponse>> GetAllAsync(
        Guid? branchId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        ExpenseCategory? category,
        CancellationToken cancellationToken);
    Task<ExpenseResponse?> GetByIdAsync(
        Guid id,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
    Task<ExpenseResponse> CreateAsync(
        CreateExpenseRequest request,
        Guid userId,
        CancellationToken cancellationToken);
    Task<ExpenseResponse?> UpdateAsync(
        Guid id,
        UpdateExpenseRequest request,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
    Task<bool> DeleteAsync(
        Guid id,
        Guid? allowedBranchId,
        CancellationToken cancellationToken);
}

public interface IReportService
{
    Task<DashboardReportResponse> GetDashboardAsync(
        Guid? branchId,
        DateOnly? startDate,
        DateOnly? endDate,
        bool includeFinancials,
        CancellationToken cancellationToken);
    Task<ProfitLossReportResponse> GetProfitLossAsync(
        Guid? branchId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken);
    Task<DiscrepanciesReportResponse> GetDiscrepanciesAsync(
        Guid? branchId,
        DateOnly? startDate,
        DateOnly? endDate,
        CancellationToken cancellationToken);
}
