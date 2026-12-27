using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions.Definitions;

/// <summary>Courses, prices, promotions and coupons.</summary>
internal static class CommerceActions
{
    private const string Courses = "content/api/v1/courses";
    private const string Promotions = "content/api/v1/admin/course-promotions";
    private const string Coupons = "payment/api/v1/admin/coupons";
    private const string CouponsPage = "/admin/courses/coupons";
    private const string PromotionsPage = "/admin/courses/promotions";

    private const int MaxPromotionName = 160;

    private static readonly AdminActionParameter Course = new("course", "tên hoặc mã khoá học", Required: true);
    private static readonly AdminActionParameter Percent = new("percent", "giảm đi bao nhiêu phần trăm, ví dụ 15");
    private static readonly AdminActionParameter Amount = new("amount", "số tiền trừ đi khỏi giá, ví dụ giảm 100k; giá sau khi giảm thì không ghi ở đây");
    private static readonly AdminActionParameter FinalPrice = new("finalPrice",
        "giá bán sau khi giảm, khi câu nói \"giảm còn 1tr5\", \"bán còn 990k\", \"giá chỉ 500k\"");
    private static readonly AdminActionParameter EndDate = new("endDate",
        "áp dụng đến hết ngày nào", Required: true, Type: "date");
    private static readonly AdminActionParameter MaxDiscount = new("maxDiscount", "giảm tối đa bao nhiêu tiền, khi giảm theo phần trăm");

    public static IEnumerable<AdminActionDefinition> All()
    {
        yield return CourseStatus("course.publish", "Xuất bản khoá học", AdminActionTier.Careful,
            "Đưa khoá học lên trang bán cho học viên.", "Xuất bản khoá TOEIC 650", "publish", "Draft", "Published", null);
        yield return CourseStatus("course.archive", "Lưu trữ khoá học", AdminActionTier.Careful,
            "Ngừng bán khoá học. Khôi phục về bản nháp được.", "Ngừng bán khoá TOEIC 450", "archive", null, "Archived", null);
        yield return CourseStatus("course.restore", "Khôi phục khoá học", AdminActionTier.Light,
            "Đưa khoá học đã lưu trữ về bản nháp.", "Khôi phục khoá TOEIC 450", "restore", "Archived", "Draft", "course.archive");
        yield return new("course.set_price", "Đổi giá khoá học", AdminActionTier.Careful,
            "Đổi giá bán hoặc số chỗ của khoá học. Đơn đã đặt giữ giá cũ.",
            [Course, new("price", "giá mới, 0 là miễn phí"), new("capacity", "số chỗ tối đa", Type: "integer")],
            "Đổi giá khoá TOEIC 650 thành 1.200.000đ")
        {
            Plan = SetPriceAsync
        };
        yield return new("course.create", "Tạo khoá học", AdminActionTier.OnPage,
            "Tạo khoá học mới, soạn chương và bài học: làm trên trang khoá học.",
            [], "Tạo khoá học mới")
        {
            Redirect = (_, _) => Task.FromResult(new AdminActionRedirect("/admin/courses/list", "Khoá học"))
        };
        yield return new("promotion.create", "Tạo khuyến mãi khoá học", AdminActionTier.Careful,
            "Giảm giá trực tiếp trên trang bán cho một hoặc nhiều khoá học trong một khoảng thời gian.",
            [
                new("name", "tên chương trình, không nói thì bỏ trống"),
                new("courses", "các khoá học, cách nhau bằng dấu phẩy", Required: true, Multiple: true),
                Percent, Amount, FinalPrice, MaxDiscount,
                new("startDate", "từ ngày, mặc định hôm nay", Type: "date"),
                EndDate,
                new("usageLimit", "số lượt tối đa", Type: "integer")
            ],
            "Giảm 20% khoá TOEIC 650 từ 01/01/2027 đến 07/01/2027, tên Chào năm mới")
        {
            Plan = CreatePromotionAsync
        };
        yield return PromotionSwitch("promotion.activate", "Bật khuyến mãi", true, "Bật lại khuyến mãi Chào năm mới");
        yield return PromotionSwitch("promotion.deactivate", "Tắt khuyến mãi", false, "Tắt khuyến mãi Chào năm mới");
        yield return new("coupon.create", "Tạo mã giảm giá", AdminActionTier.Careful,
            "Tạo mã giảm giá học viên nhập khi thanh toán. Không nêu khoá học thì áp dụng cho mọi khoá.",
            [
                new("code", "mã, 3 đến 32 ký tự chữ, số, gạch nối; không nói thì bỏ trống"),
                Percent, Amount, MaxDiscount,
                new("minOrder", "đơn tối thiểu"),
                new("startDate", "từ ngày, mặc định hôm nay", Type: "date"),
                EndDate,
                new("usageLimit", "tổng số lượt dùng", Type: "integer"),
                new("perUserLimit", "số lượt mỗi người, mặc định 1", Type: "integer"),
                new("courses", "chỉ áp dụng cho các khoá học này", Multiple: true),
                new("description", "ghi chú")
            ],
            "Tạo mã TET2027 giảm 15%, tối đa 200k, dùng đến 15/02/2027, 100 lượt")
        {
            Plan = CreateCouponAsync
        };
        yield return new("coupon.update", "Sửa mã giảm giá", AdminActionTier.Careful,
            "Gia hạn hoặc đổi số lượt của một mã giảm giá.",
            [
                new("coupon", "mã giảm giá", Required: true),
                new("endDate", "đến hết ngày", Type: "date"),
                new("addUsage", "số lượt CỘNG THÊM, khi câu nói \"thêm 50 lượt\", \"cho thêm 50 lượt\"", Type: "integer"),
                new("usageLimit", "TỔNG số lượt mới, chỉ khi câu nói \"tổng 50 lượt\", \"tối đa 50 lượt\"", Type: "integer")
            ],
            "Gia hạn mã TET2027 đến 28/02/2027")
        {
            Plan = UpdateCouponAsync
        };
        yield return CouponSwitch("coupon.activate", "Bật mã giảm giá", true, "Bật lại mã TET2027");
        yield return CouponSwitch("coupon.deactivate", "Tắt mã giảm giá", false, "Tắt mã TET2027");
    }

