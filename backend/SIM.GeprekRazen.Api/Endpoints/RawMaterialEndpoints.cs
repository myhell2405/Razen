using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class RawMaterialEndpoints
{
    public static RouteGroupBuilder MapRawMaterialEndpoints(this RouteGroupBuilder api)
    {
        var materials = api.MapGroup("/raw-materials")
            .WithTags("Raw Materials")
            .RequireAuthorization("ManagerOwner");

        materials.MapGet("/", async (
                IRawMaterialService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllAsync(cancellationToken)))
            .WithName("GetRawMaterials")
            .WithSummary("List raw materials and their stock alert thresholds.");

        materials.MapGet("/{id:guid}", async Task<Results<Ok<RawMaterialResponse>, NotFound>> (
                Guid id,
                IRawMaterialService service,
                CancellationToken cancellationToken) =>
            {
                var material = await service.GetByIdAsync(id, cancellationToken);
                return material is null ? TypedResults.NotFound() : TypedResults.Ok(material);
            })
            .WithName("GetRawMaterialById")
            .WithSummary("Get a raw material by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        materials.MapPost("/", async Task<Created<RawMaterialResponse>> (
                CreateRawMaterialRequest request,
                IRawMaterialService service,
                CancellationToken cancellationToken) =>
            {
                var material = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/raw-materials/{material.Id}", material);
            })
            .RequireAuthorization("Manager")
            .AddEndpointFilter<ValidationEndpointFilter<CreateRawMaterialRequest>>()
            .WithName("CreateRawMaterial")
            .WithSummary("Create a raw material.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        materials.MapPut("/{id:guid}", async Task<Results<Ok<RawMaterialResponse>, NotFound>> (
                Guid id,
                UpdateRawMaterialRequest request,
                IRawMaterialService service,
                CancellationToken cancellationToken) =>
            {
                var material = await service.UpdateAsync(id, request, cancellationToken);
                return material is null ? TypedResults.NotFound() : TypedResults.Ok(material);
            })
            .RequireAuthorization("Manager")
            .AddEndpointFilter<ValidationEndpointFilter<UpdateRawMaterialRequest>>()
            .WithName("UpdateRawMaterial")
            .WithSummary("Update a raw material and its minimum-stock threshold.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        materials.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
                Guid id,
                IRawMaterialService service,
                CancellationToken cancellationToken) =>
            {
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .RequireAuthorization("Manager")
            .WithName("DeleteRawMaterial")
            .WithSummary("Delete a raw material that is not used in a recipe.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
