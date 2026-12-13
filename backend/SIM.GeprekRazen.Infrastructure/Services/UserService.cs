using Microsoft.EntityFrameworkCore;
using Npgsql;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Exceptions;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Domain.Enums;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Services;

public sealed class UserService(AppDbContext dbContext) : IUserService
{
    public async Task<IReadOnlyList<UserResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var users = await dbContext.Users.AsNoTracking()
            .Include(user => user.Branch)
            .Include(user => user.BranchAssignments).ThenInclude(assignment => assignment.Branch)
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);
        return users.Select(ToResponse).ToList();
    }

    public async Task<UserResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking()
            .Include(user => user.Branch)
            .Include(user => user.BranchAssignments).ThenInclude(assignment => assignment.Branch)
            .FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        return user is null ? null : ToResponse(user);
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var username = NormalizeUsername(request.Username);
        await EnsureUsernameAvailableAsync(username, null, cancellationToken);
        var branches = await GetAssignedBranchesAsync(request.Role, request.BranchIds, cancellationToken);
        var defaultBranch = branches.FirstOrDefault();

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = request.Role,
            BranchId = defaultBranch?.Id,
            Branch = defaultBranch,
            BranchAssignments = branches.Select(branch => new UserBranch
            {
                BranchId = branch.Id,
                Branch = branch
            }).ToList()
        };
        dbContext.Users.Add(user);
        await SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    public async Task<UserResponse?> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.Include(user => user.Branch)
            .Include(user => user.BranchAssignments).ThenInclude(assignment => assignment.Branch)
            .FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var username = NormalizeUsername(request.Username);
        await EnsureUsernameAvailableAsync(username, id, cancellationToken);
        var branches = await GetAssignedBranchesAsync(request.Role, request.BranchIds, cancellationToken);
        var defaultBranch = branches.FirstOrDefault();

        user.FullName = request.FullName.Trim();
        user.Username = username;
        user.Role = request.Role;
        user.BranchId = defaultBranch?.Id;
        user.Branch = defaultBranch;
        user.BranchAssignments.Clear();
        foreach (var branch in branches)
        {
            user.BranchAssignments.Add(new UserBranch { UserId = user.Id, BranchId = branch.Id, Branch = branch });
        }
        user.IsActive = request.IsActive;
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        await SaveChangesAsync(cancellationToken);
        return ToResponse(user);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        if (user is null)
        {
            return false;
        }

        if (await dbContext.Purchases.AnyAsync(purchase => purchase.UserId == id, cancellationToken)
            || await dbContext.StockMovements.AnyAsync(movement => movement.UserId == id, cancellationToken)
            || await dbContext.StockOpnames.AnyAsync(opname => opname.UserId == id, cancellationToken)
            || await dbContext.StockTransfers.AnyAsync(
                transfer => transfer.SentByUserId == id || transfer.ReceivedByUserId == id,
                cancellationToken))
        {
            throw new ResourceConflictException(
                "A user with purchase or inventory history cannot be deleted. Deactivate the account instead.");
        }

        dbContext.Users.Remove(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<IReadOnlyList<Branch>> GetAssignedBranchesAsync(
        UserRole role,
        IReadOnlyList<Guid> branchIds,
        CancellationToken cancellationToken)
    {
        if (role == UserRole.Owner)
        {
            if (branchIds.Count != 0)
            {
                throw new ArgumentException("Owner accounts cannot be assigned to branches.");
            }
            return Array.Empty<Branch>();
        }

        var expectedCountIsValid = role == UserRole.Admin
            ? branchIds.Count is >= 1 and <= 2
            : role == UserRole.Employee && branchIds.Count == 1;
        if (!expectedCountIsValid || branchIds.Distinct().Count() != branchIds.Count)
        {
            throw new ArgumentException("Managers need one or two branches; cashiers need exactly one branch.");
        }

        var branches = await dbContext.Branches
            .Where(branch => branchIds.Contains(branch.Id) && branch.IsActive)
            .ToListAsync(cancellationToken);
        if (branches.Count != branchIds.Count)
        {
            throw new KeyNotFoundException("One or more selected active branches were not found.");
        }
        return branches.OrderBy(branch => branch.Name).ToList();
    }

    private async Task EnsureUsernameAvailableAsync(
        string username,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        var exists = await dbContext.Users.AnyAsync(
            user => user.Username.ToLower() == username &&
                (!excludedId.HasValue || user.Id != excludedId.Value),
            cancellationToken);
        if (exists)
        {
            throw new ResourceConflictException("That username is already in use.");
        }
    }

    private static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ResourceConflictException("That username is already in use.");
        }
    }

    private static UserResponse ToResponse(User user) =>
        new(
            user.Id,
            user.BranchId,
            user.Branch?.Name,
            user.BranchAssignments.Select(assignment => assignment.Branch)
                .OrderBy(branch => branch.Name).Select(branch => branch.Id).ToArray(),
            user.BranchAssignments.Select(assignment => assignment.Branch)
                .OrderBy(branch => branch.Name).Select(branch => branch.Name).ToArray(),
            user.FullName,
            user.Username,
            user.Role,
            user.IsActive,
            UtcDateTime.ToOffset(user.CreatedAt));
}