    private static AdminActionDefinition CourseStatus(string name, string title, AdminActionTier tier, string description,
        string example, string call, string? from, string target, string? undo)
        => new(name, title, tier, description, [Course], example)
        {
            Plan = async (context, ct) =>
            {
                var course = await context.CourseAsync("course", ct);
                var status = course.Text("status");
                if (status == target || (from is not null && status != from))
                {
                    throw AdminActionException.NothingToDo($"Khoá {course.Text("title")} đang ở trạng thái \"{AdminActionText.Label(status)}\".");
                }

                return new AdminActionPlan(
                    $"{title}: {course.Text("title")}",
                    new AdminApiRequest(HttpMethod.Post, $"{Courses}/{course.Id()}/{call}"),
                    [new(course.Text("title")!, course.Id(), "Trạng thái", AdminActionText.Label(status), AdminActionText.Label(target))])
                {
                    // Restoring lands on Draft, so only a draft goes back to exactly where it was.
                    Undo = undo is not null ? new(undo, new JsonObject { ["course"] = course.Id() })
                        : target == "Archived" && status == "Draft" ? new("course.restore", new JsonObject { ["course"] = course.Id() })
                        : null,
                    Page = $"/admin/courses/list/{course.Id()}"
                };
            }
        };

    private static async Task<AdminActionPlan> SetPriceAsync(AdminActionContext context, CancellationToken ct)
    {
        var course = await context.CourseAsync("course", ct);
        var title = course.Text("title")!;
        var oldPrice = course.Amount("price") ?? 0;
        var price = context.Arguments.Money("price") ?? oldPrice;
        var oldCapacity = course.Text("capacity");
        var capacity = context.Arguments.Integer("capacity", 1, 1_000_000)?.ToString() ?? oldCapacity;
        var changes = new List<AdminActionChange>();
        if (price != oldPrice)
        {
            changes.Add(new(title, course.Id(), "Giá bán", AdminActionText.Money(oldPrice), AdminActionText.Money(price)));
        }

        if (capacity != oldCapacity)
        {
            changes.Add(new(title, course.Id(), "Số chỗ", oldCapacity ?? "Không giới hạn", capacity));
        }

        if (changes.Count == 0)
        {
            throw AdminActionException.NothingToDo($"Khoá {title} đang có giá {AdminActionText.Money(oldPrice)}. Cho biết giá hoặc số chỗ mới.");
        }

        var undo = new JsonObject { ["course"] = course.Id(), ["price"] = oldPrice.ToString("0", System.Globalization.CultureInfo.InvariantCulture) };
        if (oldCapacity is not null)
        {
            undo["capacity"] = oldCapacity;
        }

        return new AdminActionPlan(
            $"Đổi giá khoá {title}",
            new AdminApiRequest(HttpMethod.Put, $"{Courses}/{course.Id()}/pricing",
                new JsonObject { ["price"] = price, ["capacity"] = capacity is null ? null : int.Parse(capacity) }),
            changes)
        {
            Undo = oldCapacity is null && capacity is not null ? null : new("course.set_price", undo),
            Page = $"/admin/courses/list/{course.Id()}"
        };
    }

