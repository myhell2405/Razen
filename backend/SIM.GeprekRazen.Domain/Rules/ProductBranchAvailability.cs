namespace SIM.GeprekRazen.Domain.Rules;

public static class ProductBranchAvailability
{
    public static bool IsAvailableAtBranch(string productName, string branchName)
    {
        var branchLabel = productName.LastIndexOf("(Cabang ", StringComparison.Ordinal);
        if (branchLabel < 0 || !productName.EndsWith(')'))
        {
            return true;
        }

        return string.Equals(
            productName[(branchLabel + 1)..^1],
            branchName,
            StringComparison.Ordinal);
    }
}
