using Microsoft.EntityFrameworkCore;
using ToeicSpace.Payment.Application.DTOs.Transactions;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Entities;
using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Infrastructure.Persistence.Repositories;

public sealed class AdminTransactionReadRepository(PaymentDbContext db) : IAdminTransactionReadRepository
{
    public async Task<AdminTransactionSearchResult> SearchAsync(AdminTransactionFilter filter, int page, int pageSize, CancellationToken ct)
    {
        var scope = Scope(filter);
        // One grouped query answers both the summary and the total of the filtered list.
        var groups = await scope.GroupBy(transaction => transaction.Status)
            .Select(group => new { Status = group.Key, Count = group.Count(), Amount = group.Sum(transaction => transaction.Amount) })
            .ToListAsync(ct);
        var all = groups.Sum(group => group.Count);
        var matched = groups.Where(group => group.Status == TransactionStatus.Matched).ToList();
        var matchedCount = matched.Sum(group => group.Count);
        var summary = new AdminTransactionSummaryDto(all, matchedCount, all - matchedCount, matched.Sum(group => group.Amount));
        var total = groups.Where(group => (filter.Status is null || group.Status == filter.Status) &&
            (filter.NeedsReview is null || group.Status != TransactionStatus.Matched == filter.NeedsReview)).Sum(group => group.Count);

        var list = scope;
        if (filter.Status is { } status) list = list.Where(transaction => transaction.Status == status);
        if (filter.NeedsReview is { } needsReview)
            list = needsReview
                ? list.Where(transaction => transaction.Status != TransactionStatus.Matched)
                : list.Where(transaction => transaction.Status == TransactionStatus.Matched);
        var items = await list.OrderByDescending(transaction => transaction.TransactionAt)
            .ThenByDescending(transaction => transaction.SePayId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(transaction => new AdminTransactionRow(transaction, db.Orders
                .Where(order => order.Id == transaction.OrderId).Select(order => order.OrderCode).FirstOrDefault()))
            .ToListAsync(ct);
        return new AdminTransactionSearchResult(total, items, summary);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> ListByOrderAsync(Guid orderId, CancellationToken ct)
        => await db.Transactions.AsNoTracking().Where(transaction => transaction.OrderId == orderId)
            .OrderByDescending(transaction => transaction.TransactionAt).ThenByDescending(transaction => transaction.SePayId)
            .ToListAsync(ct);

    /// <summary>Every filter except status and needsReview. The webhook stores TransactionAt in UTC, so instants compare directly.</summary>
    private IQueryable<PaymentTransaction> Scope(AdminTransactionFilter filter)
    {
        var query = db.Transactions.AsNoTracking();
        if (filter.From is { } from) query = query.Where(transaction => transaction.TransactionAt >= from);
        if (filter.To is { } to) query = query.Where(transaction => transaction.TransactionAt < to);
        if (filter.Search is { } term)
            query = query.Where(transaction =>
                transaction.PaymentReference != null && transaction.PaymentReference.Contains(term) ||
                transaction.BankReferenceCode != null && transaction.BankReferenceCode.Contains(term) ||
                transaction.TransferMemo != null && transaction.TransferMemo.Contains(term) ||
                db.Orders.Any(order => order.Id == transaction.OrderId && order.OrderCode.Contains(term)));
        return query;
    }
}
