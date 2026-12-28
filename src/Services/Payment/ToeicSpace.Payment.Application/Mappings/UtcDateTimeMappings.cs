namespace ToeicSpace.Payment.Application.Mappings;

public static class UtcDateTimeMappings
{
    /// <summary>Payment stores UTC, but MySQL reads come back without a kind and would serialise without the Z.</summary>
    public static DateTime AsUtc(this DateTime stored) => DateTime.SpecifyKind(stored, DateTimeKind.Utc);
}
