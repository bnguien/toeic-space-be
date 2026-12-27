using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions.Definitions;

/// <summary>Accounts. Creating, deleting, changing a role and reviewing teacher applications stay on their own pages.</summary>
internal static class AccountActions
{
    private const string Users = "identity/api/v1/admin/users";

    private static readonly AdminActionParameter User = new("user", "tên, email hoặc mã tài khoản", Required: true);

    public static IEnumerable<AdminActionDefinition> All()
    {
        yield return new("user.suspend", "Khoá tài khoản", AdminActionTier.Careful,
            "Khoá (khoá lại) một tài khoản học viên hoặc giáo viên và đăng xuất mọi thiết bị của người đó. Mở lại được.",
            [User, new("reason", "lý do, lưu vào nhật ký", Required: true)],
            "Khoá tài khoản Nguyễn Văn A vì chia sẻ tài khoản")
        {
            Plan = (context, ct) => ChangeStatusAsync(context, "Suspended", ct)
        };
        yield return new("user.activate", "Mở khoá tài khoản", AdminActionTier.Careful,
            "Mở lại một tài khoản đang bị khoá. Chỉ khi người hỏi nói mở.",
            [User, new("reason", "lý do, lưu vào nhật ký")],
            "Mở khoá tài khoản Nguyễn Văn A")
        {
            Plan = (context, ct) => ChangeStatusAsync(context, "Active", ct)
        };
        yield return new("user.sign_out", "Đăng xuất mọi thiết bị", AdminActionTier.Careful,
            "Kết thúc mọi phiên đăng nhập của một tài khoản. Người đó đăng nhập lại được bình thường.",
            [User],
            "Đăng xuất mọi thiết bị của Nguyễn Văn A")
        {
            Plan = SignOutAsync
        };
        yield return new("user.update_profile", "Sửa tên hoặc số điện thoại", AdminActionTier.Light,
            "Sửa họ tên hoặc số điện thoại của một tài khoản.",
            [User, new("fullName", "họ tên mới"), new("phone", "số điện thoại mới")],
            "Đổi tên tài khoản a@example.com thành Nguyễn Văn An")
        {
            Plan = UpdateProfileAsync
        };
        yield return new("user.create", "Tạo tài khoản", AdminActionTier.OnPage,
            "Tạo tài khoản mới. Mật khẩu tạm chỉ hiện một lần nên phải làm trên trang.",
            [new("role", "vai trò", Enum: ["User", "Teacher", "Admin"])],
            "Tạo tài khoản giáo viên mới")
        {
            Redirect = (context, _) => Task.FromResult(new AdminActionRedirect(ListPage(context.Arguments.Text("role")), "Tạo tài khoản"))
        };
        yield return new("user.find", "Tìm tài khoản", AdminActionTier.OnPage,
            "Tìm một học viên hoặc giáo viên theo tên, email: mở danh sách đã lọc sẵn.",
            [new("name", "tên hoặc email cần tìm", Required: true), new("role", "vai trò", Enum: ["User", "Teacher", "Admin"])],
            "Tìm học viên tên Linh")
        {
            Redirect = (context, _) => Task.FromResult(new AdminActionRedirect(
                $"{ListPage(context.Arguments.Text("role"))}?search={Uri.EscapeDataString(context.Arguments.RequiredText("name"))}",
                "Kết quả tìm"))
        };
        yield return new("user.change_role", "Đổi vai trò", AdminActionTier.OnPage,
            "Đổi vai trò của một tài khoản (cho làm giáo viên, làm học viên, làm quản trị): làm trên trang chi tiết tài khoản.",
            [User],
            "Cho Nguyễn Văn A làm giáo viên")
        {
            Redirect = (context, ct) => UserPageAsync(context, "Đổi vai trò", ct)
        };
        yield return new("user.delete", "Xoá tài khoản", AdminActionTier.OnPage,
            "Xoá một tài khoản: làm trên trang chi tiết tài khoản.",
            [User],
            "Xoá tài khoản Nguyễn Văn A")
        {
            Redirect = (context, ct) => UserPageAsync(context, "Xoá tài khoản", ct)
        };
        yield return new("teacher_application.review", "Duyệt hồ sơ giáo viên", AdminActionTier.OnPage,
            "Duyệt hoặc từ chối hồ sơ người ta đã nộp để xin làm giáo viên. Trợ lý không đọc được hồ sơ, chỉ mở trang duyệt.",
            [],
            "Duyệt hồ sơ giáo viên")
        {
            Redirect = (_, _) => Task.FromResult(new AdminActionRedirect("/admin/teachers/approval", "Duyệt giáo viên"))
        };
        yield return new("settings.update", "Cài đặt hệ thống", AdminActionTier.OnPage,
            "Bật tắt đăng ký tài khoản, nhận hồ sơ giáo viên: làm trên trang cài đặt.",
            [],
            "Tắt đăng ký tài khoản mới")
        {
            Redirect = (_, _) => Task.FromResult(new AdminActionRedirect("/admin/system/config", "Cài đặt hệ thống"))
        };
    }

