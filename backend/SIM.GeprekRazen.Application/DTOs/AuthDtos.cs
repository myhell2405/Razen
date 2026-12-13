namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Credentials used to sign in to the management system.</summary>
public sealed record LoginRequest
{
    /// <summary>Account username.</summary>
    public required string Username { get; init; }

    /// <summary>Plain-text account password supplied for verification.</summary>
    public required string Password { get; init; }
}

/// <summary>Public identity details for an authenticated account.</summary>
public sealed record AuthenticatedUserResponse(
    Guid Id,
    string Username,
    string FullName,
    string Role,
    Guid? BranchId,
    string? BranchName,
    IReadOnlyList<Guid> BranchIds,
    IReadOnlyList<string> BranchNames);

/// <summary>JWT access token and authenticated account details.</summary>
public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAt,
    AuthenticatedUserResponse User);
