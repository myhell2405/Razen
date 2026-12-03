namespace SIM.GeprekRazen.Application.DTOs;

/// <summary>Data required to create a branch.</summary>
public sealed record CreateBranchRequest
{
    /// <summary>Display name of the branch.</summary>
    public required string Name { get; init; }

    /// <summary>Street address of the branch.</summary>
    public required string Address { get; init; }
}

/// <summary>Data used to update a branch.</summary>
public sealed record UpdateBranchRequest
{
    /// <summary>Display name of the branch.</summary>
    public required string Name { get; init; }

    /// <summary>Street address of the branch.</summary>
    public required string Address { get; init; }

    /// <summary>Whether the branch can be used.</summary>
    public required bool IsActive { get; init; }
}

/// <summary>Branch details returned by the API.</summary>
public sealed record BranchResponse(
    Guid Id,
    string Name,
    string Address,
    bool IsActive,
    DateTimeOffset CreatedAt);
