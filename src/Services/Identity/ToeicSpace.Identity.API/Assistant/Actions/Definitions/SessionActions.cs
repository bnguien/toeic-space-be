using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions.Definitions;

/// <summary>The timetable of a class. Times are Vietnam time.</summary>
internal static class SessionActions
{
    private const string Sessions = "classroom/api/v1/class-sessions";
    private const string TimeZone = "Asia/Ho_Chi_Minh";

    private static readonly AdminActionParameter Class = new("class", "tên hoặc mã lớp", Required: true);
    private static readonly AdminActionParameter Mode = new("mode", "trực tuyến (Online) hay tại phòng (Offline), mặc định Online", Enum: ["Online", "Offline"]);
    private static readonly AdminActionParameter Session = new("session", "mã buổi học, khi đã biết");

    private static readonly Dictionary<string, (string Day, string Label)> Weekdays = new(StringComparer.OrdinalIgnoreCase)
    {
        ["t2"] = ("Monday", "Thứ 2"), ["2"] = ("Monday", "Thứ 2"), ["hai"] = ("Monday", "Thứ 2"), ["monday"] = ("Monday", "Thứ 2"),
        ["t3"] = ("Tuesday", "Thứ 3"), ["3"] = ("Tuesday", "Thứ 3"), ["ba"] = ("Tuesday", "Thứ 3"), ["tuesday"] = ("Tuesday", "Thứ 3"),
        ["t4"] = ("Wednesday", "Thứ 4"), ["4"] = ("Wednesday", "Thứ 4"), ["tư"] = ("Wednesday", "Thứ 4"), ["wednesday"] = ("Wednesday", "Thứ 4"),
        ["t5"] = ("Thursday", "Thứ 5"), ["5"] = ("Thursday", "Thứ 5"), ["năm"] = ("Thursday", "Thứ 5"), ["thursday"] = ("Thursday", "Thứ 5"),
        ["t6"] = ("Friday", "Thứ 6"), ["6"] = ("Friday", "Thứ 6"), ["sáu"] = ("Friday", "Thứ 6"), ["friday"] = ("Friday", "Thứ 6"),
        ["t7"] = ("Saturday", "Thứ 7"), ["7"] = ("Saturday", "Thứ 7"), ["bảy"] = ("Saturday", "Thứ 7"), ["saturday"] = ("Saturday", "Thứ 7"),
        ["cn"] = ("Sunday", "Chủ nhật"), ["chủ nhật"] = ("Sunday", "Chủ nhật"), ["sunday"] = ("Sunday", "Chủ nhật")
    };

