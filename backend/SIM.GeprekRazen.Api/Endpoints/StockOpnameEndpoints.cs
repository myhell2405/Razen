using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class StockOpnameEndpoints
{
    public static RouteGroupBuilder MapStockOpnameEndpoints(this RouteGroupBuilder api)
    {
        var opnames = api.MapGroup("/stock-opnames")
            .WithTags("Inventory - Stock Opname")
            .RequireAuthorization("Manager");

        opnames.MapGet("/", async Task<IResult> (
                Guid? branchId,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                return TypedResults.Ok(await service.GetStockOpnamesAsync(scopedBranchId, cancellationToken));
            })
            .WithName("GetStockOpnames")
            .WithSummary("List stock opname sessions.")
            .WithDescription("Owners may filter by branchId or omit it to view all branches. Admins and employees are restricted to their assigned branch.")
            .Produces<IReadOnlyList<StockOpnameResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        opnames.MapGet("/{id:guid}", async Task<Results<Ok<StockOpnameResponse>, ForbidHttpResult, NotFound>> (
                Guid id,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }

                var opname = await service.GetStockOpnameByIdAsync(id, scopedBranchId, cancellationToken);
                return opname is null ? TypedResults.NotFound() : TypedResults.Ok(opname);
            })
            .WithName("GetStockOpnameById")
            .WithSummary("Get a stock opname session by ID.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        opnames.MapPost("/", async Task<IResult> (
                CreateStockOpnameRequest request,
                HttpContext context,
                IInventoryService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }

                var result = await service.CreateStockOpnameAsync(request, userId, cancellationToken);
                return TypedResults.Created($"/api/v1/stock-opnames/{result.Id}", result);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateStockOpnameRequest>>()
            .WithName("CreateStockOpname")
            .WithSummary("Submit physical counts and reconcile branch stock.")
            .Produces<StockOpnameResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
