using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class CategoryEndpoints
{
    public static RouteGroupBuilder MapCategoryEndpoints(this RouteGroupBuilder api)
    {
        var categories = api.MapGroup("/categories")
            .WithTags("Categories")
            .RequireAuthorization();

        categories.MapGet("/", async (
                ICategoryService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllAsync(cancellationToken)))
            .WithName("GetCategories")
            .WithSummary("List product categories, including inactive categories.");

        categories.MapGet("/{id:guid}", async Task<Results<Ok<CategoryResponse>, NotFound>> (
                Guid id,
                ICategoryService service,
                CancellationToken cancellationToken) =>
            {
                var category = await service.GetByIdAsync(id, cancellationToken);
                return category is null ? TypedResults.NotFound() : TypedResults.Ok(category);
            })
            .WithName("GetCategoryById")
            .WithSummary("Get a product category by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        categories.MapPost("/", async Task<Created<CategoryResponse>> (
                CreateCategoryRequest request,
                ICategoryService service,
                CancellationToken cancellationToken) =>
            {
                var category = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/categories/{category.Id}", category);
            })
            .RequireAuthorization("ManagerOwner")
            .AddEndpointFilter<ValidationEndpointFilter<CreateCategoryRequest>>()
            .WithName("CreateCategory")
            .WithSummary("Create a product category.")
            .ProducesValidationProblem();

        categories.MapPut("/{id:guid}", async Task<Results<Ok<CategoryResponse>, NotFound>> (
                Guid id,
                UpdateCategoryRequest request,
                ICategoryService service,
                CancellationToken cancellationToken) =>
            {
                var category = await service.UpdateAsync(id, request, cancellationToken);
                return category is null ? TypedResults.NotFound() : TypedResults.Ok(category);
            })
            .RequireAuthorization("ManagerOwner")
            .AddEndpointFilter<ValidationEndpointFilter<UpdateCategoryRequest>>()
            .WithName("UpdateCategory")
            .WithSummary("Update or reactivate a product category.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        categories.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
                Guid id,
                ICategoryService service,
                CancellationToken cancellationToken) =>
            {
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .RequireAuthorization("ManagerOwner")
            .WithName("DeleteCategory")
            .WithSummary("Soft-delete a product category.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