    public static IEnumerable<AdminActionDefinition> All()
    {
        yield return new("session.schedule_weekly", "Xếp lịch học hằng tuần", AdminActionTier.Careful,
            "Xếp lịch cố định theo thứ trong tuần cho lớp và tạo sẵn các buổi học. Lớp phải có giáo viên và ngày học.",
            [
                Class,
                new("days", "các thứ trong tuần, ví dụ \"T2, T4, T6\"", Required: true, Multiple: true),
                new("startTime", "giờ bắt đầu", Required: true),
                new("endTime", "giờ kết thúc", Required: true),
                new("from", "từ ngày, mặc định ngày khai giảng", Type: "date"),
                new("to", "đến ngày, mặc định ngày kết thúc lớp", Type: "date"),
                Mode
            ],
            "Xếp lịch lớp TOEIC 650 tối T2, T4, T6 từ 19h30 đến 21h")
        {
            Plan = ScheduleWeeklyAsync
        };
        yield return new("session.create", "Thêm buổi học", AdminActionTier.Light,
            "Thêm một buổi học lẻ (học bù, ôn tập) cho lớp.",
            [
                Class,
                new("date", "ngày học", Required: true, Type: "date"),
                new("startTime", "giờ bắt đầu", Required: true),
                new("endTime", "giờ kết thúc", Required: true),
                new("title", "tên buổi học, ví dụ Ôn tập Part 5; học bù thì ghi Học bù"),
                Mode,
                new("room", "phòng học, bắt buộc khi học tại phòng")
            ],
            "Thêm buổi học bù cho lớp TOEIC 650 ngày 10/01/2027 từ 19h đến 21h")
        {
            Plan = CreateAsync
        };
        yield return new("session.reschedule", "Dời buổi học", AdminActionTier.Careful,
            "Dời một buổi học sang ngày hoặc giờ khác.",
            [
                Class,
                new("date", "ngày hiện tại của buổi học", Required: true, Type: "date"),
                new("time", "giờ hiện tại, khi ngày đó có nhiều buổi"),
                new("newDate", "ngày mới", Type: "date"),
                new("newStartTime", "giờ bắt đầu mới"),
                new("newEndTime", "giờ kết thúc mới"),
                new("reason", "lý do", Required: true),
                Session
            ],
            "Dời buổi học lớp TOEIC 650 ngày 10/01/2027 sang 12/01/2027 vì giáo viên bận")
        {
            Plan = RescheduleAsync
        };
        yield return new("session.cancel", "Huỷ buổi học", AdminActionTier.Careful,
            "Huỷ một buổi học đã lên lịch. Không khôi phục được, muốn học thì thêm buổi mới.",
            [
                Class,
                new("date", "ngày của buổi học", Required: true, Type: "date"),
                new("time", "giờ bắt đầu, khi ngày đó có nhiều buổi"),
                new("reason", "lý do", Required: true),
                Session
            ],
            "Huỷ buổi học lớp TOEIC 650 ngày 10/01/2027 vì mất điện")
        {
            Plan = CancelAsync
        };
        yield return new("session.cancel_range", "Cho lớp nghỉ nhiều ngày", AdminActionTier.Careful,
            "Huỷ mọi buổi học của một lớp trong khoảng ngày, ví dụ nghỉ lễ. Không khôi phục được.",
            [
                Class,
                new("from", "từ ngày", Required: true, Type: "date"),
                new("to", "đến hết ngày", Required: true, Type: "date"),
                new("reason", "lý do", Required: true)
            ],
            "Cho lớp TOEIC 650 nghỉ Tết từ 01/02/2027 đến 12/02/2027")
        {
            Plan = CancelRangeAsync
        };
    }

    private static async Task<AdminActionPlan> ScheduleWeeklyAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var arguments = context.Arguments;
        var days = arguments.List("days")
            .Select(day => day.Replace("thứ", "", StringComparison.OrdinalIgnoreCase).Trim())
            .Select(day => Weekdays.TryGetValue(day, out var found)
                ? found
                : throw AdminActionException.Invalid($"\"{day}\" không phải thứ trong tuần. Ví dụ: T2, T4, T6, CN."))
            .Distinct()
            .ToList();
        var (start, end) = Hours(arguments, "startTime", "endTime");
        var from = arguments.Date("from") ?? ClassDate(owner, "startDate");
        var to = arguments.Date("to") ?? ClassDate(owner, "endDate");
        ClassActions.RequireOrder(from, to);
        var mode = ModeOf(arguments);
        if (mode == "Offline" && owner.Text("defaultRoomId") is null)
        {
            throw AdminActionException.Invalid($"Lớp {owner.Text("name")} chưa có phòng mặc định. Đặt phòng cho lớp trước, hoặc học trực tuyến.");
        }

        var name = owner.Text("name")!;
        var dayNames = days.Select(day => day.Day).ToHashSet();
        var today = DateOnly.FromDateTime(AdminActionArguments.ToLocal(DateTime.UtcNow).DateTime);
        var count = Enumerable.Range(0, Math.Min(to.DayNumber - from.DayNumber + 1, 1000))
            .Select(from.AddDays)
            .Count(date => date >= today && dayNames.Contains(date.DayOfWeek.ToString()));
        if (count == 0)
        {
            throw AdminActionException.Invalid("Khoảng ngày này không có buổi học nào sắp tới.");
        }

