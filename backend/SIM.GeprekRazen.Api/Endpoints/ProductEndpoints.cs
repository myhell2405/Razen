using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class ProductEndpoints
{
    public static RouteGroupBuilder MapProductEndpoints(this RouteGroupBuilder api)
    {
        var products = api.MapGroup("/products")
            .WithTags("Products")
            .RequireAuthorization();

        products.MapGet("/", async (
                Guid? categoryId,
                IProductService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllAsync(categoryId, cancellationToken)))
            .WithName("GetProducts")
            .WithSummary("List products and optionally filter by category.")
            .WithDescription("Pass categoryId as a query parameter to filter products.");

        products.MapGet("/{id:guid}", async Task<Results<Ok<ProductResponse>, NotFound>> (
                Guid id,
                IProductService service,
                CancellationToken cancellationToken) =>
            {
                var product = await service.GetByIdAsync(id, cancellationToken);
                return product is null ? TypedResults.NotFound() : TypedResults.Ok(product);
            })
            .WithName("GetProductById")
            .WithSummary("Get a product by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        products.MapPost("/", async Task<Created<ProductResponse>> (
                CreateProductRequest request,
                IProductService service,
                CancellationToken cancellationToken) =>
            {
                var product = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/products/{product.Id}", product);
            })
            .RequireAuthorization("OwnerAdmin")
            .AddEndpointFilter<ValidationEndpointFilter<CreateProductRequest>>()
            .WithName("CreateProduct")
            .WithSummary("Create a product.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        products.MapPut("/{id:guid}", async Task<Results<Ok<ProductResponse>, NotFound>> (
                Guid id,
                UpdateProductRequest request,
                IProductService service,
                CancellationToken cancellationToken) =>
            {
                var product = await service.UpdateAsync(id, request, cancellationToken);
                return product is null ? TypedResults.NotFound() : TypedResults.Ok(product);
            })
            .RequireAuthorization("OwnerAdmin")
            .AddEndpointFilter<ValidationEndpointFilter<UpdateProductRequest>>()
            .WithName("UpdateProduct")
            .WithSummary("Update a product.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        products.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
                Guid id,
                IProductService service,
                CancellationToken cancellationToken) =>
            {
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .RequireAuthorization("OwnerAdmin")
            .WithName("DeleteProduct")
            .WithSummary("Soft-delete a product.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        var recipes = api.MapGroup("/products/{productId:guid}/recipes")
            .WithTags("Product Recipes")
            .RequireAuthorization();

        recipes.MapGet("/", async Task<Results<Ok<IReadOnlyList<RecipeResponse>>, NotFound>> (
                Guid productId,
                IRecipeService service,
                CancellationToken cancellationToken) =>
            {
                var items = await service.GetForProductAsync(productId, cancellationToken);
                return items is null ? TypedResults.NotFound() : TypedResults.Ok(items);
            })
            .WithName("GetProductRecipes")
            .WithSummary("Get the recipe composition for a product.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        recipes.MapPut("/", async Task<Results<Ok<IReadOnlyList<RecipeResponse>>, NotFound>> (
                Guid productId,
                BatchUpsertRecipesRequest request,
                IRecipeService service,
                CancellationToken cancellationToken) =>
            {
                var items = await service.UpsertForProductAsync(productId, request, cancellationToken);
                return items is null ? TypedResults.NotFound() : TypedResults.Ok(items);
            })
            .RequireAuthorization("OwnerAdmin")
            .AddEndpointFilter<ValidationEndpointFilter<BatchUpsertRecipesRequest>>()
            .WithName("UpsertProductRecipes")
            .WithSummary("Replace a product recipe with a validated batch of ingredient rows.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
