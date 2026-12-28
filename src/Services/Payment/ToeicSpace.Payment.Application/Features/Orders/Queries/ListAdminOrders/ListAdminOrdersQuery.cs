using MediatR;
using ToeicSpace.Payment.Application.DTOs.Orders;

namespace ToeicSpace.Payment.Application.Features.Orders.Queries.ListAdminOrders;

public sealed record ListAdminOrdersQuery(int Page = 1, int PageSize = 20, string? Search = null, string? Status = null,
    string? Fulfillment = null, Guid? CourseId = null, Guid? UserId = null, DateTime? From = null, DateTime? To = null)
    : IRequest<AdminOrderPageDto>;
