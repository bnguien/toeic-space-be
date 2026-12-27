using ToeicSpace.Payment.Application.Interfaces.Repositories;
using ToeicSpace.Payment.Domain.Enums;

namespace ToeicSpace.Payment.Application.Features.Analytics.Common;

/// <param name="ByPaidDate">True: paid orders by payment date. False: all orders by order date.</param>
public sealed record SalesMetric(
    string Name,
    string Description,
    string Unit,
    string CountUnit,
    bool ByPaidDate,
    IReadOnlyList<string> Dimensions,
    IReadOnlyList<string> Filters,
    Func<IReadOnlyCollection<SalesFact>, (double? Value, int Count)> Measure);

/// <summary>The whitelist of sales metrics. Request values only select entries of this list.</summary>
public static class SalesAnalyticsCatalog
{
    public const string Day = "day";
    public const string Week = "week";
    public const string Month = "month";
    public const string Course = "course";
    public const string Status = "status";
    public const string DiscountSource = "discount_source";
    public const string Coupon = "coupon";

    public const string From = "from";
    public const string To = "to";
    public const string CourseId = "course_id";

    public const int MaxDimensions = 2;
    public const int DefaultRowLimit = 100;
    public const int MaxRowLimit = 500;
    public const int DefaultRangeDays = 90;
    public const int MaxRangeDays = 366;

    private static readonly string[] PaidDimensions = [Day, Week, Month, Course, DiscountSource, Coupon];
    private static readonly string[] PlacedDimensions = [Day, Week, Month, Course, Status];
    private static readonly string[] Filters = [From, To, CourseId];

    public static readonly IReadOnlyList<SalesMetric> Metrics =
    [
        new("revenue", "Doanh thu: tổng tiền đã thu của các đơn đã thanh toán, theo ngày thanh toán (PaidAt).",
            "VND", "orders", true, PaidDimensions, Filters,
            facts => ((double)facts.Sum(fact => fact.FinalAmount), Orders(facts))),
        new("paid_orders", "Số đơn hàng đã thanh toán, theo ngày thanh toán.",
            "orders", "orders", true, PaidDimensions, Filters,
            facts => (Orders(facts), Orders(facts))),
        new("average_order_value", "Giá trị trung bình một đơn đã thanh toán.",
            "VND", "orders", true, PaidDimensions, Filters,
            facts => (Ratio((double)facts.Sum(fact => fact.FinalAmount), Orders(facts)), Orders(facts))),
        new("discount_amount", "Tổng tiền đã giảm (mã giảm giá và khuyến mãi) trên các đơn đã thanh toán.",
            "VND", "orders", true, PaidDimensions, Filters,
            facts => ((double)facts.Sum(fact => fact.DiscountAmount), Orders(facts))),
        new("orders", "Số đơn hàng được tạo, mọi trạng thái, theo ngày tạo (CreatedAt).",
            "orders", "orders", false, PlacedDimensions, Filters,
            facts => (Orders(facts), Orders(facts))),
        new("payment_rate", "Tỉ lệ đơn được thanh toán trên tổng số đơn đã tạo trong khoảng.",
            "ratio", "orders", false, [Day, Week, Month, Course], Filters,
            facts => (Ratio(Orders(facts.Where(fact => fact.Status == OrderStatus.Paid)), Orders(facts)), Orders(facts)))
    ];

    public static readonly IReadOnlyDictionary<string, string> Dimensions = new Dictionary<string, string>
    {
        [Day] = "Ngày (UTC), dạng yyyy-MM-dd.",
        [Week] = "Tuần ISO (UTC), giá trị là ngày thứ Hai đầu tuần.",
        [Month] = "Tháng (UTC), dạng yyyy-MM.",
        [Course] = "Khoá học (GUID, xem labels để có tên).",
        [Status] = "Trạng thái đơn: Pending, Paid, Expired, Cancelled.",
        [DiscountSource] = "Nguồn giảm giá: None, Coupon, Promotion.",
        [Coupon] = "Mã giảm giá đã dùng; null = đơn không dùng mã."
    };

    public static readonly IReadOnlyDictionary<string, string> FilterDescriptions = new Dictionary<string, string>
    {
        [From] = "Ngày bắt đầu (yyyy-MM-dd, UTC, tính cả ngày này). Mặc định: to - 89 ngày.",
        [To] = "Ngày kết thúc (yyyy-MM-dd, UTC, tính cả ngày này). Mặc định: hôm nay. Khoảng tối đa 366 ngày.",
        [CourseId] = "Chỉ tính một khoá học (GUID)."
    };

    public static SalesMetric? Find(string name) => Metrics.FirstOrDefault(metric => metric.Name == name);

    private static int Orders(IEnumerable<SalesFact> facts) => facts.Sum(fact => fact.Orders);

    private static double? Ratio(double numerator, int denominator) => denominator == 0 ? null : numerator / denominator;
}
