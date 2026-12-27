using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ToeicSpace.Identity.API.Assistant.Actions.Definitions;

/// <summary>Classes, their teacher, students and rooms.</summary>
internal static partial class ClassActions
{
    private const string Classes = "classroom/api/v1/classes";

    private static readonly AdminActionParameter Class = new("class", "tên hoặc mã lớp", Required: true);

    public static IEnumerable<AdminActionDefinition> All()
    {
        yield return new("class.create", "Tạo lớp", AdminActionTier.Light,
            "Tạo lớp mới ở trạng thái nháp, gán luôn giáo viên nếu có. Không cho mã thì hệ thống tự đặt.",
            [
                new("name", "tên lớp", Required: true),
                new("code", "mã lớp"),
                new("description", "mô tả"),
                new("startDate", "ngày khai giảng", Type: "date"),
                new("endDate", "ngày kết thúc", Type: "date"),
                new("maxStudents", "sĩ số tối đa, mặc định 30", Type: "integer"),
                new("teacher", "giáo viên phụ trách")
            ],
            "Tạo lớp TOEIC 650 tối, khai giảng 05/01/2027, kết thúc 05/04/2027, 25 học viên, cô Lan dạy")
        {
            Plan = CreateAsync
        };
        yield return new("class.update", "Sửa thông tin lớp", AdminActionTier.Light,
            "Sửa tên, mô tả, ngày học hoặc sĩ số tối đa của lớp.",
            [
                Class,
                new("name", "tên mới"),
                new("description", "mô tả mới"),
                new("startDate", "ngày khai giảng mới", Type: "date"),
                new("endDate", "ngày kết thúc mới", Type: "date"),
                new("maxStudents", "sĩ số tối đa mới", Type: "integer")
            ],
            "Tăng sĩ số lớp TOEIC 650 lên 35")
        {
            Plan = UpdateAsync
        };
        yield return Transition("class.activate", "Khai giảng lớp", AdminActionTier.Careful,
            "Đưa lớp nháp vào hoạt động. Lớp phải có giáo viên và đủ ngày bắt đầu, kết thúc.",
            "Khai giảng lớp TOEIC 650", "Active", ["Draft"], (HttpMethod.Patch, "status"), undo: null);
        yield return Transition("class.pause", "Tạm dừng lớp", AdminActionTier.Careful,
            "Tạm dừng lớp: không nhận bài mới, không xếp lịch. Tiếp tục lại được.",
            "Tạm dừng lớp TOEIC 650", "Paused", ["Active"], (HttpMethod.Post, "pause"), undo: "class.resume");
        yield return Transition("class.resume", "Tiếp tục lớp", AdminActionTier.Light,
            "Cho lớp đang tạm dừng hoạt động lại.",
            "Cho lớp TOEIC 650 học lại", "Active", ["Paused"], (HttpMethod.Post, "resume"), undo: "class.pause");
        yield return Transition("class.complete", "Kết thúc lớp", AdminActionTier.Careful,
            "Đánh dấu lớp đã học xong. Không quay lại được.",
            "Kết thúc lớp TOEIC 650", "Completed", ["Active", "Paused"], (HttpMethod.Patch, "status"), undo: null);
        yield return Transition("class.archive", "Lưu trữ lớp", AdminActionTier.Careful,
            "Cất lớp vào kho lưu trữ. Khôi phục lại được.",
            "Lưu trữ lớp TOEIC 550", "Archived", ["Draft", "Active", "Paused", "Completed"], (HttpMethod.Post, "archive"), undo: "class.restore");
        yield return Transition("class.restore", "Khôi phục lớp", AdminActionTier.Light,
            "Đưa lớp đã lưu trữ về trạng thái trước đó.",
            "Khôi phục lớp TOEIC 550", null, ["Archived"], (HttpMethod.Post, "restore"), undo: "class.archive");
        yield return new("class.assign_teacher", "Gán giáo viên", AdminActionTier.Careful,
            "Gán hoặc đổi giáo viên phụ trách lớp.",
            [Class, new("teacher", "tên hoặc email giáo viên", Required: true)],
            "Đổi giáo viên lớp TOEIC 650 sang cô Lan")
        {
            Plan = AssignTeacherAsync
        };
        yield return new("class.unassign_teacher", "Gỡ giáo viên", AdminActionTier.Careful,
            "Gỡ giáo viên đang phụ trách khỏi lớp.",
            [Class],
            "Gỡ giáo viên khỏi lớp TOEIC 650")
        {
            Plan = UnassignTeacherAsync
        };
        yield return new("class.enroll", "Thêm học viên vào lớp", AdminActionTier.Light,
            "Thêm một hoặc nhiều học viên (tối đa 50) vào lớp.",
            [Class, new("students", "tên hoặc email học viên, nhiều người thì cách nhau bằng dấu phẩy", Required: true, Multiple: true)],
            "Thêm an@example.com, binh@example.com vào lớp TOEIC 650")
        {
            Plan = EnrollAsync
        };
        yield return new("class.withdraw", "Rút học viên khỏi lớp", AdminActionTier.Careful,
            "Rút một học viên khỏi lớp. Thêm lại được.",
            [Class, new("student", "tên hoặc email học viên", Required: true)],
            "Rút Nguyễn Văn A khỏi lớp TOEIC 650")
        {
            Plan = WithdrawAsync
        };
        yield return new("class.delete", "Xoá lớp", AdminActionTier.OnPage,
            "Xoá lớp: làm trên trang vòng đời lớp học.",
            [Class],
            "Xoá lớp TOEIC 550")
        {
            Redirect = async (context, ct) =>
            {
                var owner = await context.ClassAsync(ct);
                return new AdminActionRedirect($"/admin/classes/list/{owner.Id()}", $"Xoá lớp: {owner.Text("name")}");
            }
        };
        yield return new("center.create", "Thêm cơ sở", AdminActionTier.Light,
            "Thêm một cơ sở đào tạo.",
            [new("name", "tên cơ sở", Required: true), new("address", "địa chỉ", Required: true)],
            "Thêm cơ sở Thủ Đức, địa chỉ 1 Võ Văn Ngân")
        {
            Plan = CreateCenterAsync
        };
        yield return new("room.create", "Thêm phòng học", AdminActionTier.Light,
            "Thêm phòng học vào một cơ sở.",
            [new("center", "tên cơ sở", Required: true), new("name", "tên phòng", Required: true), new("capacity", "số chỗ", Required: true, Type: "integer")],
            "Thêm phòng A101 30 chỗ ở cơ sở Thủ Đức")
        {
            Plan = CreateRoomAsync
        };
    }

