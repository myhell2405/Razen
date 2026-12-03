using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class RecipeService(AppDbContext dbContext) : IRecipeService
{
    public async Task<IReadOnlyList<RecipeResponse>?> GetForProductAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var productExists = await dbContext.Products.AnyAsync(product => product.Id == productId, cancellationToken);
        if (!productExists)
        {
            return null;
        }

        var recipes = await dbContext.Recipes.AsNoTracking()
            .Include(recipe => recipe.RawMaterial)
            .ThenInclude(material => material.Unit)
            .Where(recipe => recipe.ProductId == productId)
            .OrderBy(recipe => recipe.RawMaterial.Name)
            .ToListAsync(cancellationToken);
        return recipes.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<RecipeResponse>?> UpsertForProductAsync(
        Guid productId,
        BatchUpsertRecipesRequest request,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            return null;
        }

        var rawMaterialIds = request.Items.Select(item => item.RawMaterialId).ToArray();
        var foundMaterialCount = await dbContext.RawMaterials
            .CountAsync(material => rawMaterialIds.Contains(material.Id), cancellationToken);
        if (foundMaterialCount != rawMaterialIds.Distinct().Count())
        {
            throw new KeyNotFoundException("One or more selected raw materials were not found.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var existingRecipes = await dbContext.Recipes
            .Where(recipe => recipe.ProductId == productId)
            .ToListAsync(cancellationToken);
        var requestedIds = rawMaterialIds.ToHashSet();

        dbContext.Recipes.RemoveRange(
            existingRecipes.Where(recipe => !requestedIds.Contains(recipe.RawMaterialId)));

        foreach (var item in request.Items)
        {
            var existing = existingRecipes.FirstOrDefault(recipe => recipe.RawMaterialId == item.RawMaterialId);
            if (existing is null)
            {
                dbContext.Recipes.Add(new Recipe
                {
                    ProductId = productId,
                    RawMaterialId = item.RawMaterialId,
                    QuantityRequired = item.QuantityRequired
                });
            }
            else
            {
                existing.QuantityRequired = item.QuantityRequired;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetForProductAsync(productId, cancellationToken);
    }

    private static RecipeResponse ToResponse(Recipe recipe) =>
        new(
            recipe.Id,
            recipe.ProductId,
            recipe.RawMaterialId,
            recipe.RawMaterial.Name,
            recipe.RawMaterial.Unit.Name,
            recipe.QuantityRequired,
            UtcDateTime.ToOffset(recipe.CreatedAt));
}
