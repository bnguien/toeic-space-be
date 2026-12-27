using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions.Definitions;

/// <summary>Tests and practice sets. Writing questions stays in the question bank.</summary>
internal static class ExamActions
{
    private static readonly AdminActionParameter Test = new("test", "tên hoặc mã đề thi", Required: true);
    private static readonly AdminActionParameter PracticeSet = new("practiceSet", "tên hoặc mã bộ luyện tập", Required: true);

    public static IEnumerable<AdminActionDefinition> All()
    {
        yield return Status("test.publish", "Xuất bản đề thi", "Mở đề cho học viên làm. Đề phải đủ 200 câu đúng cấu trúc.",
            "Xuất bản đề ETS 2026 Test 1", Test, "Active", (context, ct) => context.TestAsync(ct), "tests", "/admin/exams/list");
        yield return Status("test.archive", "Ẩn đề thi", "Ẩn đề khỏi học viên. Xuất bản lại được.",
            "Ẩn đề ETS 2026 Test 1", Test, "Archived", (context, ct) => context.TestAsync(ct), "tests", "/admin/exams/list");
        yield return Status("practice_set.publish", "Xuất bản bộ luyện tập", "Mở bộ luyện tập cho học viên.",
            "Xuất bản bộ Part 5 cơ bản", PracticeSet, "Active", (context, ct) => context.PracticeSetAsync(ct), "practice-sets", "/admin/exams");
        yield return Status("practice_set.archive", "Ẩn bộ luyện tập", "Ẩn bộ luyện tập khỏi học viên. Xuất bản lại được.",
            "Ẩn bộ Part 5 cơ bản", PracticeSet, "Archived", (context, ct) => context.PracticeSetAsync(ct), "practice-sets", "/admin/exams");
        yield return new("question.edit", "Soạn hoặc sửa câu hỏi", AdminActionTier.OnPage,
            "Tạo đề, thêm hoặc sửa câu hỏi, đoạn văn: làm trên trang ngân hàng đề.",
            [], "Thêm câu hỏi Part 5")
        {
            Redirect = (_, _) => Task.FromResult(new AdminActionRedirect("/admin/exams/list", "Ngân hàng đề"))
        };
    }

    private static AdminActionDefinition Status(string name, string title, string description, string example,
        AdminActionParameter parameter, string target, Func<AdminActionContext, CancellationToken, Task<JsonNode>> find,
        string resource, string page)
        => new(name, title, AdminActionTier.Careful, description, [parameter], example)
        {
            Plan = async (context, ct) =>
            {
                var item = await find(context, ct);
                var status = item.Text("status");
                var label = item.Text("title")!;
                if (status == target)
                {
                    throw AdminActionException.NothingToDo($"{label} đang ở trạng thái \"{ShowStatus(status)}\" rồi.");
                }

                var inverse = name.EndsWith(".publish", StringComparison.Ordinal)
                    ? name.Replace(".publish", ".archive", StringComparison.Ordinal)
                    : name.Replace(".archive", ".publish", StringComparison.Ordinal);
                return new AdminActionPlan(
                    $"{title}: {label}",
                    new AdminApiRequest(HttpMethod.Patch, $"assessment/api/v1/{resource}/{item.Id()}/status", new JsonObject { ["status"] = target }),
                    [new(label, item.Id(), "Trạng thái", ShowStatus(status), ShowStatus(target))])
                {
                    Undo = status == "Draft" ? null : new(inverse, new JsonObject { [parameter.Name] = item.Id() }),
                    Page = page
                };
            }
        };

    private static string ShowStatus(string? status) => status == "Active" ? "Đã xuất bản" : AdminActionText.Label(status);
}
