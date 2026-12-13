using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class StockEndpoints
{
    public static RouteGroupBuilder MapStockEndpoints(this RouteGroupBuilder api)
    {
        var stocks = api.MapGroup("/stocks")
            .WithTags("Inventory - Stocks")
            .RequireAuthorization("Manager");

        stocks.MapGet("/", async Task<IResult> (
                Guid? branchId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                return TypedResults.Ok(await service.GetStocksAsync(scopedBranchId, cancellationToken));
            })
            .WithName("GetBranchStocks")
            .WithSummary("List branch stock balances with minimum-stock alerts.")
            .WithDescription("Owners may filter by branchId or omit it to view all branches. Admins and employees are restricted to their assigned branch.")
            .Produces<IReadOnlyList<BranchStockResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        stocks.MapGet("/movements", async Task<IResult> (
                Guid? branchId,
                Guid? rawMaterialId,
                Guid? referenceId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                return TypedResults.Ok(await service.GetMovementsAsync(
                    scopedBranchId,
                    rawMaterialId,
                    referenceId,
                    cancellationToken));
            })
            .WithName("GetStockMovements")
            .WithSummary("List stock card movements.")
            .WithDescription("Owners may view all branches or filter by branch. Admins and employees are restricted to their assigned branch.")
            .Produces<IReadOnlyList<StockMovementResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        stocks.MapGet("/movements/{id:guid}", async Task<Results<Ok<StockMovementResponse>, ForbidHttpResult, NotFound>> (
                Guid id,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                var movement = await service.GetMovementByIdAsync(id, scopedBranchId, cancellationToken);
                return movement is null ? TypedResults.NotFound() : TypedResults.Ok(movement);
            })
            .WithName("GetStockMovementById")
            .WithSummary("Get a stock-card entry by ID.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        stocks.MapPost("/consumptions", async Task<IResult> (
                CreateProductionConsumptionRequest request,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }

                var result = await service.CreateProductionConsumptionAsync(request, userId, cancellationToken);
                var location = $"/api/v1/stocks/movements?branchId={result.BranchId}&referenceId={result.ReferenceId}";
                return TypedResults.Created(location, result);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateProductionConsumptionRequest>>()
            .WithName("CreateProductionConsumption")
            .WithSummary("Deduct recipe ingredients for a production or sale quantity.")
            .WithDescription("Requires an active product with a recipe configured by an Owner. Deducts all ingredients atomically.")
            .Produces<ProductionConsumptionResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        stocks.MapPost("/adjustments", async Task<IResult> (
                CreateStockAdjustmentRequest request,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }

                var result = await service.CreateAdjustmentAsync(request, userId, cancellationToken);
                return TypedResults.Created($"/api/v1/stocks/movements/{result.Id}", result);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateStockAdjustmentRequest>>()
            .WithName("CreateStockAdjustment")
            .WithSummary("Record a waste, spoilage, or staff-meal deduction.")
            .Produces<StockAdjustmentResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
