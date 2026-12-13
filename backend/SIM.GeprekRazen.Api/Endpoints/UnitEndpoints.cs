using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class UnitEndpoints
{
    public static RouteGroupBuilder MapUnitEndpoints(this RouteGroupBuilder api)
    {
        var units = api.MapGroup("/units")
            .WithTags("Units")
            .RequireAuthorization("Manager");

        units.MapGet("/", async (
                IUnitService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllAsync(cancellationToken)))
            .WithName("GetUnits")
            .WithSummary("List measurement units.");

        units.MapGet("/{id:guid}", async Task<Results<Ok<UnitResponse>, NotFound>> (
                Guid id,
                IUnitService service,
                CancellationToken cancellationToken) =>
            {
                var unit = await service.GetByIdAsync(id, cancellationToken);
                return unit is null ? TypedResults.NotFound() : TypedResults.Ok(unit);
            })
            .WithName("GetUnitById")
            .WithSummary("Get a measurement unit by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        units.MapPost("/", async Task<Created<UnitResponse>> (
                CreateUnitRequest request,
                IUnitService service,
                CancellationToken cancellationToken) =>
            {
                var unit = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/units/{unit.Id}", unit);
            })
            .RequireAuthorization("Manager")
            .AddEndpointFilter<ValidationEndpointFilter<CreateUnitRequest>>()
            .WithName("CreateUnit")
            .WithSummary("Create a measurement unit.")
            .ProducesValidationProblem();

        units.MapPut("/{id:guid}", async Task<Results<Ok<UnitResponse>, NotFound>> (
                Guid id,
                UpdateUnitRequest request,
                IUnitService service,
                CancellationToken cancellationToken) =>
            {
                var unit = await service.UpdateAsync(id, request, cancellationToken);
                return unit is null ? TypedResults.NotFound() : TypedResults.Ok(unit);
            })
            .RequireAuthorization("Manager")
            .AddEndpointFilter<ValidationEndpointFilter<UpdateUnitRequest>>()
            .WithName("UpdateUnit")
            .WithSummary("Update a measurement unit.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        units.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
                Guid id,
                IUnitService service,
                CancellationToken cancellationToken) =>
            {
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .RequireAuthorization("Manager")
            .WithName("DeleteUnit")
            .WithSummary("Delete a unit that is not assigned to a raw material.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
