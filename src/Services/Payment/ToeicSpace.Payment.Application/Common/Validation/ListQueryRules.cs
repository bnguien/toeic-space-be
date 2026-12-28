using ToeicSpace.Payment.Domain.Exceptions;

namespace ToeicSpace.Payment.Application.Common.Validation;

/// <summary>Checks shared by the admin list queries. Anything invalid becomes a 400.</summary>
public static class ListQueryRules
{
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;

    public static void EnsurePagination(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize || page > int.MaxValue / pageSize)
            throw new PaymentException("invalid_pagination", "Invalid page or page size.", 400);
    }

    public static string? NormalizeSearch(string? search)
    {
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term)) return null;
        return term.Length <= MaxSearchLength
            ? term
            : throw new PaymentException("invalid_search", $"Search is limited to {MaxSearchLength} characters.", 400);
    }

    /// <summary>Accepts names only: Enum.TryParse would also let numbers and comma lists through.</summary>
    public static TEnum? ParseEnum<TEnum>(string? text, string field) where TEnum : struct, Enum
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        var name = Enum.GetNames<TEnum>().FirstOrDefault(x => x.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? throw new PaymentException($"invalid_{field}", $"Unknown {field}.", 400);
        return Enum.Parse<TEnum>(name);
    }

    public static (DateTime? From, DateTime? To) UtcRange(DateTime? from, DateTime? to)
    {
        var range = (From: ToUtc(from), To: ToUtc(to));
        if (range.From >= range.To)
            throw new PaymentException("invalid_date_range", "from must be earlier than to.", 400);
        return range;
    }

    private static DateTime? ToUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Unspecified } text => DateTime.SpecifyKind(text, DateTimeKind.Utc),
        { } instant => instant.ToUniversalTime()
    };
}
