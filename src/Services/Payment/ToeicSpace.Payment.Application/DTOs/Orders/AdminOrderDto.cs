namespace ToeicSpace.Payment.Application.DTOs.Orders;

public sealed record AdminOrderDto(Guid Id, string OrderCode, string PaymentReference, Guid UserId, Guid CourseId,
    string? CourseTitle, decimal OriginalAmount, decimal DiscountAmount, decimal FinalAmount, string Currency,
    string? CouponCode, string DiscountSource, string? PromotionName, string Status, string Fulfillment,
    DateTime CreatedAt, DateTime ExpiresAt, DateTime? PaidAt);
