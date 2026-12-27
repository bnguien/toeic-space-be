using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ToeicSpace.Identity.API.Assistant.Actions;
using ToeicSpace.Identity.Application.UnitTests.Support;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Enums;

namespace ToeicSpace.Identity.Application.UnitTests.Assistant;

/// <summary>
/// The assistant prepares, the admin confirms: previews never write, a preview runs once, only for its admin and only
/// while the data is what that admin saw.
/// </summary>
public sealed class AdminActionTests
{
    private const string Execute = "/api/v1/admin/assistant/actions/execute";
    internal static readonly string ClassId = Guid.NewGuid().ToString();
    private static readonly string TeacherId = Guid.NewGuid().ToString();
    private static readonly string StudentId = Guid.NewGuid().ToString();

    [Fact]
    public async Task Preview_reads_only_and_the_confirmed_action_runs_with_the_admins_own_token()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Active");

        var preview = await world.PreviewAsync("class.pause", new { @class = "TOEIC 650" });

        preview.GetProperty("summary").GetString().Should().Be("Tạm dừng lớp: TOEIC 650");
        preview.GetProperty("tier").GetInt32().Should().Be(2);
        preview.GetProperty("autoAllowed").GetBoolean().Should().BeFalse();
        var change = preview.GetProperty("changes")[0];
        change.GetProperty("before").GetString().Should().Be("Đang hoạt động");
        change.GetProperty("after").GetString().Should().Be("Tạm dừng");
        world.Gateway.Writes.Should().BeEmpty();
        world.Gateway.Tokens.Should().OnlyContain(token => token == world.AgentToken);

