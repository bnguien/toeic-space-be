using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.Payment.Application.DTOs.Analytics;
using ToeicSpace.Payment.Application.Features.Analytics.Queries.GetSalesAnalyticsCatalog;
using ToeicSpace.Payment.Application.Features.Analytics.Queries.QuerySalesAnalytics;

namespace ToeicSpace.Payment.API.Controllers;

/// <summary>
/// Read-only sales figures for admins and the AI data analyst. Metrics come from a fixed catalogue; answers never say
/// who bought.
/// </summary>
[ApiController]
[Route("api/v1/analytics")]
[Produces("application/json")]
[Authorize(Roles = "Admin")]
public sealed class AnalyticsController(ISender sender) : ControllerBase
{
    /// <summary>Every metric with its unit, dimensions and filters.</summary>
    [HttpGet("catalog")]
    [ProducesResponseType(typeof(SalesAnalyticsCatalogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Catalog(CancellationToken ct)
        => Ok(await sender.Send(new GetSalesAnalyticsCatalogQuery(), ct));

    /// <summary>Computes one metric grouped by up to two dimensions.</summary>
    /// <param name="metric">Metric name from the catalogue, e.g. revenue, paid_orders, payment_rate.</param>
    /// <param name="by">Comma-separated dimensions (max 2) allowed for the metric, e.g. month or month,course.</param>
    /// <param name="from">Start date yyyy-MM-dd (UTC, inclusive). Default: to minus 89 days.</param>
    /// <param name="to">End date yyyy-MM-dd (UTC, inclusive). Default: today. Range at most 366 days.</param>
    /// <param name="courseId">Only this course (GUID).</param>
    /// <param name="limit">Maximum rows, 1-500. Default 100.</param>
    /// <param name="ct">Request cancellation.</param>
    [HttpGet("query")]
    [ProducesResponseType(typeof(SalesAnalyticsResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Query(
        [FromQuery] string? metric,
        [FromQuery] string? by,
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery(Name = "course_id")] string? courseId,
        [FromQuery] int? limit,
        CancellationToken ct)
        => Ok(await sender.Send(new QuerySalesAnalyticsQuery(metric, by, from, to, courseId, limit), ct));
}
