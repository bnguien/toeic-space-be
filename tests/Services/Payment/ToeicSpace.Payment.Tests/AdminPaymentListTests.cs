using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ToeicSpace.Payment.API.Controllers;
using ToeicSpace.Payment.Application;
using ToeicSpace.Payment.Application.DTOs.Orders;
using ToeicSpace.Payment.Application.DTOs.Transactions;
using ToeicSpace.Payment.Application.Features.Orders.Queries.GetAdminOrder;
using ToeicSpace.Payment.Application.Features.Orders.Queries.ListAdminOrders;
using ToeicSpace.Payment.Application.Features.Transactions.Queries.ListAdminTransactions;
using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Application.Interfaces.Services;
using ToeicSpace.Payment.Application.Models;
using ToeicSpace.Payment.Domain.Entities;
using ToeicSpace.Payment.Domain.Enums;
using ToeicSpace.Payment.Domain.Exceptions;
using Xunit;

namespace ToeicSpace.Payment.Tests;

public sealed class AdminPaymentListTests
{
    private static readonly DateTime Stored = new(2026, 12, 1, 3, 0, 0, DateTimeKind.Unspecified);
    private readonly FakePayments _payments = new();
    private readonly FakeTitles _titles = new();

    public static TheoryData<IBaseRequest, string> InvalidQueries => new()
    {
        { new ListAdminOrdersQuery(Page: 0), "invalid_pagination" },
        { new ListAdminOrdersQuery(PageSize: 0), "invalid_pagination" },
        { new ListAdminOrdersQuery(PageSize: 101), "invalid_pagination" },
        { new ListAdminOrdersQuery(Page: int.MaxValue), "invalid_pagination" },
        { new ListAdminOrdersQuery(Search: new string('a', 101)), "invalid_search" },
        { new ListAdminOrdersQuery(Status: "Refunded"), "invalid_status" },
        { new ListAdminOrdersQuery(Status: "2"), "invalid_status" },
        { new ListAdminOrdersQuery(Status: "Paid,Expired"), "invalid_status" },
        { new ListAdminOrdersQuery(Fulfillment: "Lost"), "invalid_fulfillment" },
        { new ListAdminOrdersQuery(From: Stored, To: Stored), "invalid_date_range" },
        { new ListAdminTransactionsQuery(Page: 0), "invalid_pagination" },
        { new ListAdminTransactionsQuery(PageSize: 101), "invalid_pagination" },
        { new ListAdminTransactionsQuery(Search: new string('a', 101)), "invalid_search" },
        { new ListAdminTransactionsQuery(Status: "Paid"), "invalid_status" },
        { new ListAdminTransactionsQuery(From: Stored.AddDays(1), To: Stored), "invalid_date_range" }
    };

    [Theory]
    [MemberData(nameof(InvalidQueries), DisableDiscoveryEnumeration = true)]
    public async Task Invalid_queries_are_refused(IBaseRequest query, string code)
    {
        var error = await Assert.ThrowsAsync<PaymentException>(() => SendAsync(query));
        Assert.Equal((400, code), (error.Status, error.Code));
    }

    [Fact]
    public async Task Filters_are_normalised_before_they_reach_the_database()
    {
        await SendAsync(new ListAdminOrdersQuery(Search: "  ORD1 ", Status: "paid", Fulfillment: "NeedsReview",
            From: Stored, To: new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc)));

        var filter = _payments.OrderFilter!;
        Assert.Equal(("ORD1", OrderStatus.Paid, FulfillmentStatus.NeedsReview), (filter.Search, filter.Status, filter.Fulfillment));
        Assert.Equal((Stored, DateTimeKind.Utc), (filter.From!.Value, filter.From.Value.Kind));
        Assert.Equal(DateTimeKind.Utc, filter.To!.Value.Kind);

