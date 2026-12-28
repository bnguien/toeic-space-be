using MediatR;
using ToeicSpace.Payment.Application.Common.Validation;
using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Interfaces.Services;
using ToeicSpace.Payment.Application.Mappings;
using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Application.Features.Orders.Queries.ListAdminOrders;

public sealed class ListAdminOrdersHandler(IAdminOrderReadRepository orders, ICourseTitleReader courses)
    : IRequestHandler<ListAdminOrdersQuery, AdminOrderPageDto>
{
    public async Task<AdminOrderPageDto> Handle(ListAdminOrdersQuery request, CancellationToken ct)
    {
        ListQueryRules.EnsurePagination(request.Page, request.PageSize);
        var (from, to) = ListQueryRules.UtcRange(request.From, request.To);
        var filter = new AdminOrderFilter(
            ListQueryRules.NormalizeSearch(request.Search),
            ListQueryRules.ParseEnum<OrderStatus>(request.Status, "status"),
            ListQueryRules.ParseEnum<FulfillmentStatus>(request.Fulfillment, "fulfillment"),
            request.CourseId, request.UserId, from, to);

        var result = await orders.SearchAsync(filter, request.Page, request.PageSize, ct);
        var titles = await courses.GetTitlesAsync(result.Items.Select(order => order.CourseId).Distinct().ToArray(), ct);
        return new AdminOrderPageDto(request.Page, request.PageSize, result.TotalCount,
            result.Items.Select(order => order.ToAdminDto(titles)).ToArray(), result.Summary);
    }
}
