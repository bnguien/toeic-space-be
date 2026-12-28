using Microsoft.EntityFrameworkCore;
using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Entities;
using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Infrastructure.Persistence.Repositories;

public sealed class AdminOrderReadRepository(PaymentDbContext db) : IAdminOrderReadRepository
{
    public async Task<AdminOrderSearchResult> SearchAsync(AdminOrderFilter filter, int page, int pageSize, CancellationToken ct)
    {
        var scope = Scope(filter);
        // One grouped query answers both the summary and the total of the filtered list.
        var groups = await scope.GroupBy(order => new { order.Status, order.Fulfillment })
            .Select(group => new { group.Key.Status, group.Key.Fulfillment, Count = group.Count(), Amount = group.Sum(order => order.FinalAmount) })
            .ToListAsync(ct);
        int CountOf(OrderStatus status) => groups.Where(group => group.Status == status).Sum(group => group.Count);
        var summary = new AdminOrderSummaryDto(groups.Sum(group => group.Count), CountOf(OrderStatus.Pending),
            CountOf(OrderStatus.Paid), CountOf(OrderStatus.Expired), CountOf(OrderStatus.Cancelled),
            groups.Where(group => group is { Status: OrderStatus.Paid, Fulfillment: FulfillmentStatus.NeedsReview }).Sum(group => group.Count),
            groups.Where(group => group.Status == OrderStatus.Paid).Sum(group => group.Amount));
        var total = groups.Where(group => (filter.Status is null || group.Status == filter.Status) &&
            (filter.Fulfillment is null || group.Fulfillment == filter.Fulfillment)).Sum(group => group.Count);

        var list = scope;
        if (filter.Status is { } status) list = list.Where(order => order.Status == status);
        if (filter.Fulfillment is { } fulfillment) list = list.Where(order => order.Fulfillment == fulfillment);
        var items = await list.OrderByDescending(order => order.CreatedAt).ThenBy(order => order.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new AdminOrderSearchResult(total, items, summary);
    }

    public Task<PurchaseOrder?> GetAsync(Guid id, CancellationToken ct)
        => db.Orders.AsNoTracking().SingleOrDefaultAsync(order => order.Id == id, ct);

    /// <summary>Every filter except status and fulfillment.</summary>
    private IQueryable<PurchaseOrder> Scope(AdminOrderFilter filter)
    {
        var query = db.Orders.AsNoTracking();
        if (filter.CourseId is { } courseId) query = query.Where(order => order.CourseId == courseId);
        if (filter.UserId is { } userId) query = query.Where(order => order.UserId == userId);
        if (filter.From is { } from) query = query.Where(order => order.CreatedAt >= from);
        if (filter.To is { } to) query = query.Where(order => order.CreatedAt < to);
        if (filter.Search is not { } term) return query;
        return Guid.TryParse(term, out var id)
            ? query.Where(order => order.Id == id || order.UserId == id || order.CourseId == id ||
                order.OrderCode.Contains(term) || order.PaymentReference.Contains(term) ||
                order.CouponCode != null && order.CouponCode.Contains(term))
            : query.Where(order => order.OrderCode.Contains(term) || order.PaymentReference.Contains(term) ||
                order.CouponCode != null && order.CouponCode.Contains(term));
    }
}
