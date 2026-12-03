using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Exceptions;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class RawMaterialService(AppDbContext dbContext) : IRawMaterialService
{
    public async Task<IReadOnlyList<RawMaterialResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var materials = await dbContext.RawMaterials.AsNoTracking()
            .Include(material => material.Unit)
            .OrderBy(material => material.Name)
            .ToListAsync(cancellationToken);
        return materials.Select(ToResponse).ToList();
    }

    public async Task<RawMaterialResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var material = await dbContext.RawMaterials.AsNoTracking()
            .Include(material => material.Unit)
            .FirstOrDefaultAsync(material => material.Id == id, cancellationToken);
        return material is null ? null : ToResponse(material);
    }

    public async Task<RawMaterialResponse> CreateAsync(
        CreateRawMaterialRequest request,
        CancellationToken cancellationToken)
    {
        var unit = await GetUnitAsync(request.UnitId, cancellationToken);
        var material = new RawMaterial
        {
            UnitId = unit.Id,
            Unit = unit,
            Name = request.Name.Trim(),
            MinimumStock = request.MinimumStock
        };
        dbContext.RawMaterials.Add(material);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(material);
    }

    public async Task<RawMaterialResponse?> UpdateAsync(
        Guid id,
        UpdateRawMaterialRequest request,
        CancellationToken cancellationToken)
    {
        var material = await dbContext.RawMaterials.Include(material => material.Unit)
            .FirstOrDefaultAsync(material => material.Id == id, cancellationToken);
        if (material is null)
        {
            return null;
        }

        var unit = await GetUnitAsync(request.UnitId, cancellationToken);
        if (unit.Id != material.UnitId
            && (await dbContext.Recipes.AnyAsync(recipe => recipe.RawMaterialId == id, cancellationToken)
                || await dbContext.BranchStocks.AnyAsync(stock => stock.RawMaterialId == id, cancellationToken)
                || await dbContext.PurchaseItems.AnyAsync(item => item.RawMaterialId == id, cancellationToken)
                || await dbContext.StockMovements.AnyAsync(movement => movement.RawMaterialId == id, cancellationToken)
                || await dbContext.StockOpnameItems.AnyAsync(item => item.RawMaterialId == id, cancellationToken)
                || await dbContext.StockTransfers.AnyAsync(transfer => transfer.RawMaterialId == id, cancellationToken)))
        {
            throw new ResourceConflictException(
                "The stock unit cannot be changed after this material has recipe or inventory history.");
        }

        material.UnitId = unit.Id;
        material.Unit = unit;
        material.Name = request.Name.Trim();
        material.MinimumStock = request.MinimumStock;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(material);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var material = await dbContext.RawMaterials
            .FirstOrDefaultAsync(material => material.Id == id, cancellationToken);
        if (material is null)
        {
            return false;
        }

        if (await dbContext.Recipes.AnyAsync(recipe => recipe.RawMaterialId == id, cancellationToken)
            || await dbContext.BranchStocks.AnyAsync(stock => stock.RawMaterialId == id, cancellationToken)
            || await dbContext.PurchaseItems.AnyAsync(item => item.RawMaterialId == id, cancellationToken)
            || await dbContext.StockMovements.AnyAsync(movement => movement.RawMaterialId == id, cancellationToken)
            || await dbContext.StockOpnameItems.AnyAsync(item => item.RawMaterialId == id, cancellationToken)
            || await dbContext.StockTransfers.AnyAsync(transfer => transfer.RawMaterialId == id, cancellationToken))
        {
            throw new ResourceConflictException(
                "A raw material with recipe or inventory history cannot be deleted.");
        }

        dbContext.RawMaterials.Remove(material);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<Unit> GetUnitAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Units.FirstOrDefaultAsync(unit => unit.Id == id, cancellationToken)
        ?? throw new KeyNotFoundException("The selected measurement unit was not found.");

    private static RawMaterialResponse ToResponse(RawMaterial material) =>
        new(
            material.Id,
            material.UnitId,
            material.Unit.Name,
            material.Name,
            material.MinimumStock,
            UtcDateTime.ToOffset(material.CreatedAt));
}
