using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Exceptions;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class UnitService(AppDbContext dbContext) : IUnitService
{
    public async Task<IReadOnlyList<UnitResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var units = await dbContext.Units.AsNoTracking()
            .OrderBy(unit => unit.Name)
            .ToListAsync(cancellationToken);
        return units.Select(ToResponse).ToList();
    }

    public async Task<UnitResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var unit = await dbContext.Units.AsNoTracking()
            .FirstOrDefaultAsync(unit => unit.Id == id, cancellationToken);
        return unit is null ? null : ToResponse(unit);
    }

    public async Task<UnitResponse> CreateAsync(CreateUnitRequest request, CancellationToken cancellationToken)
    {
        var unit = new Unit { Name = request.Name.Trim() };
        dbContext.Units.Add(unit);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(unit);
    }

    public async Task<UnitResponse?> UpdateAsync(
        Guid id,
        UpdateUnitRequest request,
        CancellationToken cancellationToken)
    {
        var unit = await dbContext.Units.FirstOrDefaultAsync(unit => unit.Id == id, cancellationToken);
        if (unit is null)
        {
            return null;
        }

        unit.Name = request.Name.Trim();
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(unit);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var unit = await dbContext.Units.FirstOrDefaultAsync(unit => unit.Id == id, cancellationToken);
        if (unit is null)
        {
            return false;
        }

        if (await dbContext.RawMaterials.AnyAsync(material => material.UnitId == id, cancellationToken)
            || await dbContext.PurchaseItems.AnyAsync(item => item.UnitId == id, cancellationToken))
        {
            throw new ResourceConflictException(
                "A unit referenced by raw materials or purchase history cannot be deleted.");
        }

        dbContext.Units.Remove(unit);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static UnitResponse ToResponse(Unit unit) =>
        new(unit.Id, unit.Name, UtcDateTime.ToOffset(unit.CreatedAt));
}
