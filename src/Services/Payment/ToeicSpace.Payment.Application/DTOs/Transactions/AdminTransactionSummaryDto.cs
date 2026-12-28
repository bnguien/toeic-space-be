namespace ToeicSpace.Payment.Application.DTOs.Transactions;

/// <summary>Counts over every filter except status and needsReview. Amount adds up matched transfers only.</summary>
public sealed record AdminTransactionSummaryDto(int Total, int Matched, int NeedsReview, decimal Amount);
