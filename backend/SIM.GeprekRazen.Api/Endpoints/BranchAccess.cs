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
        if (role is "Owner" or "Admin")
        {
            branchId = requestedBranchId;
            return true;
        }

        if (role == "Employee"
            && Guid.TryParse(principal.FindFirst("BranchId")?.Value, out var employeeBranchId)
            && (!requestedBranchId.HasValue || requestedBranchId.Value == employeeBranchId))
        {
            branchId = employeeBranchId;
            return true;
        }

        branchId = null;
        return false;
    }

    public static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirst("UserId")?.Value, out userId);
}