    private static string Page(JsonNode owner) => $"/admin/classes/list/{owner.Id()}";

    private static AdminActionDefinition Transition(
        string name, string title, AdminActionTier tier, string description, string example,
        string? target, string[] from, (HttpMethod Method, string Path) call, string? undo)
        => new(name, title, tier, description, [Class], example)
        {
            Plan = async (context, ct) =>
            {
                var owner = await context.ClassAsync(ct);
                var status = owner.Text("status");
                if (!from.Contains(status))
                {
                    throw AdminActionException.NothingToDo(
                        $"Lớp {owner.Text("name")} đang \"{AdminActionText.Label(status)}\", chỉ làm được khi lớp ở trạng thái " +
                        $"{string.Join(" hoặc ", from.Select(item => $"\"{AdminActionText.Label(item)}\""))}.");
                }

                var next = target ?? owner.Text("archivedFromStatus") ?? "Draft";
                return new AdminActionPlan(
                    $"{title}: {owner.Text("name")}",
                    new AdminApiRequest(call.Method, $"{Classes}/{owner.Id()}/{call.Path}",
                        call.Path == "status" ? new JsonObject { ["status"] = target } : null),
                    [new(owner.Text("name")!, owner.Id(), "Trạng thái", AdminActionText.Label(status), AdminActionText.Label(next))])
                {
                    Undo = undo is null ? null : new(undo, new JsonObject { ["class"] = owner.Id() }),
                    Page = Page(owner)
                };
            }
        };

    private static async Task<AdminActionPlan> CreateAsync(AdminActionContext context, CancellationToken ct)
    {
        var arguments = context.Arguments;
        var name = arguments.RequiredText("name");
        var code = arguments.Text("code") ?? NewCode(name);
        arguments.Pin("code", code);
        var start = arguments.Date("startDate");
        var end = arguments.Date("endDate");
        RequireOrder(start, end);
        var size = arguments.Integer("maxStudents", 1, 1000) ?? 30;
        var teacher = arguments.Text("teacher") is null ? null : await context.UserAsync("teacher", ct, "Teacher");

        var changes = new List<AdminActionChange>
        {
            new(name, null, "Mã lớp", null, code),
            new(name, null, "Sĩ số tối đa", null, size.ToString()),
        };
        if (start is { } from)
        {
            changes.Add(new(name, null, "Khai giảng", null, AdminActionText.Date(from)));
        }

        if (end is { } to)
        {
            changes.Add(new(name, null, "Kết thúc", null, AdminActionText.Date(to)));
        }

        if (teacher is not null)
        {
            changes.Add(new(name, null, "Giáo viên", null, AdminActionContext.UserLabel(teacher)));
        }

        return new AdminActionPlan(
            $"Tạo lớp {name}",
            new AdminApiRequest(HttpMethod.Post, Classes, new JsonObject
            {
                ["code"] = code,
                ["name"] = name,
                ["description"] = arguments.Text("description"),
                ["startDate"] = start is { } s ? AdminActionText.Iso(s) : null,
                ["endDate"] = end is { } e ? AdminActionText.Iso(e) : null,
                ["maxStudents"] = size
            }),
            changes)
        {
            FollowUp = teacher is null
                ? null
                : created => new AdminApiRequest(HttpMethod.Put, $"{Classes}/{created!["class"].Id()}/teacher",
                    new JsonObject { ["teacherId"] = teacher.Id() }),
            Page = "/admin/classes/list"
        };
    }

    private static async Task<AdminActionPlan> UpdateAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var arguments = context.Arguments;
        var entity = owner.Text("name")!;
        var body = new JsonObject();
        var undo = new JsonObject { ["class"] = owner.Id() };
        var changes = new List<AdminActionChange>();

        void Set(string field, string label, string? value, JsonNode? json, Func<string, string>? show = null)
        {
            var before = owner.Text(field);
            if (value is null || value == before)
            {
                return;
            }

            body[field] = json;
            changes.Add(new(entity, owner.Id(), label, before is null ? null : show?.Invoke(before) ?? before, show?.Invoke(value) ?? value));
            if (before is not null)
            {
                undo[field] = before;
            }
        }

        static string ShowDate(string iso) => AdminActionText.Date(DateOnly.ParseExact(iso, "yyyy-MM-dd"));

        var start = arguments.Date("startDate") is { } from ? AdminActionText.Iso(from) : null;
        var end = arguments.Date("endDate") is { } to ? AdminActionText.Iso(to) : null;
        var size = arguments.Integer("maxStudents", 1, 1000);
        Set("name", "Tên lớp", arguments.Text("name"), arguments.Text("name"));
        Set("description", "Mô tả", arguments.Text("description"), arguments.Text("description"));
        Set("startDate", "Khai giảng", start, start, ShowDate);
        Set("endDate", "Kết thúc", end, end, ShowDate);
        Set("maxStudents", "Sĩ số tối đa", size?.ToString(), size);
        if (changes.Count == 0)
        {
            throw AdminActionException.NothingToDo("Chưa có thông tin nào thay đổi. Cho biết tên, ngày học hoặc sĩ số mới.");
        }

        return new AdminActionPlan($"Sửa thông tin lớp {entity}", new AdminApiRequest(HttpMethod.Patch, $"{Classes}/{owner.Id()}", body), changes)
        {
            // A value that was empty cannot be cleared through this action.
            Undo = undo.Count == changes.Count + 1 ? new("class.update", undo) : null,
            Page = Page(owner)
        };
    }

    private static async Task<AdminActionPlan> AssignTeacherAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var teacher = await context.UserAsync("teacher", ct, "Teacher");
        var current = owner.Text("teacherId");
        if (current == teacher.Id())
        {
            throw AdminActionException.NothingToDo($"{teacher.Text("fullName")} đang phụ trách lớp này rồi.");
        }

        return new AdminActionPlan(
            $"Gán {teacher.Text("fullName")} phụ trách lớp {owner.Text("name")}",
            new AdminApiRequest(HttpMethod.Put, $"{Classes}/{owner.Id()}/teacher", new JsonObject { ["teacherId"] = teacher.Id() }),
            [new(owner.Text("name")!, owner.Id(), "Giáo viên", await context.TeacherNameAsync(owner, ct), AdminActionContext.UserLabel(teacher))])
        {
            Undo = current is null
                ? new("class.unassign_teacher", new JsonObject { ["class"] = owner.Id() })
                : new("class.assign_teacher", new JsonObject { ["class"] = owner.Id(), ["teacher"] = current }),
            Page = Page(owner)
        };
    }

    private static async Task<AdminActionPlan> UnassignTeacherAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var current = owner.Text("teacherId") ?? throw AdminActionException.NothingToDo($"Lớp {owner.Text("name")} chưa có giáo viên.");
        return new AdminActionPlan(
            $"Gỡ giáo viên khỏi lớp {owner.Text("name")}",
            new AdminApiRequest(HttpMethod.Delete, $"{Classes}/{owner.Id()}/teacher"),
            [new(owner.Text("name")!, owner.Id(), "Giáo viên", await context.TeacherNameAsync(owner, ct), null)])
        {
            Undo = new("class.assign_teacher", new JsonObject { ["class"] = owner.Id(), ["teacher"] = current }),
            Page = Page(owner)
        };
    }

    private static async Task<AdminActionPlan> EnrollAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var students = await context.StudentsAsync("students", ct);
        var roster = await context.GetAsync($"{Classes}/{owner.Id()}/enrollments?status=Active&page=1&pageSize=1", ct);
        var enrolled = new HashSet<string>();
        foreach (var student in students)
        {
            if ((await ActiveEnrollmentAsync(context, owner, student, ct)) is not null)
            {
                enrolled.Add(student.Id());
            }
        }

        var added = students.Where(student => !enrolled.Contains(student.Id())).ToList();
        if (added.Count == 0)
        {
            throw AdminActionException.NothingToDo($"{(students.Count == 1 ? "Học viên này" : "Các học viên này")} đã ở trong lớp {owner.Text("name")}.");
        }

        var size = roster.Count("totalCount");
        var limit = owner.Count("maxStudents");
        if (size + added.Count > limit)
        {
            throw new AdminActionException(StatusCodes.Status409Conflict, "class_full", limit <= 0
                ? $"Lớp {owner.Text("name")} chưa đặt sĩ số tối đa nên chưa thêm được ai. Đặt sĩ số cho lớp trước."
                : $"Lớp {owner.Text("name")} còn {Math.Max(0, limit - size)} chỗ, không đủ cho {added.Count} học viên. Tăng sĩ số tối đa trước.");
        }

        return new AdminActionPlan(
            $"Thêm {added.Count} học viên vào lớp {owner.Text("name")}" + (enrolled.Count > 0 ? $" (bỏ qua {enrolled.Count} người đã ở trong lớp)" : ""),
            new AdminApiRequest(HttpMethod.Post, $"{Classes}/{owner.Id()}/enrollments/bulk",
                new JsonObject { ["studentIds"] = new JsonArray([.. added.Select(student => (JsonNode)student.Id())]) }),
            [.. added.Select(student => new AdminActionChange(AdminActionContext.UserLabel(student), student.Id(), "Lớp", null, owner.Text("name")))])
        {
            Affected = added.Count,
            Undo = added.Count == 1
                ? new("class.withdraw", new JsonObject { ["class"] = owner.Id(), ["student"] = added[0].Id() })
                : null,
            Page = Page(owner)
        };
    }

    private static async Task<AdminActionPlan> WithdrawAsync(AdminActionContext context, CancellationToken ct)
    {
        var owner = await context.ClassAsync(ct);
        var student = await context.UserAsync("student", ct, "User");
        var enrollment = await ActiveEnrollmentAsync(context, owner, student, ct)
            ?? throw AdminActionException.NothingToDo($"{student.Text("fullName")} không ở trong lớp {owner.Text("name")}.");
        return new AdminActionPlan(
            $"Rút {student.Text("fullName")} khỏi lớp {owner.Text("name")}",
            new AdminApiRequest(HttpMethod.Post, $"{Classes}/{owner.Id()}/enrollments/{enrollment.Id()}/withdraw"),
            [new(AdminActionContext.UserLabel(student), student.Id(), "Lớp", owner.Text("name"), null)])
        {
            Undo = new("class.enroll", new JsonObject { ["class"] = owner.Id(), ["students"] = student.Id() }),
            Page = Page(owner)
        };
    }

    private static async Task<JsonNode?> ActiveEnrollmentAsync(AdminActionContext context, JsonNode owner, JsonNode student, CancellationToken ct)
        => (await context.GetAsync(
            $"{Classes}/{owner.Id()}/enrollments?status=Active&studentId={student.Id()}&page=1&pageSize=1", ct)).Items().FirstOrDefault();

    private static Task<AdminActionPlan> CreateCenterAsync(AdminActionContext context, CancellationToken ct)
    {
        var name = context.Arguments.RequiredText("name");
        var address = context.Arguments.RequiredText("address");
        return Task.FromResult(new AdminActionPlan(
            $"Thêm cơ sở {name}",
            new AdminApiRequest(HttpMethod.Post, "classroom/api/v1/centers", new JsonObject { ["name"] = name, ["address"] = address }),
            [new(name, null, "Địa chỉ", null, address)])
        {
            Page = "/admin/classes/facilities"
        });
    }

    private static async Task<AdminActionPlan> CreateRoomAsync(AdminActionContext context, CancellationToken ct)
    {
        var center = await context.CenterAsync(ct);
        var name = context.Arguments.RequiredText("name");
        var capacity = context.Arguments.Integer("capacity", 1, 1000) ?? throw AdminActionException.Invalid("Còn thiếu số chỗ.");
        return new AdminActionPlan(
            $"Thêm phòng {name} ở {center.Text("name")}",
            new AdminApiRequest(HttpMethod.Post, "classroom/api/v1/rooms",
                new JsonObject { ["centerId"] = center.Id(), ["name"] = name, ["capacity"] = capacity }),
            [new(name, null, "Cơ sở", null, center.Text("name")), new(name, null, "Số chỗ", null, capacity.ToString())])
        {
            Page = "/admin/classes/facilities"
        };
    }

    internal static void RequireOrder(DateOnly? start, DateOnly? end)
    {
        if (start > end)
        {
            throw AdminActionException.Invalid("Ngày kết thúc phải sau ngày bắt đầu.");
        }
    }

    /// <summary>"TOEIC 650 tối" → "TOEIC650TOI-7F3A".</summary>
    private static string NewCode(string name)
    {
        var plain = AdminActionText.WithoutAccents(name).ToUpperInvariant();
        var letters = NotCode().Replace(plain, "");
        return $"{(letters.Length == 0 ? "LOP" : letters[..Math.Min(20, letters.Length)])}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
    }

    [GeneratedRegex("[^A-Z0-9]")]
    private static partial Regex NotCode();
}
