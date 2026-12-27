using MediatR;
using ToeicSpace.Payment.Application.DTOs.Analytics;

namespace ToeicSpace.Payment.Application.Features.Analytics.Queries.GetSalesAnalyticsCatalog;

public sealed record GetSalesAnalyticsCatalogQuery : IRequest<SalesAnalyticsCatalogDto>;
