using MediatR;
using ToeicSpace.Payment.Application.Common.Validation;
using ToeicSpace.Payment.Application.DTOs.Transactions;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Mappings;
using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Application.Features.Transactions.Queries.ListAdminTransactions;

public sealed class ListAdminTransactionsHandler(IAdminTransactionReadRepository transactions)
    : IRequestHandler<ListAdminTransactionsQuery, AdminTransactionPageDto>
{
    public async Task<AdminTransactionPageDto> Handle(ListAdminTransactionsQuery request, CancellationToken ct)
    {
        ListQueryRules.EnsurePagination(request.Page, request.PageSize);
        var (from, to) = ListQueryRules.UtcRange(request.From, request.To);
        var filter = new AdminTransactionFilter(
            ListQueryRules.NormalizeSearch(request.Search),
            ListQueryRules.ParseEnum<TransactionStatus>(request.Status, "status"),
            request.NeedsReview, from, to);

        var result = await transactions.SearchAsync(filter, request.Page, request.PageSize, ct);
        return new AdminTransactionPageDto(request.Page, request.PageSize, result.TotalCount,
            result.Items.Select(row => row.Transaction.ToAdminDto(row.OrderCode)).ToArray(), result.Summary);
    }
}
