using MediatR;
using ToeicSpace.Payment.Application.DTOs.Transactions;

namespace ToeicSpace.Payment.Application.Features.Transactions.Queries.ListAdminTransactions;

public sealed record ListAdminTransactionsQuery(int Page = 1, int PageSize = 20, string? Search = null,
    string? Status = null, bool? NeedsReview = null, DateTime? From = null, DateTime? To = null)
    : IRequest<AdminTransactionPageDto>;
