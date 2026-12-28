using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.Payment.Application.DTOs.Transactions;
using ToeicSpace.Payment.Application.Features.Transactions.Queries.ListAdminTransactions;

namespace ToeicSpace.Payment.API.Controllers;

/// <summary>Read-only view of every bank transaction for admins.</summary>
[ApiController]
[Route("api/v1/admin/transactions")]
[Authorize(Roles = "Admin")]
public sealed class AdminTransactionsController(ISender sender) : ControllerBase
{
    /// <summary>Transactions newest first. from (inclusive) and to (exclusive) are UTC instants on the bank time.</summary>
    [HttpGet]
    public Task<AdminTransactionPageDto> List([FromQuery] ListAdminTransactionsQuery query, CancellationToken ct) =>
        sender.Send(query, ct);
}
