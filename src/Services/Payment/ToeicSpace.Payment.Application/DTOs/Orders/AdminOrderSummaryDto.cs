namespace ToeicSpace.Payment.Application.DTOs.Orders;

/// <summary>Counts over every filter except status and fulfillment, so they can label status tabs.</summary>
public sealed record AdminOrderSummaryDto(int Total, int Pending, int Paid, int Expired, int Cancelled,
    int NeedsReview, decimal Revenue);
