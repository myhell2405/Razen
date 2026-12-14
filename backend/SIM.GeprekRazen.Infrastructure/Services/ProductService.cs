using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class ProductService(AppDbContext dbContext) : IProductService
{
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        IQueryable<Product> query = dbContext.Products.AsNoTracking()
            .Include(product => product.Category)
            .Include(product => product.Recipes);
        if (categoryId.HasValue)
        {
            query = query.Where(product => product.CategoryId == categoryId.Value);
        }

        var products = await query.OrderBy(product => product.Name).ToListAsync(cancellationToken);
        return products.Select(ToResponse).ToList();
    }

    public async Task<ProductResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await dbContext.Products.AsNoTracking()
            .Include(product => product.Category)
            .Include(product => product.Recipes)
            .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);
        return product is null ? null : ToResponse(product);
    }

    public async Task<ProductResponse> CreateAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        var category = await GetCategoryAsync(request.CategoryId, cancellationToken);
        var product = new Product
        {
            CategoryId = category.Id,
            Category = category,
            Name = request.Name.Trim(),
            Price = request.Price,
            ImageUrl = request.ImageUrl
        };
        dbContext.Products.Add(product);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(product);
    }

    public async Task<ProductResponse?> UpdateAsync(
        Guid id,
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        var product = await dbContext.Products
            .Include(product => product.Category)
            .Include(product => product.Recipes)
            .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);
        if (product is null)
        {
            return null;
        }

        var category = await GetCategoryAsync(request.CategoryId, cancellationToken);
        product.CategoryId = category.Id;
        product.Category = category;
        product.Name = request.Name.Trim();
        product.Price = request.Price;
        product.ImageUrl = request.ImageUrl;
        product.IsActive = request.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(product);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await dbContext.Products
            .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);
        if (product is null)
        {
            return false;
        }

        product.IsActive = false;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<ProductCategory> GetCategoryAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.ProductCategories.FirstOrDefaultAsync(
            category => category.Id == id && category.IsActive,
            cancellationToken)
        ?? throw new KeyNotFoundException("The selected active product category was not found.");

    private static ProductResponse ToResponse(Product product) =>
        new(
            product.Id,
            product.CategoryId,
            product.Category.Name,
            product.Name,
            product.Price,
            product.ImageUrl,
            product.IsActive,
            product.Recipes.Count > 0,
            UtcDateTime.ToOffset(product.CreatedAt));
}
