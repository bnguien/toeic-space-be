using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>
/// What a planner works with: the parameters and read access as the caller. The find methods turn what the admin typed
/// (a name, a code, an email or an id) into one record and pin its id.
/// </summary>
public sealed partial class AdminActionContext(AdminActionArguments arguments, AdminActionApi api, string bearer)
{
    private const int MaxCandidates = 10;

    public AdminActionArguments Arguments { get; } = arguments;

    public Task<JsonNode?> GetAsync(string path, CancellationToken ct) => api.GetAsync(path, bearer, ct);

    public Task<JsonNode> UserAsync(string parameter, CancellationToken ct, string? role = null)
        => FindAsync(new Target(parameter, role == "Teacher" ? "giáo viên" : role == "User" ? "học viên" : "tài khoản",
            "identity/api/v1/admin/users", role is null ? "" : $"&role={role}", ["email", "fullName"], UserLabel), ct);

    /// <summary>The reason goes to the log and to the people concerned: the admin reads it before confirming.</summary>
    public IEnumerable<AdminActionChange> ReasonChange(string entity, string id)
        => Arguments.Text("reason") is { } reason ? [new(entity, id, "Lý do", null, reason)] : [];

    /// <summary>Who teaches the class now; the class itself only holds the id.</summary>
    public async Task<string?> TeacherNameAsync(JsonNode owner, CancellationToken ct)
        => owner.Text("teacherId") is not { } id
            ? null
            : owner.Text("teacherName") ?? (await GetAsync($"identity/api/v1/admin/users/{id}", ct))?.Text("fullName") ?? "Giáo viên hiện tại";

    public async Task<IReadOnlyList<JsonNode>> StudentsAsync(string parameter, CancellationToken ct)
    {
        const int limit = 50;
        var names = Arguments.List(parameter);
        if (names.Count is 0 or > limit)
        {
            throw AdminActionException.Invalid($"Cần từ 1 đến {limit} học viên mỗi lần.");
        }

        var students = new List<JsonNode>();
        foreach (var name in names)
        {
            students.Add(await FindAsync(new Target(parameter, "học viên", "identity/api/v1/admin/users", "&role=User",
                ["email", "fullName"], UserLabel), name, ct));
        }

        var distinct = students.DistinctBy(student => student.Id()).ToList();
        Arguments.Pin(parameter, string.Join(", ", distinct.Select(student => student.Id())));
        return distinct;
    }

    public async Task<JsonNode> ClassAsync(CancellationToken ct, string parameter = "class")
    {
        var found = await FindAsync(new Target(parameter, "lớp", "classroom/api/v1/classes", "", ["code", "name"],
            item => $"{item.Text("name")} · {item.Text("code")} · {AdminActionText.Label(item.Text("status"))}"), ct);
        // One class is answered as { class, instructorHistory }.
        return found["class"] ?? found;
    }

    public Task<JsonNode> CourseAsync(string parameter, CancellationToken ct) => FindAsync(CourseTarget(parameter), ct);

    public async Task<IReadOnlyList<JsonNode>> CoursesAsync(string parameter, CancellationToken ct)
    {
        var courses = new List<JsonNode>();
        foreach (var name in Arguments.List(parameter))
        {
            courses.Add(await FindAsync(CourseTarget(parameter), name, ct));
        }

        var distinct = courses.DistinctBy(course => course.Id()).ToList();
        if (distinct.Count > 0)
        {
            Arguments.Pin(parameter, string.Join(", ", distinct.Select(course => course.Id())));
        }

        return distinct;
    }

    /// <param name="offered">Without a code ("tắt mã đang chạy"), the admin means one that is on (true) or off (false).</param>
    public async Task<JsonNode> CouponAsync(CancellationToken ct, bool? offered = null)
    {
        var target = new Target("coupon", "mã giảm giá", "payment/api/v1/admin/coupons", "", ["code"],
            item => $"{item.Text("code")} · {(item.Flag("isActive") ? "Đang bật" : "Đang tắt")}");
        if (offered is not { } isActive || Arguments.Text("coupon") is not null)
        {
            return await FindAsync(target, ct);
        }

        var coupons = (await GetAsync($"{target.Path}?page=1&pageSize=50", ct)).Items();
        var chosen = Offered(coupons.Where(item => item.Flag("isActive") == isActive).ToList(), target.Noun, isActive, target.Label, item => item.Id());
        Arguments.Pin("coupon", chosen.Id());
        return chosen;
    }

