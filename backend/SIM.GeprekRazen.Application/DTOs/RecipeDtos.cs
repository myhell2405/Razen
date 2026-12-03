namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Ingredient and quantity used in a product recipe.</summary>
public sealed record RecipeItemRequest
{
    /// <summary>Raw material used by the recipe.</summary>
    public Guid RawMaterialId { get; init; }

    /// <summary>Amount of the material required for one product.</summary>
    public decimal QuantityRequired { get; init; }
}

/// <summary>Complete recipe composition submitted for batch upsert.</summary>
public sealed record BatchUpsertRecipesRequest
{
    /// <summary>Ingredient rows that make up the product recipe.</summary>
    public required IReadOnlyList<RecipeItemRequest> Items { get; init; }
}

/// <summary>Ingredient row returned as part of a product recipe.</summary>
public sealed record RecipeResponse(
    Guid Id,
    Guid ProductId,
    Guid RawMaterialId,
    string RawMaterialName,
    string UnitName,
    decimal QuantityRequired,
    DateTimeOffset CreatedAt);
