using Microsoft.EntityFrameworkCore;
using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Application.DTOs.Transactions;
using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Entities;
using ToeicSpace.Payment.Domain.Enums;
using ToeicSpace.Payment.Infrastructure.Persistence;
using ToeicSpace.Payment.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Payment.Tests;

public sealed class AdminPaymentListMySqlTests
{
    private static readonly DateTime Start = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
    private static string? Connection => Environment.GetEnvironmentVariable("PBL57_PAYMENT_TEST_DB");
    private static PaymentDbContext Db() => new(new DbContextOptionsBuilder<PaymentDbContext>()
        .UseMySql(Connection!, new MySqlServerVersion(new Version(8, 4, 0))).Options);
    private static string Token() => Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    private static long SePayId() => (long)Random.Shared.Next(1, int.MaxValue) * 10000 + Random.Shared.Next(10000);

    [Fact]
    public async Task Orders_are_filtered_paged_and_summarised()
    {
        if (Connection is null) return;
        await using var db = Db();
        var course = Guid.NewGuid();
        var pending = Order(course, 0, OrderStatus.Pending, 100_000);
        var paid = Order(course, 1, OrderStatus.Paid, 200_000, FulfillmentStatus.Completed, "SALE_" + Token());
        var review = Order(course, 2, OrderStatus.Paid, 300_000, FulfillmentStatus.NeedsReview);
        var expired = Order(course, 3, OrderStatus.Expired, 400_000);
        var cancelled = Order(course, 3, OrderStatus.Cancelled, 500_000);
        db.AddRange(pending, paid, review, expired, cancelled, Order(Guid.NewGuid(), 1, OrderStatus.Paid, 900_000));
        await db.SaveChangesAsync();
        var orders = new AdminOrderReadRepository(db);
        Task<AdminOrderSearchResult> Find(AdminOrderFilter filter, int page = 1, int pageSize = 20)
            => orders.SearchAsync(filter with { CourseId = course }, page, pageSize, default);
        async Task<Guid[]> Ids(AdminOrderFilter filter) => [.. (await Find(filter)).Items.Select(order => order.Id)];

        var everything = new AdminOrderSummaryDto(5, 1, 2, 1, 1, 1, 500_000);
        var all = await Find(new AdminOrderFilter());
        Assert.Equal((5, everything), (all.TotalCount, all.Summary));
        Assert.Equal([review.Id, paid.Id, pending.Id], all.Items.Skip(2).Select(order => order.Id));
        var second = await Find(new AdminOrderFilter(), page: 2, pageSize: 2);
        Assert.Equal((5, 2), (second.TotalCount, second.Items.Count));
        Assert.Equal(all.Items.Skip(2).Take(2).Select(order => order.Id), second.Items.Select(order => order.Id));

        var tab = await Find(new AdminOrderFilter(Status: OrderStatus.Paid, Fulfillment: FulfillmentStatus.NeedsReview));
        Assert.Equal((1, everything), (tab.TotalCount, tab.Summary));
        Assert.Equal(review.Id, Assert.Single(tab.Items).Id);

        var window = await Find(new AdminOrderFilter(From: Start.AddDays(1), To: Start.AddDays(2)));
        Assert.Equal(paid.Id, Assert.Single(window.Items).Id);
        Assert.Equal(new AdminOrderSummaryDto(1, 0, 1, 0, 0, 0, 200_000), window.Summary);

        Assert.Equal([paid.Id], await Ids(new AdminOrderFilter(Search: paid.OrderCode[2..])));
        Assert.Equal([paid.Id], await Ids(new AdminOrderFilter(Search: paid.PaymentReference)));
        Assert.Equal([paid.Id], await Ids(new AdminOrderFilter(Search: "SALE_")));
        Assert.Empty(await Ids(new AdminOrderFilter(Search: "SALE%")));
        Assert.Equal([paid.Id], await Ids(new AdminOrderFilter(Search: paid.Id.ToString())));
        Assert.Equal([paid.Id], await Ids(new AdminOrderFilter(Search: paid.UserId.ToString())));
        Assert.Equal(5, (await Ids(new AdminOrderFilter(Search: course.ToString()))).Length);
        Assert.Equal([paid.Id], await Ids(new AdminOrderFilter(UserId: paid.UserId)));
        Assert.Equal(new AdminOrderSummaryDto(0, 0, 0, 0, 0, 0, 0), (await Find(new AdminOrderFilter(Search: "none"))).Summary);
    }

