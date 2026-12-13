using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Data required to create a user account.</summary>
public sealed record CreateUserRequest
{
    /// <summary>Full name shown in the system.</summary>
    public required string FullName { get; init; }

    /// <summary>Unique sign-in username.</summary>
    public required string Username { get; init; }

    /// <summary>Initial password. It is hashed before storage.</summary>
    public required string Password { get; init; }

    /// <summary>Access role assigned to the account.</summary>
    public required UserRole Role { get; init; }

    /// <summary>Branch assignments: one or two for Admin, exactly one for Employee, none for Owner.</summary>
    public IReadOnlyList<Guid> BranchIds { get; init; } = Array.Empty<Guid>();
}

/// <summary>Data used to update a user account.</summary>
public sealed record UpdateUserRequest
{
    /// <summary>Full name shown in the system.</summary>
    public required string FullName { get; init; }

    /// <summary>Unique sign-in username.</summary>
    public required string Username { get; init; }

    /// <summary>Optional replacement password; omitted or empty leaves it unchanged.</summary>
    public string? Password { get; init; }

    /// <summary>Access role assigned to the account.</summary>
    public required UserRole Role { get; init; }

    /// <summary>Branch assignments: one or two for Admin, exactly one for Employee, none for Owner.</summary>
    public IReadOnlyList<Guid> BranchIds { get; init; } = Array.Empty<Guid>();

    /// <summary>Whether the account can sign in.</summary>
    public required bool IsActive { get; init; }
}

/// <summary>Public user details returned by the API.</summary>
public sealed record UserResponse(
    Guid Id,
    Guid? BranchId,
    string? BranchName,
    IReadOnlyList<Guid> BranchIds,
    IReadOnlyList<string> BranchNames,
    string FullName,
    string Username,
    UserRole Role,
    bool IsActive,
    DateTimeOffset CreatedAt);
