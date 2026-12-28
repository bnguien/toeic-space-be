using MediatR;
using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Interfaces.Services;
using ToeicSpace.Payment.Application.Mappings;
using ToeicSpace.Payment.Domain.Exceptions;

namespace ToeicSpace.Payment.Application.Features.Orders.Queries.GetAdminOrder;

public sealed class GetAdminOrderHandler(IAdminOrderReadRepository orders, IAdminTransactionReadRepository transactions,
    ICourseTitleReader courses) : IRequestHandler<GetAdminOrderQuery, AdminOrderDetailDto>
{
    public async Task<AdminOrderDetailDto> Handle(GetAdminOrderQuery request, CancellationToken ct)
    {
        var order = await orders.GetAsync(request.Id, ct)
            ?? throw new PaymentException("order_not_found", "Order was not found.", 404);
        var transfers = await transactions.ListByOrderAsync(order.Id, ct);
        var titles = await courses.GetTitlesAsync([order.CourseId], ct);
        return new AdminOrderDetailDto(order.ToAdminDto(titles),
            transfers.Select(transfer => transfer.ToAdminDto(order.OrderCode)).ToArray());
    }
}