    private static async Task<AdminActionPlan> CreatePromotionAsync(AdminActionContext context, CancellationToken ct)
    {
        var arguments = context.Arguments;
        var courses = await context.CoursesAsync("courses", ct);
        var name = arguments.Text("name") ?? DefaultName(courses);
        arguments.Pin("name", name);
        var discount = arguments.Money("finalPrice") is { } finalPrice
            ? DiscountTo(finalPrice, arguments, courses)
            : DiscountOf(arguments);
        var (start, end) = Period(arguments);
        var limit = arguments.Integer("usageLimit", 1, 1_000_000);
        var changes = new List<AdminActionChange>
        {
            new(name, null, "Mức giảm", null, discount.Label),
            new(name, null, "Thời gian", null, $"{AdminActionText.Moment(start)} – {AdminActionText.Moment(end)}"),
            new(name, null, "Số lượt", null, limit?.ToString() ?? "Không giới hạn")
        };
        changes.AddRange(courses.Select(course =>
        {
            var price = course.Amount("price") ?? 0;
            return new AdminActionChange(course.Text("title")!, course.Id(), "Giá bán",
                AdminActionText.Money(price), AdminActionText.Money(Discounted(price, discount)));
        }));
        return new AdminActionPlan(
            $"Tạo khuyến mãi {name}: giảm {discount.Label} cho {courses.Count} khoá",
            new AdminApiRequest(HttpMethod.Post, Promotions, new JsonObject
            {
                ["name"] = name,
                ["discountType"] = discount.Type,
                ["discountValue"] = discount.Value,
                ["maximumDiscountAmount"] = discount.Maximum,
                ["startAt"] = AdminActionText.Iso(start),
                ["expiresAt"] = AdminActionText.Iso(end),
                ["isActive"] = true,
                ["usageLimit"] = limit,
                ["courseIds"] = Ids(courses)
            }),
            changes)
        {
            Affected = courses.Count,
            Page = PromotionsPage
        };
    }