    [Fact]
    public async Task Transactions_are_filtered_paged_and_summarised()
    {
        if (Connection is null) return;
        await using var db = Db();
        var memo = "memo " + Token();
        var order = Order(Guid.NewGuid(), 0, OrderStatus.Paid, 200_000);
        var matched = Transfer(memo, 0, TransactionStatus.Matched, 200_000, order);
        var late = Transfer(memo, 1, TransactionStatus.Late, 300_000, order);
        var unmatched = Transfer(memo, 2, TransactionStatus.Unmatched, 400_000);
        db.Add(order);
        db.AddRange(matched, late, unmatched, Transfer("other", 1, TransactionStatus.Matched, 900_000));
        await db.SaveChangesAsync();
        var transactions = new AdminTransactionReadRepository(db);
        Task<AdminTransactionSearchResult> Find(AdminTransactionFilter filter, int page = 1, int pageSize = 20)
            => transactions.SearchAsync(filter, page, pageSize, default);
        async Task<Guid[]> Ids(AdminTransactionFilter filter) => [.. (await Find(filter)).Items.Select(row => row.Transaction.Id)];

        var everything = new AdminTransactionSummaryDto(3, 1, 2, 200_000);
        var all = await Find(new AdminTransactionFilter(memo));
        Assert.Equal((3, everything), (all.TotalCount, all.Summary));
        Assert.Equal([(unmatched.Id, null), (late.Id, order.OrderCode), (matched.Id, (string?)order.OrderCode)],
            all.Items.Select(row => (row.Transaction.Id, row.OrderCode)));
        Assert.Equal(matched.Id, Assert.Single((await Find(new AdminTransactionFilter(memo), page: 2, pageSize: 2)).Items).Transaction.Id);

        var review = await Find(new AdminTransactionFilter(memo, NeedsReview: true));
        Assert.Equal((2, 2, everything), (review.TotalCount, review.Items.Count, review.Summary));
        Assert.Equal([matched.Id], await Ids(new AdminTransactionFilter(memo, NeedsReview: false)));
        Assert.Equal([late.Id], await Ids(new AdminTransactionFilter(memo, TransactionStatus.Late)));
        Assert.Equal([late.Id], await Ids(new AdminTransactionFilter(memo, From: Start.AddDays(1), To: Start.AddDays(2))));

        Assert.Equal([late.Id, matched.Id], await Ids(new AdminTransactionFilter(order.OrderCode)));
        Assert.Equal([unmatched.Id], await Ids(new AdminTransactionFilter(unmatched.BankReferenceCode)));
        Assert.Equal([unmatched.Id], await Ids(new AdminTransactionFilter(unmatched.PaymentReference)));
        Assert.Equal([late.Id, matched.Id], (await transactions.ListByOrderAsync(order.Id, default)).Select(transfer => transfer.Id));
    }

    private static PurchaseOrder Order(Guid course, int day, OrderStatus status, decimal amount,
        FulfillmentStatus fulfillment = FulfillmentStatus.NotStarted, string? coupon = null) => new()
    {
        OrderCode = "ORD" + Token(), PaymentReference = "TS" + Token(), CheckoutReference = Guid.NewGuid(),
        UserId = Guid.NewGuid(), CourseId = course, OriginalAmount = amount, FinalAmount = amount, CouponCode = coupon,
        Status = status, Fulfillment = fulfillment, CreatedAt = Start.AddDays(day),
        // Not due yet: the maintenance tests run in parallel and expire every overdue pending order.
        ExpiresAt = DateTime.UtcNow.AddDays(1)
    };

    private static PaymentTransaction Transfer(string memo, int day, TransactionStatus status, decimal amount, PurchaseOrder? order = null) => new()
    {
        SePayId = SePayId(), OrderId = order?.Id, PaymentReference = order?.PaymentReference ?? "TS" + Token(),
        BankReferenceCode = "FT" + Token(), TransferMemo = memo, AccountNumber = "0123456789", Amount = amount,
        TransactionAt = Start.AddDays(day), ReceivedAt = Start.AddDays(day), Status = status
    };
}
