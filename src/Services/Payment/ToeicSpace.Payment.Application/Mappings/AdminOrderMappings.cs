using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Application.Mappings;

public static class AdminOrderMappings
{
    public static AdminOrderDto ToAdminDto(this PurchaseOrder order, IReadOnlyDictionary<Guid, string> courseTitles)
        => new(order.Id, order.OrderCode, order.PaymentReference, order.UserId, order.CourseId,
            courseTitles.GetValueOrDefault(order.CourseId), order.OriginalAmount, order.DiscountAmount,
            order.FinalAmount, order.Currency, order.CouponCode, order.DiscountSource.ToString(), order.PromotionName,
            order.Status.ToString(), order.Fulfillment.ToString(), order.CreatedAt.AsUtc(), order.ExpiresAt.AsUtc(),
            order.PaidAt?.AsUtc());
}
