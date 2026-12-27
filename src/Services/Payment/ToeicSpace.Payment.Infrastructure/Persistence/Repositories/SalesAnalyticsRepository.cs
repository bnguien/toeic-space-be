using Microsoft.EntityFrameworkCore;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Domain.Entities;
using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Infrastructure.Persistence.Repositories;

public sealed class SalesAnalyticsRepository(PaymentDbContext db) : ISalesAnalyticsRepository
{
    public async Task<IReadOnlyList<SalesFact>> GetPaidAsync(DateTime from, DateTime toExclusive, Guid? courseId, CancellationToken ct)
        => await Orders(courseId)
            .Where(order => order.Status == OrderStatus.Paid && order.PaidAt >= from && order.PaidAt < toExclusive)
            .GroupBy(order => new { order.PaidAt!.Value.Date, order.CourseId, order.Status, order.DiscountSource, order.CouponCode })
            .Select(group => new SalesFact(group.Key.Date, group.Key.CourseId, group.Key.Status, group.Key.DiscountSource,
                group.Key.CouponCode, group.Count(), group.Sum(order => order.FinalAmount), group.Sum(order => order.DiscountAmount)))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SalesFact>> GetPlacedAsync(DateTime from, DateTime toExclusive, Guid? courseId, CancellationToken ct)
        => await Orders(courseId)
            .Where(order => order.CreatedAt >= from && order.CreatedAt < toExclusive)
            .GroupBy(order => new { order.CreatedAt.Date, order.CourseId, order.Status, order.DiscountSource, order.CouponCode })
            .Select(group => new SalesFact(group.Key.Date, group.Key.CourseId, group.Key.Status, group.Key.DiscountSource,
                group.Key.CouponCode, group.Count(), group.Sum(order => order.FinalAmount), group.Sum(order => order.DiscountAmount)))
            .ToListAsync(ct);

    private IQueryable<PurchaseOrder> Orders(Guid? courseId)
        => courseId is { } id
            ? db.Orders.AsNoTracking().Where(order => order.CourseId == id)
            : db.Orders.AsNoTracking();
}