        return new AdminActionPlan(
            $"Xếp lịch lớp {name}: khoảng {count} buổi",
            new AdminApiRequest(HttpMethod.Post, $"classroom/api/v1/classes/{owner.Id()}/schedules", new JsonObject
            {
                ["classId"] = owner.Id(),
                ["daysOfWeek"] = new JsonArray([.. days.Select(day => (JsonNode)day.Day)]),
                ["startTime"] = start.ToString("HH:mm:ss"),
                ["endTime"] = end.ToString("HH:mm:ss"),
                ["teacherId"] = Teacher(owner),
                ["mode"] = mode,
                ["timeZoneId"] = TimeZone,
                ["effectiveFrom"] = AdminActionText.Iso(from),
                ["effectiveTo"] = AdminActionText.Iso(to)
            }),
            [
                new(name, owner.Id(), "Ngày học", null, string.Join(", ", days.Select(day => day.Label))),
                new(name, owner.Id(), "Giờ học", null, $"{start:HH:mm} – {end:HH:mm}"),
                new(name, owner.Id(), "Thời gian", null, $"{AdminActionText.Date(from < today ? today : from)} – {AdminActionText.Date(to)}"),
                new(name, owner.Id(), "Hình thức", null, AdminActionText.Label(mode))
            ])
        {
            Page = $"/admin/classes/list/{owner.Id()}"
        };
    }

    private static async Task<AdminActionPlan> CreateAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var arguments = context.Arguments;
        var date = arguments.RequiredDate("date");
        var (start, end) = Hours(arguments, "startTime", "endTime");
        var mode = arguments.Text("mode") is null && arguments.Text("room") is not null ? "Offline" : ModeOf(arguments);
        var room = mode == "Offline"
            ? arguments.Text("room") is null
                ? throw AdminActionException.Invalid("Học tại phòng thì cần tên phòng.")
                : await context.RoomAsync(ct)
            : null;
        var title = arguments.Text("title") ?? "Buổi học thêm";
        var name = owner.Text("name")!;
        var changes = new List<AdminActionChange>
        {
            new(name, owner.Id(), "Buổi học", null, title),
            new(name, owner.Id(), "Thời gian", null, $"{start:HH:mm} – {end:HH:mm} {AdminActionText.Date(date)}"),
            new(name, owner.Id(), "Hình thức", null, room is null ? AdminActionText.Label(mode) : $"{room.Text("name")}, {room.Text("centerName")}")
        };
        return new AdminActionPlan(
            $"Thêm buổi học cho lớp {name} ngày {AdminActionText.Date(date)}",
            new AdminApiRequest(HttpMethod.Post, Sessions, new JsonObject
            {
                ["classId"] = owner.Id(),
                ["teacherId"] = Teacher(owner),
                ["title"] = title,
                ["sessionType"] = "Makeup",
                ["startAt"] = AdminActionText.Iso(AdminActionArguments.ToUtc(date, start)),
                ["endAt"] = AdminActionText.Iso(AdminActionArguments.ToUtc(date, end)),
                ["mode"] = mode,
                ["roomId"] = room?.Id()
            }),
            changes)
        {
            Page = "/admin/teachers/schedule"
        };
    }

    private static async Task<AdminActionPlan> RescheduleAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var session = await context.SessionAsync(owner, ct);
        var arguments = context.Arguments;
        var oldStart = session.Utc("startAt")!.Value;
        var oldEnd = session.Utc("endAt")!.Value;
        var local = AdminActionArguments.ToLocal(oldStart);
        var date = arguments.Date("newDate") ?? DateOnly.FromDateTime(local.DateTime);
        var startTime = arguments.Time("newStartTime") ?? TimeOnly.FromDateTime(local.DateTime);
        var start = AdminActionArguments.ToUtc(date, startTime);
        // Moving the start keeps the length unless a new end is given.
        var end = arguments.Time("newEndTime") is { } endTime ? AdminActionArguments.ToUtc(date, endTime) : start + (oldEnd - oldStart);
        if (end <= start)
        {
            throw AdminActionException.Invalid("Giờ kết thúc phải sau giờ bắt đầu.");
        }

        if (start == oldStart && end == oldEnd)
        {
            throw AdminActionException.NothingToDo("Ngày giờ mới trùng với lịch hiện tại. Cho biết ngày hoặc giờ mới.");
        }

        return new AdminActionPlan(
            $"Dời buổi {session.Text("title")} của lớp {owner.Text("name")}",
            new AdminApiRequest(HttpMethod.Put, $"{Sessions}/{session.Id()}", new JsonObject
            {
                ["teacherId"] = session.Copy("teacherId"),
                ["title"] = session.Copy("title"),
                ["description"] = session.Copy("description"),
                ["startAt"] = AdminActionText.Iso(start),
                ["endAt"] = AdminActionText.Iso(end),
                ["mode"] = session.Copy("mode"),
                ["roomId"] = session.Copy("roomId"),
                ["notes"] = session.Copy("notes"),
                ["reason"] = arguments.RequiredText("reason"),
                ["expectedVersion"] = session.Copy("version")
            }),
            [
                new(session.Text("title")!, session.Id(), "Bắt đầu", AdminActionText.Moment(oldStart), AdminActionText.Moment(start)),
                new(session.Text("title")!, session.Id(), "Kết thúc", AdminActionText.Moment(oldEnd), AdminActionText.Moment(end)),
                .. context.ReasonChange(session.Text("title")!, session.Id())
            ])
        {
            Page = "/admin/teachers/schedule"
        };
    }

    private static async Task<AdminActionPlan> CancelAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var session = await context.SessionAsync(owner, ct);
        return new AdminActionPlan(
            $"Huỷ buổi {session.Text("title")} của lớp {owner.Text("name")}, {AdminActionText.Moment(session.Utc("startAt")!.Value)}",
            new AdminApiRequest(HttpMethod.Post, $"{Sessions}/{session.Id()}/cancel",
                new JsonObject { ["reason"] = context.Arguments.RequiredText("reason") }),
            [
                new(session.Text("title")!, session.Id(), "Trạng thái", AdminActionText.Label(session.Text("status")), AdminActionText.Label("Cancelled")),
                .. context.ReasonChange(session.Text("title")!, session.Id())
            ])
        {
            Page = "/admin/teachers/schedule"
        };
    }

    private static async Task<AdminActionPlan> CancelRangeAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var from = context.Arguments.RequiredDate("from");
        var to = context.Arguments.RequiredDate("to");
        ClassActions.RequireOrder(from, to);
        var start = AdminActionArguments.ToUtc(from, TimeOnly.MinValue);
        var end = AdminActionArguments.ToUtc(to.AddDays(1), TimeOnly.MinValue);
        var answer = await context.GetAsync(
            $"{Sessions}?classId={owner.Id()}&status=Scheduled&page=1&pageSize=50&from={AdminActionText.Iso(start)}&to={AdminActionText.Iso(end)}", ct);
        var sessions = answer.Items();
        if (sessions.Count == 0)
        {
            throw AdminActionException.NothingToDo(
                $"Lớp {owner.Text("name")} không có buổi học nào từ {AdminActionText.Date(from)} đến {AdminActionText.Date(to)}.");
        }

        var count = Math.Max(answer.Count("totalCount"), sessions.Count);
        return new AdminActionPlan(
            $"Huỷ {count} buổi của lớp {owner.Text("name")} từ {AdminActionText.Date(from)} đến {AdminActionText.Date(to)}",
            new AdminApiRequest(HttpMethod.Post, $"classroom/api/v1/classes/{owner.Id()}/schedules/cancel-sessions", new JsonObject
            {
                ["from"] = AdminActionText.Iso(start),
                ["to"] = AdminActionText.Iso(end),
                ["reason"] = context.Arguments.RequiredText("reason")
            }),
            [.. sessions.Select(session => new AdminActionChange(session.Text("title")!, session.Id(),
                AdminActionText.Moment(session.Utc("startAt")!.Value), AdminActionText.Label("Scheduled"), AdminActionText.Label("Cancelled")))])
        {
            Affected = count,
            Page = "/admin/teachers/schedule"
        };
    }

    private static string Teacher(JsonNode owner)
        => owner.Text("teacherId") ?? throw AdminActionException.Invalid($"Lớp {owner.Text("name")} chưa có giáo viên. Gán giáo viên trước.");

    private static DateOnly ClassDate(JsonNode owner, string field)
        => DateOnly.TryParseExact(owner.Text(field), "yyyy-MM-dd", out var date)
            ? date
            : throw AdminActionException.Invalid($"Lớp {owner.Text("name")} chưa có ngày khai giảng hoặc kết thúc.");

    private static string ModeOf(AdminActionArguments arguments)
        => string.Equals(arguments.Text("mode"), "Offline", StringComparison.OrdinalIgnoreCase) ? "Offline" : "Online";

    private static (TimeOnly Start, TimeOnly End) Hours(AdminActionArguments arguments, string startName, string endName)
    {
        var start = arguments.Time(startName) ?? throw AdminActionException.Invalid("Còn thiếu giờ bắt đầu.");
        var end = arguments.Time(endName) ?? throw AdminActionException.Invalid("Còn thiếu giờ kết thúc.");
        return start < end ? (start, end) : throw AdminActionException.Invalid("Giờ kết thúc phải sau giờ bắt đầu.");
    }
}
