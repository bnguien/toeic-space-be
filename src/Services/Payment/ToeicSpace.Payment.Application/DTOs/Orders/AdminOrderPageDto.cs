namespace ToeicSpace.Payment.Application.DTOs.Orders;

public sealed record AdminOrderPageDto(int Page, int PageSize, int TotalCount, IReadOnlyList<AdminOrderDto> Items,
    AdminOrderSummaryDto Summary);
