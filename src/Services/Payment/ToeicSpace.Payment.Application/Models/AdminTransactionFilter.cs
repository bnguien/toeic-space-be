using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Application.Models;

/// <summary>From is inclusive and To exclusive; both are UTC and apply to the bank transaction time.</summary>
public sealed record AdminTransactionFilter(string? Search = null, TransactionStatus? Status = null,
    bool? NeedsReview = null, DateTime? From = null, DateTime? To = null);
