namespace ToeicSpace.Payment.Application.DTOs.Analytics;

/// <summary>Same shape as the analytics catalogues of the other services, so one reader handles all of them.</summary>
public sealed record SalesAnalyticsCatalogDto(
    IReadOnlyList<SalesMetricDto> Metrics,
    IReadOnlyList<SalesNameDto> Dimensions,
    IReadOnlyList<SalesNameDto> Filters,
    SalesAnalyticsLimitsDto Limits);

/// <param name="CountUnit">What <c>n</c> counts in a result row.</param>
public sealed record SalesMetricDto(
    string Name,
    string Description,
    string Unit,
    string CountUnit,
    IReadOnlyList<string> Dimensions,
    IReadOnlyList<string> Filters,
    string Visibility);

public sealed record SalesNameDto(string Name, string Description);

public sealed record SalesAnalyticsLimitsDto(
    int MaxDimensions,
    int DefaultRowLimit,
    int MaxRowLimit,
    int DefaultRangeDays,
    int MaxRangeDays);

/// <param name="Rows">One object per group: each dimension of <c>by</c>, then <c>value</c> and <c>n</c>.</param>
/// <param name="Labels">Titles of the courses (keyed by ID) and Vietnamese names of the order statuses in the rows.</param>
public sealed record SalesAnalyticsResultDto(
    string Metric,
    IReadOnlyList<string> By,
    string Unit,
    string CountUnit,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    bool Truncated,
    DateTime GeneratedAt,
    IReadOnlyDictionary<string, string>? Labels);