        await SendAsync(new ListAdminTransactionsQuery(Search: " ", Status: "", NeedsReview: true));
        Assert.Equal(new AdminTransactionFilter(NeedsReview: true), _payments.TransactionFilter);
    }

    [Fact]
    public async Task Orders_carry_names_utc_dates_and_the_course_title()
    {
        var order = _payments.Add(new PurchaseOrder
        {
            OrderCode = "ORD1", CourseId = Guid.NewGuid(), Status = OrderStatus.Paid, Fulfillment = FulfillmentStatus.Completed,
            DiscountSource = OrderDiscountSource.Coupon, CouponCode = "SALE", CreatedAt = Stored, ExpiresAt = Stored, PaidAt = Stored
        });
        _titles.Values[order.CourseId] = "TOEIC 650";

        var item = Assert.Single(((AdminOrderPageDto)(await SendAsync(new ListAdminOrdersQuery()))!).Items);

        Assert.Equal(("TOEIC 650", "Paid", "Completed", "Coupon"), (item.CourseTitle, item.Status, item.Fulfillment, item.DiscountSource));
        Assert.All([item.CreatedAt, item.ExpiresAt, item.PaidAt!.Value], date => Assert.Equal((Stored, DateTimeKind.Utc), (date, date.Kind)));
    }

    [Fact]
    public async Task A_course_without_a_title_is_still_listed()
    {
        _payments.Add(new PurchaseOrder { OrderCode = "ORD1", CourseId = Guid.NewGuid() });

        Assert.Null(Assert.Single(((AdminOrderPageDto)(await SendAsync(new ListAdminOrdersQuery()))!).Items).CourseTitle);
    }

    [Theory]
    [InlineData("0123456789", "••••6789")]
    [InlineData("12345", "••••2345")]
    [InlineData("1234", "••••")]
    [InlineData("", "")]
    public async Task Account_numbers_are_masked(string account, string expected)
    {
        _payments.Add(new PaymentTransaction { AccountNumber = account, TransactionAt = Stored, ReceivedAt = Stored, Status = TransactionStatus.Late });

        var item = Assert.Single(((AdminTransactionPageDto)(await SendAsync(new ListAdminTransactionsQuery()))!).Items);

        Assert.Equal((expected, "Late"), (item.AccountNumber, item.Status));
        Assert.Equal((DateTimeKind.Utc, DateTimeKind.Utc), (item.TransactionAt.Kind, item.ReceivedAt.Kind));
    }

    [Fact]
    public async Task An_order_comes_with_its_transactions_and_an_unknown_one_is_not_found()
    {
        var order = _payments.Add(new PurchaseOrder { OrderCode = "ORD1" });
        _payments.Add(new PaymentTransaction { OrderId = order.Id, AccountNumber = "0123456789" });
        _payments.Add(new PaymentTransaction { AccountNumber = "0123456789" });

        var detail = (AdminOrderDetailDto)(await SendAsync(new GetAdminOrderQuery(order.Id)))!;
        Assert.Equal(order.Id, detail.Order.Id);
        Assert.Equal(("ORD1", "••••6789"), (Assert.Single(detail.Transactions).OrderCode, detail.Transactions[0].AccountNumber));

        var error = await Assert.ThrowsAsync<PaymentException>(() => SendAsync(new GetAdminOrderQuery(Guid.NewGuid())));
        Assert.Equal((404, "order_not_found"), (error.Status, error.Code));
    }

    [Fact]
    public async Task Http_binds_the_query_string_serialises_utc_and_admits_only_admins()
    {
        _payments.Add(new PurchaseOrder { OrderCode = "ORD1", Status = OrderStatus.Paid, CreatedAt = Stored, ExpiresAt = Stored });
        await using var app = await StartApiAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("api/v1/admin/orders")).StatusCode);
        http.DefaultRequestHeaders.Add(RoleHeader.Scheme, "User");
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("api/v1/admin/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("api/v1/admin/transactions")).StatusCode);
        http.DefaultRequestHeaders.Remove(RoleHeader.Scheme);
        http.DefaultRequestHeaders.Add(RoleHeader.Scheme, "Admin");

        using var page = JsonDocument.Parse(await http.GetStringAsync("api/v1/admin/orders?page=2&pageSize=5&search=&status=Paid" +
            "&fulfillment=&courseId=&userId=&from=2026-12-01T00:00:00%2B07:00&to=2026-12-02T00:00:00.000Z"));
        var item = page.RootElement.GetProperty("items")[0];
        Assert.Equal((2, 5), (page.RootElement.GetProperty("page").GetInt32(), page.RootElement.GetProperty("pageSize").GetInt32()));
        Assert.Equal("Paid", item.GetProperty("status").GetString());
        Assert.Equal("2026-12-01T03:00:00Z", item.GetProperty("createdAt").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("courseTitle").ValueKind);
        Assert.Equal(new AdminOrderFilter(Status: OrderStatus.Paid, From: new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc),
            To: new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc)), _payments.OrderFilter);

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("api/v1/admin/transactions?needsReview=true&status=&from=&to=")).StatusCode);
        Assert.Equal(new AdminTransactionFilter(NeedsReview: true), _payments.TransactionFilter);
    }

    private async Task<object?> SendAsync(IBaseRequest query)
    {
        using var provider = Register(new ServiceCollection().AddLogging()).BuildServiceProvider();
        return await provider.GetRequiredService<ISender>().Send(query);
    }

    private IServiceCollection Register(IServiceCollection services)
        => services
            .AddApplicationServices()
            .AddSingleton<IAdminOrderReadRepository>(_payments)
            .AddSingleton<IAdminTransactionReadRepository>(_payments)
            .AddSingleton<ICourseTitleReader>(_titles);

    private async Task<WebApplication> StartApiAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        Register(builder.Services);
        builder.Services.AddControllers().AddApplicationPart(typeof(AdminOrdersController).Assembly)
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddAuthentication(RoleHeader.Scheme).AddScheme<AuthenticationSchemeOptions, RoleHeader>(RoleHeader.Scheme, null);
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private sealed class RoleHeader(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public new const string Scheme = "Test-Role";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            => Task.FromResult(Request.Headers[Scheme].ToString() is { Length: > 0 } role
                ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(
                    new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], Scheme)), Scheme))
                : AuthenticateResult.NoResult());
    }

    private sealed class FakePayments : IAdminOrderReadRepository, IAdminTransactionReadRepository
    {
        private readonly List<PurchaseOrder> _orders = [];
        private readonly List<PaymentTransaction> _transactions = [];
        public AdminOrderFilter? OrderFilter { get; private set; }
        public AdminTransactionFilter? TransactionFilter { get; private set; }

        public PurchaseOrder Add(PurchaseOrder order) { _orders.Add(order); return order; }
        public void Add(PaymentTransaction transaction) => _transactions.Add(transaction);

        public Task<AdminOrderSearchResult> SearchAsync(AdminOrderFilter filter, int page, int pageSize, CancellationToken ct)
        {
            OrderFilter = filter;
            return Task.FromResult(new AdminOrderSearchResult(_orders.Count, _orders, new AdminOrderSummaryDto(0, 0, 0, 0, 0, 0, 0)));
        }

        public Task<PurchaseOrder?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult(_orders.SingleOrDefault(order => order.Id == id));

        public Task<AdminTransactionSearchResult> SearchAsync(AdminTransactionFilter filter, int page, int pageSize, CancellationToken ct)
        {
            TransactionFilter = filter;
            return Task.FromResult(new AdminTransactionSearchResult(_transactions.Count,
                [.. _transactions.Select(transaction => new AdminTransactionRow(transaction, null))], new AdminTransactionSummaryDto(0, 0, 0, 0)));
        }

        public Task<IReadOnlyList<PaymentTransaction>> ListByOrderAsync(Guid orderId, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<PaymentTransaction>>([.. _transactions.Where(transaction => transaction.OrderId == orderId)]);
    }

    private sealed class FakeTitles : ICourseTitleReader
    {
        public Dictionary<Guid, string> Values { get; } = [];
        public Task<IReadOnlyDictionary<Guid, string>> GetTitlesAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct)
            => Task.FromResult<IReadOnlyDictionary<Guid, string>>(Values);
    }
}
