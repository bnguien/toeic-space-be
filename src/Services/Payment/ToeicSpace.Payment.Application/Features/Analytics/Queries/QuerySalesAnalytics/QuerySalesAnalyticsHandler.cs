using System.Globalization;
using MediatR;
using ToeicSpace.Payment.Application.DTOs.Analytics;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Interfaces.Services;
using ToeicSpace.Payment.Domain.Enums;
using Catalog = ToeicSpace.Payment.Application.Features.Analytics.Common.SalesAnalyticsCatalog;

namespace ToeicSpace.Payment.Application.Features.Analytics.Queries.QuerySalesAnalytics;

public sealed class QuerySalesAnalyticsHandler(
    ISalesAnalyticsRepository sales,
    ICourseTitleReader courses,
    TimeProvider clock) : IRequestHandler<QuerySalesAnalyticsQuery, SalesAnalyticsResultDto>
{
    public async Task<SalesAnalyticsResultDto> Handle(QuerySalesAnalyticsQuery query, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var request = SalesAnalyticsRequest.Parse(query, DateOnly.FromDateTime(now));
        var from = request.From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var to = request.To.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var facts = request.Metric.ByPaidDate
            ? await sales.GetPaidAsync(from, to, request.CourseId, ct)
            : await sales.GetPlacedAsync(from, to, request.CourseId, ct);

        var groups = Group(request, facts);
        var shown = groups.Take(request.Limit).ToList();

        return new SalesAnalyticsResultDto(
            request.Metric.Name,
            request.Dimensions,
            request.Metric.Unit,
            request.Metric.CountUnit,
            request.From,
            request.To,
            shown.Select(group => Row(request, group)).ToList(),
            groups.Count > shown.Count,
            now,
            await LabelsAsync(request, shown, ct));
    }

    /// <summary>Time runs forward; other groupings put the largest value first. Without a grouping there is always one row.</summary>
    private static List<SalesGroup> Group(SalesAnalyticsRequest request, IReadOnlyList<SalesFact> facts)
    {
        if (request.Dimensions.Count == 0)
        {
            return [Measure(request, [], facts)];
        }

        var groups = facts
            .GroupBy(fact => string.Join('\u001f', request.Dimensions.Select(dimension => ValueOf(dimension, fact) ?? "\u0000")))
            .Select(group => Measure(request, request.Dimensions.Select(dimension => ValueOf(dimension, group.First())).ToList(), [.. group]));

        var time = request.Dimensions.ToList().FindIndex(dimension => dimension is Catalog.Day or Catalog.Week or Catalog.Month);
        return time < 0
            ? [.. groups.OrderByDescending(group => group.Value)]
            : [.. groups.OrderBy(group => group.Keys[time], StringComparer.Ordinal).ThenByDescending(group => group.Value)];
    }

    private static SalesGroup Measure(SalesAnalyticsRequest request, IReadOnlyList<string?> keys, IReadOnlyCollection<SalesFact> facts)
    {
        var (value, count) = request.Metric.Measure(facts);
        return new SalesGroup(keys, value, count);
    }

    private static string? ValueOf(string dimension, SalesFact fact)
    {
        var day = DateOnly.FromDateTime(fact.Day);
        return dimension switch
        {
            Catalog.Day => Iso(day),
            Catalog.Week => Iso(day.AddDays(-(((int)day.DayOfWeek + 6) % 7))),
            Catalog.Month => day.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            Catalog.Course => fact.CourseId.ToString("D"),
            Catalog.Status => fact.Status.ToString(),
            Catalog.DiscountSource => fact.DiscountSource.ToString(),
            Catalog.Coupon => fact.CouponCode,
            _ => null
        };
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Dictionary<string, object?> Row(SalesAnalyticsRequest request, SalesGroup group)
    {
        var row = new Dictionary<string, object?>();
        for (var index = 0; index < request.Dimensions.Count; index++)
        {
            row[request.Dimensions[index]] = group.Keys[index];
        }

        row["value"] = group.Value;
        row["n"] = group.Count;
        return row;
    }

    private static readonly Dictionary<string, string> StatusLabels = new()
    {
        [nameof(OrderStatus.Pending)] = "chờ thanh toán",
        [nameof(OrderStatus.Paid)] = "đã thanh toán",
        [nameof(OrderStatus.Expired)] = "quá hạn",
        [nameof(OrderStatus.Cancelled)] = "đã huỷ"
    };

    private async Task<IReadOnlyDictionary<string, string>?> LabelsAsync(
        SalesAnalyticsRequest request, IReadOnlyList<SalesGroup> groups, CancellationToken ct)
    {
        if (groups.Count == 0) return null;

        var labels = request.Dimensions.Contains(Catalog.Status) ? new Dictionary<string, string>(StatusLabels) : [];
        var index = request.Dimensions.ToList().IndexOf(Catalog.Course);
        if (index >= 0)
        {
            var ids = groups.Select(group => Guid.Parse(group.Keys[index]!)).Distinct().ToList();
            foreach (var (id, title) in await courses.GetTitlesAsync(ids, ct)) labels[id.ToString("D")] = title;
        }

        return labels.Count > 0 ? labels : null;
    }

    private sealed record SalesGroup(IReadOnlyList<string?> Keys, double? Value, int Count);
}
