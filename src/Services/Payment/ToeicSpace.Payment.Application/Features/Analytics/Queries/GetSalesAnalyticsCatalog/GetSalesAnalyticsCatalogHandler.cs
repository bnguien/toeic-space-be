using MediatR;
using ToeicSpace.Payment.Application.DTOs.Analytics;
using ToeicSpace.Payment.Application.Features.Analytics.Common;

namespace ToeicSpace.Payment.Application.Features.Analytics.Queries.GetSalesAnalyticsCatalog;

public sealed class GetSalesAnalyticsCatalogHandler : IRequestHandler<GetSalesAnalyticsCatalogQuery, SalesAnalyticsCatalogDto>
{
    private static readonly SalesAnalyticsCatalogDto Catalog = new(
        SalesAnalyticsCatalog.Metrics
            .Select(metric => new SalesMetricDto(metric.Name, metric.Description, metric.Unit, metric.CountUnit,
                metric.Dimensions, metric.Filters, "admin"))
            .ToList(),
        SalesAnalyticsCatalog.Dimensions.Select(item => new SalesNameDto(item.Key, item.Value)).ToList(),
        SalesAnalyticsCatalog.FilterDescriptions.Select(item => new SalesNameDto(item.Key, item.Value)).ToList(),
        new SalesAnalyticsLimitsDto(SalesAnalyticsCatalog.MaxDimensions, SalesAnalyticsCatalog.DefaultRowLimit,
            SalesAnalyticsCatalog.MaxRowLimit, SalesAnalyticsCatalog.DefaultRangeDays, SalesAnalyticsCatalog.MaxRangeDays));

    public Task<SalesAnalyticsCatalogDto> Handle(GetSalesAnalyticsCatalogQuery request, CancellationToken ct)
        => Task.FromResult(Catalog);
}