    private static async Task<AdminActionPlan> ChangeStatusAsync(AdminActionContext context, string target, CancellationToken ct)
    {
        var user = await context.UserAsync("user", ct);
        var name = user.Text("fullName");
        var current = user.Text("status");
        if (user.Text("role") == "Admin")
        {
            throw new AdminActionException(StatusCodes.Status403Forbidden, "action_forbidden",
                "Tài khoản quản trị chỉ khoá hoặc mở được trên trang Quản trị viên.");
        }

        if (current == target)
        {
            throw AdminActionException.NothingToDo($"Tài khoản {name} đã ở trạng thái \"{AdminActionText.Label(target)}\".");
        }

        if (current == "Inactive")
        {
            throw AdminActionException.NothingToDo($"Tài khoản {name} chưa xác thực email nên chưa khoá hay mở được.");
        }

        var suspend = target == "Suspended";
        return new AdminActionPlan(
            $"{(suspend ? "Khoá" : "Mở khoá")} tài khoản {name}",
            new AdminApiRequest(HttpMethod.Put, $"{Users}/{user.Id()}/status",
                new JsonObject { ["status"] = target, ["reason"] = context.Arguments.Text("reason") }),
            [
                new(AdminActionContext.UserLabel(user), user.Id(), "Trạng thái", AdminActionText.Label(current), AdminActionText.Label(target)),
                .. context.ReasonChange(AdminActionContext.UserLabel(user), user.Id())
            ])
        {
            Undo = new(suspend ? "user.activate" : "user.suspend", new JsonObject { ["user"] = user.Id(), ["reason"] = "Hoàn tác" }),
            Page = $"/admin/users/{user.Id()}"
        };
    }

    private static async Task<AdminActionPlan> SignOutAsync(AdminActionContext context, CancellationToken ct)
    {
        var user = await context.UserAsync("user", ct);
        return new AdminActionPlan(
            $"Đăng xuất mọi thiết bị của {user.Text("fullName")}",
            new AdminApiRequest(HttpMethod.Post, $"{Users}/{user.Id()}/sessions/revoke"),
            [new(AdminActionContext.UserLabel(user), user.Id(), "Phiên đăng nhập", "Đang mở", "Kết thúc")])
        {
            Page = $"/admin/users/{user.Id()}"
        };
    }

    private static async Task<AdminActionPlan> UpdateProfileAsync(AdminActionContext context, CancellationToken ct)
    {
        var user = await context.UserAsync("user", ct);
        var entity = AdminActionContext.UserLabel(user);
        var fullName = context.Arguments.Text("fullName") ?? user.Text("fullName");
        var phone = context.Arguments.Text("phone") ?? user.Text("phone");
        var changes = new List<AdminActionChange>();
        if (fullName != user.Text("fullName"))
        {
            changes.Add(new(entity, user.Id(), "Họ tên", user.Text("fullName"), fullName));
        }

        if (phone != user.Text("phone"))
        {
            changes.Add(new(entity, user.Id(), "Số điện thoại", user.Text("phone"), phone));
        }

        if (changes.Count == 0)
        {
            throw AdminActionException.NothingToDo("Chưa có thông tin nào thay đổi. Cho biết họ tên hoặc số điện thoại mới.");
        }

        return new AdminActionPlan(
            $"Sửa thông tin của {user.Text("fullName")}",
            new AdminApiRequest(HttpMethod.Put, $"{Users}/{user.Id()}", new JsonObject { ["fullName"] = fullName, ["phone"] = phone }),
            changes)
        {
            Page = $"/admin/users/{user.Id()}"
        };
    }

    private static async Task<AdminActionRedirect> UserPageAsync(AdminActionContext context, string title, CancellationToken ct)
    {
        var user = await context.UserAsync("user", ct);
        return new AdminActionRedirect($"/admin/users/{user.Id()}", $"{title}: {user.Text("fullName")}");
    }

    private static string ListPage(string? role) => role?.ToUpperInvariant() switch
    {
        "TEACHER" => "/admin/teachers/list",
        "ADMIN" => "/admin/system/admins",
        _ => "/admin/students/list"
    };
}
