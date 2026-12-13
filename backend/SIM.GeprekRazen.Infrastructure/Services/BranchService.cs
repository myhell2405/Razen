using Microsoft.EntityFrameworkCore;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Exceptions;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class BranchService(AppDbContext dbContext) : IBranchService
{
    public async Task<IReadOnlyList<BranchResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var branches = await dbContext.Branches.AsNoTracking()
            .OrderBy(branch => branch.Name)
            .ToListAsync(cancellationToken);
        return branches.Select(ToResponse).ToList();
    }

    public async Task<BranchResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches.AsNoTracking()
            .FirstOrDefaultAsync(branch => branch.Id == id, cancellationToken);
        return branch is null ? null : ToResponse(branch);
    }

    public async Task<BranchResponse> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken)
    {
        var branch = new Branch
        {
            Name = request.Name.Trim(),
            Address = request.Address.Trim()
        };
        dbContext.Branches.Add(branch);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(branch);
    }

    public async Task<BranchResponse?> UpdateAsync(
        Guid id,
        UpdateBranchRequest request,
        CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches
            .FirstOrDefaultAsync(branch => branch.Id == id, cancellationToken);
        if (branch is null)
        {
            return null;
        }

        branch.Name = request.Name.Trim();
        branch.Address = request.Address.Trim();
        branch.IsActive = request.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(branch);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches
            .FirstOrDefaultAsync(branch => branch.Id == id, cancellationToken);
        if (branch is null)
        {
            return false;
        }

        var hasAssignedUsers = await dbContext.Users.AnyAsync(user => user.BranchId == id, cancellationToken)
            || await dbContext.UserBranches.AnyAsync(assignment => assignment.BranchId == id, cancellationToken);
        var hasInventoryHistory = await dbContext.BranchStocks.AnyAsync(stock => stock.BranchId == id, cancellationToken)
            || await dbContext.Purchases.AnyAsync(purchase => purchase.BranchId == id, cancellationToken)
            || await dbContext.StockMovements.AnyAsync(movement => movement.BranchId == id, cancellationToken)
            || await dbContext.StockOpnames.AnyAsync(opname => opname.BranchId == id, cancellationToken)
            || await dbContext.StockTransfers.AnyAsync(
                transfer => transfer.FromBranchId == id || transfer.ToBranchId == id,
                cancellationToken);
        if (hasAssignedUsers || hasInventoryHistory)
        {
            throw new ResourceConflictException(
                "A branch with assigned users or inventory history cannot be deleted. Deactivate it instead.");
        }

        dbContext.Branches.Remove(branch);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static BranchResponse ToResponse(Branch branch) =>
        new(branch.Id, branch.Name, branch.Address, branch.IsActive, UtcDateTime.ToOffset(branch.CreatedAt));
}
