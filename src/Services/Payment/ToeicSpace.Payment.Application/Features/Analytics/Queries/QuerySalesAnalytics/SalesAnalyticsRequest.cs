using System.Globalization;
using ToeicSpace.Payment.Application.Features.Analytics.Common;
using ToeicSpace.Payment.Domain.Exceptions;
using Catalog = ToeicSpace.Payment.Application.Features.Analytics.Common.SalesAnalyticsCatalog;

namespace ToeicSpace.Payment.Application.Features.Analytics.Queries.QuerySalesAnalytics;

/// <summary>A validated sales query. Every refusal names the allowed values so the caller can correct itself.</summary>
public sealed record SalesAnalyticsRequest(
    SalesMetric Metric,
    IReadOnlyList<string> Dimensions,
    DateOnly From,
    DateOnly To,
    Guid? CourseId,
    int Limit)
{
    public static SalesAnalyticsRequest Parse(QuerySalesAnalyticsQuery query, DateOnly today)
    {
        var name = Clean(query.Metric)?.ToLowerInvariant();
        var metric = name is null ? null : Catalog.Find(name);
        if (metric is null)
            throw Invalid($"Unknown metric. Allowed: {string.Join(", ", Catalog.Metrics.Select(item => item.Name))}.");

        var dimensions = (Clean(query.By) ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(dimension => dimension.ToLowerInvariant())
            .Distinct()
            .ToList();
        if (dimensions.Any(dimension => !metric.Dimensions.Contains(dimension)))
            throw Invalid($"'by' of metric '{metric.Name}' allows: {string.Join(", ", metric.Dimensions)}.");
        if (dimensions.Count > Catalog.MaxDimensions)
            throw Invalid($"At most {Catalog.MaxDimensions} dimensions are allowed.");

        var to = Date(Catalog.To, query.To) ?? today;
        var from = Date(Catalog.From, query.From) ?? to.AddDays(-(Catalog.DefaultRangeDays - 1));
        if (from > to)
            throw Invalid("'from' must be on or before 'to'.");
        if (to.DayNumber - from.DayNumber + 1 > Catalog.MaxRangeDays)
            throw Invalid($"The range is longer than {Catalog.MaxRangeDays} days.");

        Guid? courseId = null;
        if (Clean(query.CourseId) is { } course)
            courseId = Guid.TryParse(course, out var id) ? id : throw Invalid("'course_id' is not a valid GUID.");

        var limit = query.Limit ?? Catalog.DefaultRowLimit;
        if (limit is < 1 or > Catalog.MaxRowLimit)
            throw Invalid($"'limit' must be between 1 and {Catalog.MaxRowLimit}.");

        return new SalesAnalyticsRequest(metric, dimensions, from, to, courseId, limit);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateOnly? Date(string name, string? raw)
    {
        if (Clean(raw) is not { } text) return null;
        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw Invalid($"'{name}' is not an ISO date (yyyy-MM-dd).");
    }

    private static PaymentException Invalid(string message) => new("invalid_analytics_query", message, 400);
}
