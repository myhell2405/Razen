namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Data required to create a product category.</summary>
public sealed record CreateCategoryRequest
{
    /// <summary>Category name.</summary>
    public required string Name { get; init; }
    public string? ImageUrl { get; init; }
}

/// <summary>Data used to update a product category.</summary>
public sealed record UpdateCategoryRequest
{
    /// <summary>Category name.</summary>
    public required string Name { get; init; }

    /// <summary>Whether the category is available for new products.</summary>
    public required bool IsActive { get; init; }
    public string? ImageUrl { get; init; }
}

/// <summary>Product category details returned by the API.</summary>
public sealed record CategoryResponse(Guid Id, string Name, string? ImageUrl, bool IsActive, DateTimeOffset CreatedAt);

/// <summary>Data required to create a product.</summary>
public sealed record CreateProductRequest
{
    /// <summary>Category containing this product.</summary>
    public Guid CategoryId { get; init; }

    /// <summary>Product name.</summary>
    public required string Name { get; init; }

    /// <summary>Retail price in the local currency.</summary>
    public decimal Price { get; init; }
    public string? ImageUrl { get; init; }
}

/// <summary>Data used to update a product.</summary>
public sealed record UpdateProductRequest
{
    /// <summary>Category containing this product.</summary>
    public Guid CategoryId { get; init; }

    /// <summary>Product name.</summary>
    public required string Name { get; init; }

    /// <summary>Retail price in the local currency.</summary>
    public decimal Price { get; init; }

    /// <summary>Whether the product can be sold.</summary>
    public required bool IsActive { get; init; }
    public string? ImageUrl { get; init; }
}

/// <summary>Product details returned by the API.</summary>
public sealed record ProductResponse(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Name,
    decimal Price,
    string? ImageUrl,
    bool IsActive,
    bool HasRecipe,
    DateTimeOffset CreatedAt);

/// <summary>Data required to create a measurement unit.</summary>
public sealed record CreateUnitRequest
{
    /// <summary>Unit label, such as kg, gram, pcs, ekor, or ml.</summary>
    public required string Name { get; init; }
}

/// <summary>Data used to update a measurement unit.</summary>
public sealed record UpdateUnitRequest
{
    /// <summary>Unit label, such as kg, gram, pcs, ekor, or ml.</summary>
    public required string Name { get; init; }
}

/// <summary>Measurement unit details returned by the API.</summary>
public sealed record UnitResponse(Guid Id, string Name, DateTimeOffset CreatedAt);

/// <summary>Data required to create a raw material.</summary>
public sealed record CreateRawMaterialRequest
{
    /// <summary>Unit used to measure this material.</summary>
    public Guid UnitId { get; init; }

    /// <summary>Raw material name.</summary>
    public required string Name { get; init; }

    /// <summary>Minimum stock threshold that raises a replenishment alert.</summary>
    public decimal MinimumStock { get; init; }
}

/// <summary>Data used to update a raw material.</summary>
public sealed record UpdateRawMaterialRequest
{
    /// <summary>Unit used to measure this material.</summary>
    public Guid UnitId { get; init; }

    /// <summary>Raw material name.</summary>
    public required string Name { get; init; }

    /// <summary>Minimum stock threshold that raises a replenishment alert.</summary>
    public decimal MinimumStock { get; init; }
}

/// <summary>Raw material details returned by the API.</summary>
public sealed record RawMaterialResponse(
    Guid Id,
    Guid UnitId,
    string UnitName,
    string Name,
    decimal MinimumStock,
    DateTimeOffset CreatedAt);