    public Task<JsonNode> TestAsync(CancellationToken ct)
        => FindAsync(new Target("test", "đề thi", "assessment/api/v1/tests", "", ["code", "title"],
            item => $"{item.Text("title")} · {AdminActionText.Label(item.Text("status"))}"), ct);

    public Task<JsonNode> PracticeSetAsync(CancellationToken ct)
        => FindAsync(new Target("practiceSet", "bộ luyện tập", "assessment/api/v1/practice-sets", "", ["code", "title"],
            item => $"{item.Text("title")} · {AdminActionText.Label(item.Text("status"))}"), ct);

    public Task<JsonNode> CenterAsync(CancellationToken ct)
        => FindAsync(new Target("center", "cơ sở", "classroom/api/v1/centers", "", ["name"],
            item => $"{item.Text("name")} · {item.Text("address")}"), ct);

    public Task<JsonNode> RoomAsync(CancellationToken ct)
        => FindAsync(new Target("room", "phòng", "classroom/api/v1/rooms", "&status=Active", ["name"],
            item => $"{item.Text("name")} · {item.Text("centerName")} · {item.Count("capacity")} chỗ"), ct);

    /// <summary>Promotions have no search: the whole list is short.</summary>
    /// <param name="offered">Without a name, the admin means one that is on (true) or off (false).</param>
    public async Task<JsonNode> PromotionAsync(CancellationToken ct, bool? offered = null)
    {
        var all = (await GetAsync("content/api/v1/admin/course-promotions", ct)).Items();
        if (offered is { } isActive && Arguments.Text("promotion") is null)
        {
            var one = Offered(all.Where(item => item["promotion"] is { } promotion && promotion.Flag("isActive") == isActive).ToList(), "khuyến mãi", isActive,
                item => item["promotion"].Text("name")!, item => item["promotion"].Id());
            Arguments.Pin("promotion", one["promotion"].Id());
            return one["promotion"]!;
        }

        var wanted = Arguments.RequiredText("promotion");
        var matches = all.Where(item => item["promotion"].Text("id") == wanted).ToList();
        if (matches.Count == 0)
        {
            matches = all.Where(item => (item["promotion"].Text("name") ?? "").Contains(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var exact = matches.Where(item => string.Equals(item["promotion"].Text("name"), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        var chosen = One(exact.Count > 0 ? exact : matches, wanted, "khuyến mãi",
            item => $"{item["promotion"].Text("name")} · {(item["promotion"].Flag("isActive") ? "Đang bật" : "Đang tắt")}",
            item => item["promotion"].Id());
        Arguments.Pin("promotion", chosen["promotion"].Id());
        return chosen["promotion"]!;
    }

    /// <summary>The class's scheduled session on a day; asks for the time when there are several.</summary>
    public async Task<JsonNode> SessionAsync(JsonNode owner, CancellationToken ct)
    {
        // Anything but an id ("thứ 4", "buổi tối") is not a session: the class and the day say which one.
        if (Guid.TryParse(Arguments.Text("session"), out var id))
        {
            return await GetAsync($"classroom/api/v1/class-sessions/{id}", ct) ?? throw AdminActionException.NotFound("Không tìm thấy buổi học này nữa.");
        }

        var date = Arguments.RequiredDate("date");
        var from = AdminActionArguments.ToUtc(date, TimeOnly.MinValue);
        var sessions = (await GetAsync(
            $"classroom/api/v1/class-sessions?classId={owner.Id()}&status=Scheduled&pageSize=50" +
            $"&from={AdminActionText.Iso(from)}&to={AdminActionText.Iso(from.AddDays(1))}", ct)).Items();
        if (Arguments.Time("time") is { } time)
        {
            var start = AdminActionArguments.ToUtc(date, time);
            sessions = sessions.Where(session => session.Utc("startAt") == start).ToList();
        }

        var chosen = One(sessions, $"{owner.Text("name")} ngày {AdminActionText.Date(date)}", "buổi học",
            session => $"{session.Text("title")} · {AdminActionText.Moment(session.Utc("startAt")!.Value)}", session => session.Id());
        Arguments.Pin("session", chosen.Id());
        return chosen;
    }

    public static string UserLabel(JsonNode user) => $"{user.Text("fullName")} · {AdminActionText.MaskEmail(user.Text("email"))}";

    private static Target CourseTarget(string parameter)
        => new(parameter, "khoá học", "content/api/v1/courses", "", ["code", "title", "slug"],
            item => $"{item.Text("title")} · {item.Text("code")} · {AdminActionText.Label(item.Text("status"))}");

    private async Task<JsonNode> FindAsync(Target target, CancellationToken ct)
    {
        var found = await FindAsync(target, Arguments.RequiredText(target.Parameter), ct);
        Arguments.Pin(target.Parameter, (found["class"] ?? found).Id());
        return found;
    }

    private async Task<JsonNode> FindAsync(Target target, string wanted, CancellationToken ct)
    {
        if (Guid.TryParse(wanted, out var id))
        {
            return await GetAsync($"{target.Path}/{id}", ct) ?? throw AdminActionException.NotFound($"Không tìm thấy {target.Noun} này nữa.");
        }

        // "lớp TOEIC 550": the noun is how people talk, not part of the name.
        var words = LeadingNoun().Replace(wanted.Trim(' ', '"', '“', '”', '\''), "");
        var matches = await SearchAsync(target, wanted, ct);
        if (matches.Count == 0 && words.Length > 0 && words != wanted)
        {
            wanted = words;
            matches = await SearchAsync(target, words, ct);
        }

        var exact = matches.Where(item => target.Keys.Any(key => string.Equals(item.Text(key), wanted, StringComparison.OrdinalIgnoreCase))).ToList();
        return One(exact.Count > 0 ? exact : matches, wanted, target.Noun, target.Label, item => item.Id());
    }

    private async Task<IReadOnlyList<JsonNode>> SearchAsync(Target target, string text, CancellationToken ct)
        => (await GetAsync($"{target.Path}?search={Uri.EscapeDataString(text)}{target.Filter}&page=1&pageSize={MaxCandidates}", ct)).Items();

    private static JsonNode Offered(
        IReadOnlyList<JsonNode> matches, string noun, bool isActive, Func<JsonNode, string> label, Func<JsonNode, string> id)
        => matches.Count switch
        {
            0 => throw AdminActionException.NothingToDo($"Hiện không có {noun} nào đang {(isActive ? "bật" : "tắt")}."),
            1 => matches[0],
            _ => throw new AmbiguousTargetException($"Chọn {noun}:",
                matches.Take(MaxCandidates).Select(item => new AdminActionCandidate(id(item), label(item))).ToList())
        };

    private static JsonNode One(
        IReadOnlyList<JsonNode> matches,
        string wanted,
        string noun,
        Func<JsonNode, string> label,
        Func<JsonNode, string> id)
        => matches.Count switch
        {
            0 => throw AdminActionException.NotFound($"Không tìm thấy {noun} nào khớp \"{wanted}\"."),
            1 => matches[0],
            _ => throw new AmbiguousTargetException($"Có nhiều {noun} khớp \"{wanted}\". Chọn một:",
                matches.Take(MaxCandidates).Select(item => new AdminActionCandidate(id(item), label(item))).ToList())
        };

    [GeneratedRegex(@"^(?:lớp học|lớp|khoá học|khóa học|khoá|khóa|giáo viên|thầy|cô|học viên|học sinh|bạn|em|anh|chị|tài khoản|tk|người dùng|đề thi|đề|bộ luyện tập|bộ đề|mã giảm giá|mã|phòng học|phòng|cơ sở|trung tâm)\s+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingNoun();

    private sealed record Target(string Parameter, string Noun, string Path, string Filter, string[] Keys, Func<JsonNode, string> Label);
}
