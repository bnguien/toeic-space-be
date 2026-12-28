using ToeicSpace.Payment.Application.DTOs.Transactions;

namespace ToeicSpace.Payment.Application.Models;

public sealed record AdminTransactionSearchResult(int TotalCount, IReadOnlyList<AdminTransactionRow> Items,
    AdminTransactionSummaryDto Summary);
