using MediatR;
using ToeicSpace.Payment.Application.DTOs.Orders;

namespace ToeicSpace.Payment.Application.Features.Orders.Queries.GetAdminOrder;

public sealed record GetAdminOrderQuery(Guid Id) : IRequest<AdminOrderDetailDto>;
