namespace ToeicSpace.Payment.Application.DTOs.Transactions;

public sealed record AdminTransactionPageDto(int Page, int PageSize, int TotalCount,
    IReadOnlyList<AdminTransactionDto> Items, AdminTransactionSummaryDto Summary);
