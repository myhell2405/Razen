using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class BranchEndpoints
{
    public static RouteGroupBuilder MapBranchEndpoints(this RouteGroupBuilder api)
    {
        var branches = api.MapGroup("/branches")
            .WithTags("Branches")
            .RequireAuthorization("ManagerOwner");

        branches.MapGet("/", async Task<IResult> (
                HttpContext context,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                if (context.User.IsInRole("Owner"))
                {
                    return TypedResults.Ok(await service.GetAllAsync(cancellationToken));
                }

                var branchIds = BranchAccess.GetAssignedBranchIds(context.User);
                if (branchIds.Count == 0) return TypedResults.Forbid();
                var allBranches = await service.GetAllAsync(cancellationToken);
                return TypedResults.Ok(allBranches.Where(branch => branchIds.Contains(branch.Id)));
            })
            .WithName("GetBranches")
            .WithSummary("List branches available to the authenticated user.");

        branches.MapGet("/{id:guid}", async Task<IResult> (
                Guid id,
                HttpContext context,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, id, out _))
                {
                    return TypedResults.NotFound();
                }

                var branch = await service.GetByIdAsync(id, cancellationToken);
                return branch is null ? TypedResults.NotFound() : TypedResults.Ok(branch);
            })
            .WithName("GetBranchById")
            .WithSummary("Get a branch by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        branches.MapGet("/transfer-targets", async Task<IResult> (
                IBranchService service,
                CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken))
                .Where(branch => branch.IsActive)))
            .RequireAuthorization("Manager")
            .WithName("GetStockTransferTargets")
            .WithSummary("List active branches available as stock transfer destinations.");

        branches.MapPost("/", async Task<Created<BranchResponse>> (
                CreateBranchRequest request,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                var branch = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/branches/{branch.Id}", branch);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateBranchRequest>>()
            .RequireAuthorization("Owner")
            .WithName("CreateBranch")
            .WithSummary("Create a branch.")
            .ProducesValidationProblem();

        branches.MapPut("/{id:guid}", async Task<Results<Ok<BranchResponse>, NotFound>> (
                Guid id,
                UpdateBranchRequest request,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                var branch = await service.UpdateAsync(id, request, cancellationToken);
                return branch is null ? TypedResults.NotFound() : TypedResults.Ok(branch);
            })
            .AddEndpointFilter<ValidationEndpointFilter<UpdateBranchRequest>>()
            .RequireAuthorization("Owner")
            .WithName("UpdateBranch")
            .WithSummary("Update a branch.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem();

        branches.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
                Guid id,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .RequireAuthorization("Owner")
            .WithName("DeleteBranch")
            .WithSummary("Delete a branch that has no assigned users.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