        world.Gateway.Tokens.Clear();
        var response = await world.ExecuteAsync(preview.GetProperty("previewToken").GetString()!);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        world.Gateway.Writes.Should().Equal($"POST /classroom/api/v1/classes/{ClassId}/pause ");
        world.Gateway.Tokens.Should().OnlyContain(token => token == world.AdminToken);
    }

    [Fact]
    public async Task A_preview_runs_once()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Active");
        var token = await world.TokenAsync("class.pause", new { @class = ClassId });

        (await world.ExecuteAsync(token)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await world.ExecuteAsync(token)).StatusCode.Should().Be(HttpStatusCode.Gone);

        world.Gateway.Writes.Should().ContainSingle();
    }

    [Fact]
    public async Task Changed_data_needs_a_new_preview()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Active");
        var token = await world.TokenAsync("class.archive", new { @class = ClassId });

        world.Gateway.Class("Completed");
        var response = await world.ExecuteAsync(token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("preview_stale");
        world.Gateway.Writes.Should().BeEmpty();
    }

    [Fact]
    public async Task Another_admin_and_the_assistant_itself_cannot_execute()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Active");
        var token = await world.TokenAsync("class.pause", new { @class = ClassId });
        var other = await world.Context.AddUserAsync("other-admin@example.org", UserRole.Admin);

        (await world.ExecuteAsync(token, world.TokenOf(other))).StatusCode.Should().Be(HttpStatusCode.Gone);
        (await world.ExecuteAsync(token, world.AgentToken)).StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);

        world.Gateway.Writes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(UserRole.User)]
    [InlineData(UserRole.Teacher)]
    public async Task Only_admins_see_or_prepare_actions(UserRole role)
    {
        await using var world = await World.CreateAsync();
        var user = world.TokenOf(await world.Context.AddUserAsync("someone@example.org", role));

        (await world.GetAsync("/api/v1/agent/actions/catalog", user)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await world.GetAsync("/api/v1/agent/actions/preview?action=class.pause", user)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await world.ExecuteAsync("tsp_x", user)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Several_matches_become_a_choice_with_masked_emails()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.On("/identity/api/v1/admin/users", new
        {
            items = new[]
            {
                new { id = Guid.NewGuid(), fullName = "Nguyễn Văn An", email = "an.nguyen@example.org", status = "Active", role = "User" },
                new { id = Guid.NewGuid(), fullName = "Nguyễn Văn Ân", email = "an.nv@example.org", status = "Active", role = "User" }
            }
        });

        var preview = await world.PreviewAsync("user.suspend", new { user = "Nguyễn Văn", reason = "thử" });

        preview.GetProperty("candidates").GetArrayLength().Should().Be(2);
        preview.GetProperty("candidates")[0].GetProperty("label").GetString().Should().Be("Nguyễn Văn An · an***@example.org");
        preview.TryGetProperty("previewToken", out _).Should().BeFalse();
    }

    [Fact]
    public async Task An_admin_account_cannot_be_suspended_through_the_assistant()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.On("/identity/api/v1/admin/users",
            new { items = new[] { new { id = Guid.NewGuid(), fullName = "Sếp", email = "boss@example.org", status = "Active", role = "Admin" } } });

        var response = await world.PreviewResponseAsync("user.suspend", new { user = "Sếp", reason = "thử" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Sensitive_work_is_only_a_link()
    {
        await using var world = await World.CreateAsync();

        var preview = await world.PreviewAsync("teacher_application.review", new { });

        preview.GetProperty("tier").GetInt32().Should().Be(3);
        preview.GetProperty("redirect").GetProperty("path").GetString().Should().Be("/admin/teachers/approval");
        preview.TryGetProperty("previewToken", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Creating_a_class_with_a_teacher_assigns_the_teacher_to_the_new_class()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.On("/identity/api/v1/admin/users",
            new { items = new[] { new { id = TeacherId, fullName = "Lan", email = "lan@example.org", status = "Active", role = "Teacher" } } });
        world.Gateway.On($"/identity/api/v1/admin/users/{TeacherId}", new { id = TeacherId, fullName = "Lan", email = "lan@example.org", status = "Active", role = "Teacher" });
        world.Gateway.On("/classroom/api/v1/classes", new { @class = new { id = ClassId } });

        var token = await world.TokenAsync("class.create", new { name = "TOEIC 650 tối", teacher = "cô Lan", startDate = "05/01/2027", endDate = "05/04/2027" });
        (await world.ExecuteAsync(token)).StatusCode.Should().Be(HttpStatusCode.OK);

        world.Gateway.Writes.Should().HaveCount(2);
        world.Gateway.Writes[0].Should().StartWith("POST /classroom/api/v1/classes ").And.Contain("\"startDate\":\"2027-01-05\"").And.Contain("\"code\":\"TOEIC650TOI-");
        world.Gateway.Writes[1].Should().Be($$"""PUT /classroom/api/v1/classes/{{ClassId}}/teacher {"teacherId":"{{TeacherId}}"}""");
    }

    [Fact]
    public async Task Undo_is_a_ready_preview_of_the_opposite_action()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Active");
        world.Gateway.OnWrite = path => world.Gateway.Class(path.EndsWith("/pause", StringComparison.Ordinal) ? "Paused" : "Active");
        var done = await (await world.ExecuteAsync(await world.TokenAsync("class.pause", new { @class = ClassId }))).Content.ReadFromJsonAsync<JsonElement>();

        (await world.ExecuteAsync(done.GetProperty("undoToken").GetString()!)).StatusCode.Should().Be(HttpStatusCode.OK);

        world.Gateway.Writes.Should().Equal($"POST /classroom/api/v1/classes/{ClassId}/pause ", $"POST /classroom/api/v1/classes/{ClassId}/resume ");
    }

    [Fact]
    public async Task A_bulk_answer_with_failed_rows_is_reported()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Active");
        world.Gateway.On($"/identity/api/v1/admin/users/{StudentId}", new { id = StudentId, fullName = "An", email = "an@example.org", status = "Active", role = "User" });
        world.Gateway.On($"/classroom/api/v1/classes/{ClassId}/enrollments", new { items = Array.Empty<object>(), totalCount = 3 });
        world.Gateway.On($"/classroom/api/v1/classes/{ClassId}/enrollments/bulk",
            new { totalCount = 1, enrolledCount = 0, failedCount = 1, items = new[] { new { message = "Trùng lịch học" } } });

        var token = await world.TokenAsync("class.enroll", new { @class = ClassId, students = StudentId });
        var result = await (await world.ExecuteAsync(token)).Content.ReadFromJsonAsync<JsonElement>();

        result.GetProperty("warning").GetString().Should().Contain("1 trên 1").And.Contain("Trùng lịch học");
    }

    [Fact]
    public async Task The_services_refusal_reaches_the_admin()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.Class("Draft");
        var token = await world.TokenAsync("class.activate", new { @class = ClassId });
        world.Gateway.RefuseWrites = (HttpStatusCode.Conflict, """{"detail":"Activation requires a current teacher.","code":"teacher_required"}""");

        var response = await world.ExecuteAsync(token);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString().Should().Contain("Activation requires a current teacher.");
    }

    [Fact]
    public async Task The_catalog_describes_every_action()
    {
        await using var world = await World.CreateAsync();

        var catalog = await (await world.GetAsync("/api/v1/agent/actions/catalog", world.AgentToken)).Content.ReadFromJsonAsync<JsonElement>();

        catalog.GetProperty("actions").GetArrayLength().Should().Be(AdminActionCatalog.All.Count);
        AdminActionCatalog.All.Values.Should().OnlyContain(action =>
            (action.Tier == AdminActionTier.OnPage ? action.Redirect != null && action.Plan == null : action.Plan != null && action.Redirect == null)
            && action.Description.Length > 0 && action.Example.Length > 0);
    }

    [Fact]
    public async Task The_site_map_lists_the_pages_the_assistant_may_link_to()
    {
        await using var world = await World.CreateAsync();

        using var body = JsonDocument.Parse(await (await world.GetAsync("/api/v1/agent/site-map", world.AgentToken)).Content.ReadAsStringAsync());

        body.RootElement.GetProperty("baseUrl").GetString().Should().Be("https://site.test");
        body.RootElement.GetProperty("pages").EnumerateArray()
            .Select(page => page.GetProperty("path").GetString())
            .Should().Contain(["/admin/classes/list/{id}", "/admin/teachers/approval"])
            .And.OnlyContain(path => path!.StartsWith("/admin"));
    }

    [Fact]
    public async Task Coupons_are_sent_in_utc_with_the_discount_the_admin_read()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.On("/payment/api/v1/admin/coupons", new { items = Array.Empty<object>() });

        var preview = await world.PreviewAsync("coupon.create", new { code = "tet2099", percent = 15, maxDiscount = "200k", startDate = "01/02/2099", endDate = "15/02/2099", usageLimit = 100 });
        await world.ExecuteAsync(preview.GetProperty("previewToken").GetString()!);

        preview.GetProperty("summary").GetString().Should().Be("Tạo mã TET2099 giảm 15%, tối đa 200.000đ");
        var body = JsonNode.Parse(world.Gateway.Writes.Single().Split(' ', 3)[2])!;
        body["code"]!.ToString().Should().Be("TET2099");
        body["discountType"]!.ToString().Should().Be("Percentage");
        body["maximumDiscountAmount"]!.GetValue<decimal>().Should().Be(200_000);
        body["startAt"]!.ToString().Should().Be("2099-01-31T17:00:00Z");
        body["expiresAt"]!.ToString().Should().Be("2099-02-15T16:59:59Z");
    }

    [Fact]
    public async Task Switching_off_a_coupon_without_naming_it_offers_the_ones_that_are_on()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.On("/payment/api/v1/admin/coupons", new
        {
            items = new[]
            {
                new { id = Guid.NewGuid(), code = "TET2027", isActive = true },
                new { id = Guid.NewGuid(), code = "HE2026", isActive = false },
                new { id = Guid.NewGuid(), code = "NOEL", isActive = true }
            }
        });

        var preview = await world.PreviewAsync("coupon.deactivate", new { });

        preview.GetProperty("candidates").EnumerateArray().Select(candidate => candidate.GetProperty("label").GetString())
            .Should().Equal("TET2027 · Đang bật", "NOEL · Đang bật");
    }

    [Fact]
    public async Task Moving_a_session_at_the_same_time_keeps_its_hours_and_ignores_a_made_up_session_id()
    {
        await using var world = await World.CreateAsync();
        var owner = new { id = Guid.NewGuid(), name = "TOEIC 650 tối", code = "T650" };
        world.Gateway.On("/classroom/api/v1/classes", new { items = new[] { owner } });
        world.Gateway.On($"/classroom/api/v1/classes/{owner.id}", new { @class = owner });
        var session = new { id = Guid.NewGuid(), title = "Buổi 7", startAt = "2099-01-05T12:30:00Z", endAt = "2099-01-05T14:00:00Z", mode = "Online", version = 1 };
        world.Gateway.On("/classroom/api/v1/class-sessions", new { items = new[] { session } });
        world.Gateway.On($"/classroom/api/v1/class-sessions/{session.id}", session);

        var preview = await world.PreviewAsync("session.reschedule", new
        {
            @class = "TOEIC 650", date = "05/01/2099", newDate = "07/01/2099", newStartTime = "cùng giờ", reason = "Giáo viên bận", session = "thứ 4"
        });
        await world.ExecuteAsync(preview.GetProperty("previewToken").GetString()!);

        var body = JsonNode.Parse(world.Gateway.Writes.Single().Split(' ', 3)[2])!;
        DateTime.Parse(body["startAt"]!.ToString()).ToUniversalTime().Should().Be(new DateTime(2099, 1, 7, 12, 30, 0, DateTimeKind.Utc));
        DateTime.Parse(body["endAt"]!.ToString()).ToUniversalTime().Should().Be(new DateTime(2099, 1, 7, 14, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task More_uses_are_added_to_what_a_coupon_has()
    {
        await using var world = await World.CreateAsync();
        var coupon = new
        {
            id = Guid.NewGuid(), code = "TET2027", isActive = true, usageLimit = 100, discountType = "Percentage", discountValue = 10,
            startAt = "2099-01-01T00:00:00Z", expiresAt = "2099-02-01T00:00:00Z"
        };
        world.Gateway.On("/payment/api/v1/admin/coupons", new { items = new[] { coupon } });
        world.Gateway.On($"/payment/api/v1/admin/coupons/{coupon.id}", coupon);

        var preview = await world.PreviewAsync("coupon.update", new { coupon = "TET2027", addUsage = 50 });

        var change = preview.GetProperty("changes").EnumerateArray().Single();
        change.GetProperty("before").GetString().Should().Be("100");
        change.GetProperty("after").GetString().Should().Be("150");
    }

    [Fact]
    public async Task A_coupon_without_a_code_gets_one_and_keeps_it_when_confirmed()
    {
        await using var world = await World.CreateAsync();
        world.Gateway.On("/payment/api/v1/admin/coupons", new { items = Array.Empty<object>() });

        var preview = await world.PreviewAsync("coupon.create", new { percent = 20, endDate = "31/01/2099" });
        await world.ExecuteAsync(preview.GetProperty("previewToken").GetString()!);

        var code = JsonNode.Parse(world.Gateway.Writes.Single().Split(' ', 3)[2])!["code"]!.ToString();
        code.Should().MatchRegex("^GIAM20-[0-9A-F]{4}$");
        preview.GetProperty("summary").GetString().Should().Contain(code);
    }

    [Fact]
    public async Task Finding_a_person_opens_the_list_already_filtered()
    {
        await using var world = await World.CreateAsync();

        var preview = await world.PreviewAsync("user.find", new { name = "Thảo Linh", role = "User" });

        preview.GetProperty("redirect").GetProperty("path").GetString().Should().Be("/admin/students/list?search=Th%E1%BA%A3o%20Linh");
    }

    [Fact]
    public async Task A_promotion_down_to_a_price_takes_off_the_difference()
    {
        await using var world = await World.CreateAsync();
        var course = new { id = Guid.NewGuid(), title = "TOEIC 650", status = "Published", price = 2_000_000 };
        world.Gateway.On("/content/api/v1/courses", new { items = new[] { course } });
        world.Gateway.On($"/content/api/v1/courses/{course.id}", course);

        var preview = await world.PreviewAsync("promotion.create", new { name = "Tết", courses = "TOEIC 650", finalPrice = "1tr5", startDate = "01/02/2099", endDate = "15/02/2099" });
        await world.ExecuteAsync(preview.GetProperty("previewToken").GetString()!);

        var price = preview.GetProperty("changes").EnumerateArray().Single(change => change.GetProperty("field").GetString() == "Giá bán");
        price.GetProperty("before").GetString().Should().Be("2.000.000đ");
        price.GetProperty("after").GetString().Should().Be("1.500.000đ");
        var body = JsonNode.Parse(world.Gateway.Writes.Single().Split(' ', 3)[2])!;
        body["discountType"]!.ToString().Should().Be("FixedAmount");
        body["discountValue"]!.GetValue<decimal>().Should().Be(500_000);
    }

    /// <summary>The Identity API with an admin, the assistant's token for that admin and a fake gateway.</summary>
    private sealed class World : IAsyncDisposable
    {
        private readonly IdentityApiHost _host;

        private World(IdentityTestContext context, IdentityApiHost host, User admin)
        {
            Context = context;
            _host = host;
            AdminToken = TokenOf(admin);
            AgentToken = context.AccessTokenIssuer.IssueForAgent(
                IdentityApiHost.AgentSubject, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5), admin.Id.ToString()).Token;
        }

        public IdentityTestContext Context { get; }

        public FakeGateway Gateway => _host.Gateway;

        public string AdminToken { get; }

        public string AgentToken { get; }

        public static async Task<World> CreateAsync()
        {
            var context = await IdentityTestContext.CreateAsync();
            var admin = await context.AddUserAsync("admin@example.org", UserRole.Admin);
            return new World(context, await IdentityApiHost.StartAsync(context), admin);
        }

        public string TokenOf(User user) => Context.AccessTokenIssuer.Issue(user, DateTimeOffset.UtcNow).Token;

        public Task<HttpResponseMessage> GetAsync(string path, string bearer) => _host.Client.SendAsync(_host.Request(HttpMethod.Get, path, bearer));

        public Task<HttpResponseMessage> PreviewResponseAsync(string action, object parameters)
            => GetAsync($"/api/v1/agent/actions/preview?action={action}&params={Uri.EscapeDataString(JsonSerializer.Serialize(parameters))}", AgentToken);

        public async Task<JsonElement> PreviewAsync(string action, object parameters)
        {
            var response = await PreviewResponseAsync(action, parameters);
            var body = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.OK, body);
            return JsonDocument.Parse(body).RootElement;
        }

        public async Task<string> TokenAsync(string action, object parameters)
            => (await PreviewAsync(action, parameters)).GetProperty("previewToken").GetString()!;

        public Task<HttpResponseMessage> ExecuteAsync(string token, string? bearer = null)
            => _host.Client.SendAsync(_host.Request(HttpMethod.Post, Execute, bearer ?? AdminToken, JsonContent.Create(new { previewToken = token })));

        public async ValueTask DisposeAsync()
        {
            await _host.DisposeAsync();
            await Context.DisposeAsync();
        }
    }
}

internal static class FakeGatewayClassExtensions
{
    /// <summary>One class named TOEIC 650, found by search and by id.</summary>
    public static void Class(this FakeGateway gateway, string status)
    {
        var id = AdminActionTests.ClassId;
        var item = new { id, code = "T650", name = "TOEIC 650", status, maxStudents = 30 };
        gateway.On("/classroom/api/v1/classes", new { items = new[] { item } });
        gateway.On($"/classroom/api/v1/classes/{id}", new { @class = item, instructorHistory = Array.Empty<object>() });
    }
}
