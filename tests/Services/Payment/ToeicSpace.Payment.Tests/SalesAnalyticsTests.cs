using MediatR;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.Payment.Application;
using ToeicSpace.Payment.Application.DTOs.Analytics;
using ToeicSpace.Payment.Application.Features.Analytics.Queries.GetSalesAnalyticsCatalog;
using ToeicSpace.Payment.Application.Features.Analytics.Queries.QuerySalesAnalytics;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Interfaces.Services;
using ToeicSpace.Payment.Domain.Enums;
using ToeicSpace.Payment.Domain.Exceptions;
using Xunit;

namespace ToeicSpace.Payment.Tests;

public sealed class SalesAnalyticsTests
{
    private static readonly Guid Course = Guid.NewGuid();
    private static readonly Guid OtherCourse = Guid.NewGuid();

    [Fact]
    public async Task Revenue_by_month_runs_forward_and_counts_orders()
    {
        var result = await AskAsync(new QuerySalesAnalyticsQuery("revenue", "month", "2026-01-01", "2026-12-31"),
            Paid("2026-11-20", Course, 2, 900_000), Paid("2026-10-03", Course, 1, 500_000), Paid("2026-11-02", OtherCourse, 1, 100_000));

        Assert.Equal(["2026-10", "2026-11"], result.Rows.Select(row => row["month"]));
        Assert.Equal([500_000d, 1_000_000d], result.Rows.Select(row => row["value"]));
        Assert.Equal([1, 3], result.Rows.Select(row => row["n"]));
        Assert.Null(result.Labels);
    }

    [Fact]
    public async Task Courses_are_ranked_by_value_and_named()
    {
        var result = await AskAsync(new QuerySalesAnalyticsQuery("revenue", "course", Limit: 1),
            Paid("2026-12-01", Course, 1, 100_000), Paid("2026-12-02", OtherCourse, 1, 700_000));

        Assert.Equal(OtherCourse.ToString("D"), Assert.Single(result.Rows)["course"]);
        Assert.True(result.Truncated);
        Assert.Equal("TOEIC 650", result.Labels![OtherCourse.ToString("D")]);
    }

    [Fact]
    public async Task No_orders_is_zero_revenue_but_no_average()
    {
        Assert.Equal(0d, Assert.Single((await AskAsync(new QuerySalesAnalyticsQuery("revenue"))).Rows)["value"]);
        Assert.Null(Assert.Single((await AskAsync(new QuerySalesAnalyticsQuery("average_order_value"))).Rows)["value"]);
    }

    [Fact]
    public async Task Order_statuses_carry_their_Vietnamese_names()
    {
        var result = await AskAsync(new QuerySalesAnalyticsQuery("orders", "status"), Paid("2026-12-01", Course, 1, 100_000));

        Assert.Equal("Paid", Assert.Single(result.Rows)["status"]);
        Assert.Equal("đã thanh toán", result.Labels!["Paid"]);
    }

    [Fact]
    public async Task Payment_rate_uses_every_order_placed()
    {
        var result = await AskAsync(new QuerySalesAnalyticsQuery("payment_rate"),
            Paid("2026-12-01", Course, 1, 100_000), Paid("2026-12-01", Course, 3, 0) with { Status = OrderStatus.Expired });

        var row = Assert.Single(result.Rows);
        Assert.Equal(0.25, row["value"]);
        Assert.Equal(4, row["n"]);
    }

    [Theory]
    [InlineData("profit", null, null, null)]
    [InlineData("revenue", "status", null, null)]
    [InlineData("revenue", "day,course,coupon", null, null)]
    [InlineData("revenue", null, "2026-02-01", "2026-01-01")]
    [InlineData("revenue", null, "2024-01-01", "2026-01-01")]
    [InlineData("revenue", null, "01/02/2026", null)]
    public async Task Invalid_queries_are_refused(string metric, string? by, string? from, string? to)
    {
        var error = await Assert.ThrowsAsync<PaymentException>(() => AskAsync(new QuerySalesAnalyticsQuery(metric, by, from, to)));
        Assert.Equal(400, error.Status);
    }

    [Fact]
    public async Task Every_metric_of_the_catalogue_answers_with_each_of_its_dimensions()
    {
        using var provider = Provider(Paid("2026-12-01", Course, 1, 100_000));
        var sender = provider.GetRequiredService<ISender>();
        var catalog = await sender.Send(new GetSalesAnalyticsCatalogQuery());

        foreach (var metric in catalog.Metrics)
        foreach (var dimension in metric.Dimensions)
        {
            var result = await sender.Send(new QuerySalesAnalyticsQuery(metric.Name, dimension));
            Assert.Contains(dimension, Assert.Single(result.Rows).Keys);
        }
    }

    private static SalesFact Paid(string day, Guid course, int orders, decimal amount)
        => new(DateTime.Parse(day), course, OrderStatus.Paid, OrderDiscountSource.None, null, orders, amount, 0);

    private static async Task<SalesAnalyticsResultDto> AskAsync(QuerySalesAnalyticsQuery query, params SalesFact[] facts)
    {
        using var provider = Provider(facts);
        return await provider.GetRequiredService<ISender>().Send(query);
    }

    private static ServiceProvider Provider(params SalesFact[] facts)
        => new ServiceCollection()
            .AddLogging()
            .AddApplicationServices()
            .AddSingleton<ISalesAnalyticsRepository>(new FakeSales(facts))
            .AddSingleton<ICourseTitleReader, FakeTitles>()
            .AddSingleton<TimeProvider>(new FixedClock())
            .BuildServiceProvider();

    private sealed class FakeSales(IReadOnlyList<SalesFact> facts) : ISalesAnalyticsRepository
    {
        public Task<IReadOnlyList<SalesFact>> GetPaidAsync(DateTime from, DateTime toExclusive, Guid? courseId, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<SalesFact>>([.. facts.Where(fact => fact.Status == OrderStatus.Paid)]);

        public Task<IReadOnlyList<SalesFact>> GetPlacedAsync(DateTime from, DateTime toExclusive, Guid? courseId, CancellationToken ct)
            => Task.FromResult(facts);
    }

    private sealed class FakeTitles : ICourseTitleReader
    {
        public Task<IReadOnlyDictionary<Guid, string>> GetTitlesAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct)
            => Task.FromResult<IReadOnlyDictionary<Guid, string>>(courseIds.ToDictionary(id => id, _ => "TOEIC 650"));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 27, 3, 0, 0, TimeSpan.Zero);
    }
}
