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
            .RequireAuthorization("OwnerAdmin");

        branches.MapGet("/", async (
                IBranchService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllAsync(cancellationToken)))
            .WithName("GetBranches")
            .WithSummary("List all branches.");

        branches.MapGet("/{id:guid}", async Task<Results<Ok<BranchResponse>, NotFound>> (
                Guid id,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                var branch = await service.GetByIdAsync(id, cancellationToken);
                return branch is null ? TypedResults.NotFound() : TypedResults.Ok(branch);
            })
            .WithName("GetBranchById")
            .WithSummary("Get a branch by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        branches.MapPost("/", async Task<Created<BranchResponse>> (
                CreateBranchRequest request,
                IBranchService service,
                CancellationToken cancellationToken) =>
            {
                var branch = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/branches/{branch.Id}", branch);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateBranchRequest>>()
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
            .WithName("DeleteBranch")
            .WithSummary("Delete a branch that has no assigned users.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
