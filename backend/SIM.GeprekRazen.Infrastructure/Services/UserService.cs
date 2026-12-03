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
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);
        return users.Select(ToResponse).ToList();
    }

    public async Task<UserResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking()
            .Include(user => user.Branch)
            .FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        return user is null ? null : ToResponse(user);
    }

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var username = NormalizeUsername(request.Username);
        await EnsureUsernameAvailableAsync(username, null, cancellationToken);
        var branch = await GetAssignedBranchAsync(request.Role, request.BranchId, cancellationToken);

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Username = username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = request.Role,
            BranchId = branch?.Id,
            Branch = branch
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
            .FirstOrDefaultAsync(user => user.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var username = NormalizeUsername(request.Username);
        await EnsureUsernameAvailableAsync(username, id, cancellationToken);
        var branch = await GetAssignedBranchAsync(request.Role, request.BranchId, cancellationToken);

        user.FullName = request.FullName.Trim();
        user.Username = username;
        user.Role = request.Role;
        user.BranchId = branch?.Id;
        user.Branch = branch;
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

    private async Task<Branch?> GetAssignedBranchAsync(
        UserRole role,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        if (role != UserRole.Employee)
        {
            if (branchId.HasValue)
            {
                throw new ArgumentException("Owner and Admin accounts cannot be assigned to a branch.");
            }

            return null;
        }

        if (!branchId.HasValue)
        {
            throw new ArgumentException("Employee accounts must be assigned to a branch.");
        }

        var branch = await dbContext.Branches
            .FirstOrDefaultAsync(branch => branch.Id == branchId.Value && branch.IsActive, cancellationToken);
        return branch ?? throw new KeyNotFoundException("The selected active branch was not found.");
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
            user.FullName,
            user.Username,
            user.Role,
            user.IsActive,
            UtcDateTime.ToOffset(user.CreatedAt));
}
