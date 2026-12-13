using System.Security.Claims;

namespace SIM.GeprekRazen.Api.Endpoints;

internal static class BranchAccess
{
    public static bool TryResolve(
        ClaimsPrincipal principal,
        Guid? requestedBranchId,
        out Guid? branchId)
    {
        var role = principal.FindFirst("Role")?.Value;
        if (role == "Owner")
        {
            branchId = requestedBranchId;
            return true;
        }

        var assignedBranchIds = GetAssignedBranchIds(principal);
        if (role is "Admin" or "Employee"
            && assignedBranchIds.Count > 0
            && (!requestedBranchId.HasValue || assignedBranchIds.Contains(requestedBranchId.Value)))
        {
            branchId = requestedBranchId ?? assignedBranchIds[0];
            return true;
        }

        branchId = null;
        return false;
    }

    public static IReadOnlyList<Guid> GetAssignedBranchIds(ClaimsPrincipal principal) =>
        principal.FindAll("BranchId")
            .Select(claim => Guid.TryParse(claim.Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

    public static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirst("UserId")?.Value, out userId);
}
