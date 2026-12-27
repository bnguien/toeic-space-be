using MediatR;
using ToeicSpace.Payment.Application.DTOs.Analytics;

namespace ToeicSpace.Payment.Application.Features.Analytics.Queries.QuerySalesAnalytics;

public sealed record QuerySalesAnalyticsQuery(
    string? Metric,
    string? By = null,
    string? From = null,
    string? To = null,
    string? CourseId = null,
    int? Limit = null) : IRequest<SalesAnalyticsResultDto>;
