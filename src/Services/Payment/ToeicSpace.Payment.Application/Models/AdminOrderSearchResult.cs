using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Domain.Entities;

namespace ToeicSpace.Payment.Application.Models;

public sealed record AdminOrderSearchResult(int TotalCount, IReadOnlyList<PurchaseOrder> Items, AdminOrderSummaryDto Summary);