    private static AdminActionDefinition PromotionSwitch(string name, string title, bool active, string example)
        => new(name, title, AdminActionTier.Careful, $"{title} của khoá học.",
            [new("promotion", "tên khuyến mãi, chưa rõ thì bỏ trống")], example)
        {
            Plan = async (context, ct) =>
            {
                var promotion = await context.PromotionAsync(ct, offered: !active);
                return Switch(title, promotion, promotion.Text("name")!, active, "khuyến mãi", $"{Promotions}/{promotion.Id()}/{(active ? "activate" : "deactivate")}",
                    HttpMethod.Post, null, new(active ? "promotion.deactivate" : "promotion.activate", new JsonObject { ["promotion"] = promotion.Id() }), PromotionsPage);
            }
        };

    private static async Task<AdminActionPlan> CreateCouponAsync(AdminActionContext context, CancellationToken ct)
    {
        var arguments = context.Arguments;
        var discount = DiscountOf(arguments);
        var code = (arguments.Text("code") ?? NewCouponCode(discount)).ToUpperInvariant();
        arguments.Pin("code", code);
        if (code.Length is < 3 or > 32 || code.Any(letter => letter is not (>= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_')))
        {
            throw AdminActionException.Invalid("Mã giảm giá gồm 3 đến 32 ký tự không dấu: chữ, số, gạch nối.");
        }

        var found = (await context.GetAsync($"{Coupons}?search={Uri.EscapeDataString(code)}&page=1&pageSize=20", ct)).Items();
        if (found.Any(coupon => coupon.Text("code") == code))
        {
            throw new AdminActionException(StatusCodes.Status409Conflict, "coupon_exists", $"Mã {code} đã có rồi. Chọn mã khác hoặc sửa mã đó.");
        }

        var (start, end) = Period(arguments);
        var courses = arguments.Text("courses") is null ? [] : await context.CoursesAsync("courses", ct);
        var limit = arguments.Integer("usageLimit", 1, 1_000_000);
        var perUser = arguments.Integer("perUserLimit", 1, 1000) ?? 1;
        var minimum = arguments.Money("minOrder") ?? 0;
        var changes = new List<AdminActionChange>
        {
            new(code, null, "Mức giảm", null, discount.Label),
            new(code, null, "Thời gian", null, $"{AdminActionText.Moment(start)} – {AdminActionText.Moment(end)}"),
            new(code, null, "Tổng số lượt", null, limit?.ToString() ?? "Không giới hạn"),
            new(code, null, "Lượt mỗi người", null, perUser.ToString()),
            new(code, null, "Áp dụng cho", null, courses.Count == 0 ? "Mọi khoá học" : string.Join(", ", courses.Select(course => course.Text("title"))))
        };
        if (minimum > 0)
        {
            changes.Add(new(code, null, "Đơn tối thiểu", null, AdminActionText.Money(minimum)));
        }

        return new AdminActionPlan(
            $"Tạo mã {code} giảm {discount.Label}",
            new AdminApiRequest(HttpMethod.Post, Coupons, new JsonObject
            {
                ["code"] = code,
                ["description"] = arguments.Text("description"),
                ["discountType"] = discount.Type,
                ["discountValue"] = discount.Value,
                ["minimumOrderAmount"] = minimum,
                ["maximumDiscountAmount"] = discount.Maximum,
                ["startAt"] = AdminActionText.Iso(start),
                ["expiresAt"] = AdminActionText.Iso(end),
                ["usageLimit"] = limit,
                ["perUserLimit"] = perUser,
                ["isActive"] = true,
                ["applicableCourseIds"] = Ids(courses)
            }),
            changes)
        {
            Undo = new("coupon.deactivate", new JsonObject { ["coupon"] = code }),
            Page = CouponsPage
        };
    }

    private static async Task<AdminActionPlan> UpdateCouponAsync(AdminActionContext context, CancellationToken ct)
    {
        var coupon = await context.CouponAsync(ct);
        var code = coupon.Text("code")!;
        var body = CouponBody(coupon);
        var changes = new List<AdminActionChange>();
        if (context.Arguments.Date("endDate") is { } endDate)
        {
            var end = EndOf(endDate);
            changes.Add(new(code, coupon.Id(), "Hết hạn", AdminActionText.Moment(coupon.Utc("expiresAt")!.Value), AdminActionText.Moment(end)));
            body["expiresAt"] = AdminActionText.Iso(end);
        }

        var limitNow = coupon.Text("usageLimit") is null ? (int?)null : coupon.Count("usageLimit");
        var added = context.Arguments.Integer("addUsage", 1, 1_000_000);
        if (added is not null && limitNow is null)
        {
            throw AdminActionException.NothingToDo($"Mã {code} đang không giới hạn số lượt, không cần thêm.");
        }

        if ((context.Arguments.Integer("usageLimit", 1, 1_000_000) ?? limitNow + added) is { } limit)
        {
            changes.Add(new(code, coupon.Id(), "Tổng số lượt", coupon.Text("usageLimit") ?? "Không giới hạn", limit.ToString()));
            body["usageLimit"] = limit;
        }

        changes.RemoveAll(change => change.Before == change.After);
        if (changes.Count == 0)
        {
            throw AdminActionException.NothingToDo("Chưa có gì thay đổi. Cho biết ngày hết hạn hoặc số lượt mới.");
        }

        return new AdminActionPlan($"Sửa mã {code}", new AdminApiRequest(HttpMethod.Put, $"{Coupons}/{coupon.Id()}", body), changes)
        {
            Page = CouponsPage
        };
    }

    private static AdminActionDefinition CouponSwitch(string name, string title, bool active, string example)
        => new(name, title, AdminActionTier.Careful, active ? "Cho mã giảm giá dùng lại được." : "Ngừng nhận một mã giảm giá.",
            [new("coupon", "mã giảm giá, chưa rõ thì bỏ trống")], example)
        {
            Plan = async (context, ct) =>
            {
                var coupon = await context.CouponAsync(ct, offered: !active);
                var body = CouponBody(coupon);
                body["isActive"] = true;
                return Switch(title, coupon, coupon.Text("code")!, active, "mã",
                    active ? $"{Coupons}/{coupon.Id()}" : $"{Coupons}/{coupon.Id()}/deactivate",
                    active ? HttpMethod.Put : HttpMethod.Post, active ? body : null,
                    new(active ? "coupon.deactivate" : "coupon.activate", new JsonObject { ["coupon"] = coupon.Id() }), CouponsPage);
            }
        };

    private static AdminActionPlan Switch(string title, JsonNode item, string label, bool active, string noun, string path,
        HttpMethod method, JsonObject? body, AdminActionUndo undo, string page)
    {
        if (item.Flag("isActive") == active)
        {
            throw AdminActionException.NothingToDo($"{char.ToUpperInvariant(noun[0])}{noun[1..]} {label} đang {(active ? "bật" : "tắt")} sẵn.");
        }

        if (active && item.Utc("expiresAt") <= DateTime.UtcNow)
        {
            throw AdminActionException.NothingToDo($"{char.ToUpperInvariant(noun[0])}{noun[1..]} {label} đã hết hạn. Gia hạn trước rồi mới bật.");
        }

        return new AdminActionPlan($"{title}: {label}", new AdminApiRequest(method, path, body),
            [new(label, item.Id(), "Trạng thái", active ? "Đang tắt" : "Đang bật", active ? "Đang bật" : "Đang tắt")])
        {
            Undo = undo,
            Page = page
        };
    }

    /// <summary>The update endpoint replaces the whole coupon.</summary>
    private static JsonObject CouponBody(JsonNode coupon)
    {
        string[] fields =
        [
            "code", "description", "discountType", "discountValue", "minimumOrderAmount", "maximumDiscountAmount",
            "startAt", "expiresAt", "usageLimit", "perUserLimit", "isActive", "applicableCourseIds"
        ];
        return new JsonObject(fields.Select(field => KeyValuePair.Create(field, coupon.Copy(field))));
    }

    private static (string Type, decimal Value, decimal? Maximum, string Label) DiscountOf(AdminActionArguments arguments)
    {
        var percent = arguments.Percent("percent");
        var amount = arguments.Money("amount");
        var maximum = arguments.Money("maxDiscount");
        if (percent is null == amount is null)
        {
            throw AdminActionException.Invalid("Cho biết mức giảm: theo phần trăm hoặc theo số tiền, chọn một.");
        }

        return percent is { } value
            ? ("Percentage", value, maximum, $"{value:0.##}%" + (maximum is { } most ? $", tối đa {AdminActionText.Money(most)}" : ""))
            : ("FixedAmount", amount!.Value, null, AdminActionText.Money(amount.Value));
    }

    /// <summary>"GIAM20-7F3A", "GIAM200K-7F3A": short enough to read out, not guessable from the discount alone.</summary>
    private static string NewCouponCode((string Type, decimal Value, decimal? Maximum, string Label) discount)
    {
        var worth = discount.Type == "Percentage" ? $"{discount.Value:0}" : $"{discount.Value / 1000:0}K";
        return $"GIAM{worth}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
    }

    private static string DefaultName(IReadOnlyList<JsonNode> courses)
    {
        var name = $"Ưu đãi {(courses.Count == 1 ? courses[0].Text("title") : $"{courses.Count} khoá học")}";
        return name[..Math.Min(name.Length, MaxPromotionName)];
    }

    /// <summary>"Giảm còn 1tr5" names the price to sell at: the amount taken off is worked out from the course's own price.</summary>
    private static (string Type, decimal Value, decimal? Maximum, string Label) DiscountTo(
        decimal finalPrice, AdminActionArguments arguments, IReadOnlyList<JsonNode> courses)
    {
        if (arguments.Text("percent") is not null || arguments.Text("amount") is not null)
        {
            throw AdminActionException.Invalid("Cho biết một trong hai: mức giảm, hoặc giá bán sau khi giảm.");
        }

        var prices = courses.Select(course => course.Amount("price") ?? 0).Distinct().ToList();
        if (prices.Count > 1)
        {
            throw AdminActionException.Invalid("Các khoá này đang có giá khác nhau. Tạo khuyến mãi riêng cho từng khoá, hoặc cho biết mức giảm.");
        }

        if (finalPrice >= prices[0])
        {
            throw AdminActionException.Invalid($"Giá đang bán là {AdminActionText.Money(prices[0])}, giá sau khi giảm phải thấp hơn.");
        }

        var amount = prices[0] - finalPrice;
        return ("FixedAmount", amount, null, AdminActionText.Money(amount));
    }

    private static decimal Discounted(decimal price, (string Type, decimal Value, decimal? Maximum, string Label) discount)
    {
        var off = discount.Type == "Percentage" ? Math.Round(price * discount.Value / 100, MidpointRounding.AwayFromZero) : discount.Value;
        return Math.Max(0, price - Math.Min(off, discount.Maximum ?? off));
    }

    private static (DateTime Start, DateTime End) Period(AdminActionArguments arguments)
    {
        var today = DateOnly.FromDateTime(AdminActionArguments.ToLocal(DateTime.UtcNow).DateTime);
        var from = arguments.Date("startDate") ?? today;
        arguments.Pin("startDate", AdminActionText.Iso(from));
        var end = EndOf(arguments.RequiredDate("endDate"));
        var start = AdminActionArguments.ToUtc(from, TimeOnly.MinValue);
        return start < end ? (start, end) : throw AdminActionException.Invalid("Ngày kết thúc phải sau ngày bắt đầu.");
    }

    private static DateTime EndOf(DateOnly date)
    {
        var end = AdminActionArguments.ToUtc(date, new TimeOnly(23, 59, 59));
        return end > DateTime.UtcNow ? end : throw AdminActionException.Invalid("Ngày kết thúc đã qua.");
    }

    private static JsonArray Ids(IEnumerable<JsonNode> items) => new([.. items.Select(item => (JsonNode)item.Id())]);
}
