namespace SIM.GeprekRazen.Infrastructure.Persistence;

internal static class UtcDateTime
{
    public static DateTimeOffset ToOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
