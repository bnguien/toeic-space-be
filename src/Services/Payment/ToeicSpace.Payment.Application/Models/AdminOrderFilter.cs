using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Application.Models;

/// <summary>From is inclusive and To exclusive; both are UTC and apply to the creation time.</summary>
public sealed record AdminOrderFilter(string? Search = null, OrderStatus? Status = null,
    FulfillmentStatus? Fulfillment = null, Guid? CourseId = null, Guid? UserId = null,
    DateTime? From = null, DateTime? To = null);
