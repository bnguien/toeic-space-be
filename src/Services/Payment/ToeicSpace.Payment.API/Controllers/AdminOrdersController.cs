using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Application.Features.Orders.Queries.GetAdminOrder;
using ToeicSpace.Payment.Application.Features.Orders.Queries.ListAdminOrders;

namespace ToeicSpace.Payment.API.Controllers;

/// <summary>Read-only view of every order for admins.</summary>
[ApiController]
[Route("api/v1/admin/orders")]
[Authorize(Roles = "Admin")]
public sealed class AdminOrdersController(ISender sender) : ControllerBase
{
    /// <summary>Orders newest first. from (inclusive) and to (exclusive) are UTC instants on the creation time.</summary>
    [HttpGet]
    public Task<AdminOrderPageDto> List([FromQuery] ListAdminOrdersQuery query, CancellationToken ct) =>
        sender.Send(query, ct);

    /// <summary>One order with its bank transactions, newest first.</summary>
    [HttpGet("{id:guid}")]
    public Task<AdminOrderDetailDto> Get(Guid id, CancellationToken ct) => sender.Send(new GetAdminOrderQuery(id), ct);
}
