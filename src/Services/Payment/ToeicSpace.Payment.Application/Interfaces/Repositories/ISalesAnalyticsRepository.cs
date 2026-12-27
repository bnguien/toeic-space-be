using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Application.Interfaces.Repositories;

/// <summary>Orders of one day that share a course, status and discount. Never says who bought.</summary>
public sealed record SalesFact(
    DateTime Day,
    Guid CourseId,
    OrderStatus Status,
    OrderDiscountSource DiscountSource,
    string? CouponCode,
    int Orders,
    decimal FinalAmount,
    decimal DiscountAmount);

public interface ISalesAnalyticsRepository
{
    /// <summary>Paid orders by the day they were paid.</summary>
    Task<IReadOnlyList<SalesFact>> GetPaidAsync(DateTime from, DateTime toExclusive, Guid? courseId, CancellationToken ct);

    /// <summary>All orders by the day they were placed.</summary>
    Task<IReadOnlyList<SalesFact>> GetPlacedAsync(DateTime from, DateTime toExclusive, Guid? courseId, CancellationToken ct);
}
