using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class StockTransferEndpoints
{
    public static RouteGroupBuilder MapStockTransferEndpoints(this RouteGroupBuilder api)
    {
        var transfers = api.MapGroup("/stock-transfers")
            .WithTags("Inventory - Transfers")
            .RequireAuthorization("Manager");

        transfers.MapGet("/", async Task<IResult> (
                Guid? branchId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                return TypedResults.Ok(await service.GetStockTransfersAsync(scopedBranchId, cancellationToken));
            })
            .WithName("GetStockTransfers")
            .WithSummary("List inter-branch stock transfers.")
            .WithDescription("Managers can transfer stock from their assigned branch and receive stock sent to that branch.")
            .Produces<IReadOnlyList<StockTransferResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        transfers.MapGet("/{id:guid}", async Task<Results<Ok<StockTransferResponse>, ForbidHttpResult, NotFound>> (
                Guid id,
                Guid? branchId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                var transfer = await service.GetStockTransferByIdAsync(id, scopedBranchId, cancellationToken);
                return transfer is null ? TypedResults.NotFound() : TypedResults.Ok(transfer);
            })
            .WithName("GetStockTransferById")
            .WithSummary("Get an inter-branch transfer by ID.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        transfers.MapPost("/", async Task<IResult> (
                CreateStockTransferRequest request,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.FromBranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }

                var result = await service.CreateStockTransferAsync(request, userId, cancellationToken);
                return TypedResults.Created($"/api/v1/stock-transfers/{result.Id}", result);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateStockTransferRequest>>()
            .WithName("CreateStockTransfer")
            .WithSummary("Initiate a transfer and deduct source stock as pending.")
            .Produces<StockTransferResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        transfers.MapPut("/{id:guid}/receive", async Task<IResult> (
                Guid id,
                Guid? branchId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var allowedBranchId)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }

                var transfer = await service.ReceiveStockTransferAsync(
                    id,
                    userId,
                    allowedBranchId,
                    cancellationToken);
                return TypedResults.Ok(transfer);
            })
            .WithName("ReceiveStockTransfer")
            .WithSummary("Confirm receipt at the destination branch and add destination stock.")
            .Produces<StockTransferResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
