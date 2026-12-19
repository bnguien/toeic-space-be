using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.NotificationOutbox;
using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Infrastructure.Persistence.Interceptors;

public sealed class PaymentAuditProfile : AdminAuditProfile
{
    public PaymentAuditProfile()
    {
        Track<Coupon>([nameof(Coupon.ApplicableCourseIds), nameof(Coupon.Code), nameof(Coupon.DiscountType),
            nameof(Coupon.DiscountValue), nameof(Coupon.ExpiresAt), nameof(Coupon.IsActive),
            nameof(Coupon.MaximumDiscountAmount), nameof(Coupon.MinimumOrderAmount), nameof(Coupon.PerUserLimit),
            nameof(Coupon.StartAt), nameof(Coupon.UsageLimit)]);

        Exclude<PendingNotification>();
        Exclude<CouponReservation>();
        Exclude<PaymentTransaction>();
        Exclude<PurchaseOrder>();
    }
}
