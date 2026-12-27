using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Identity.API.Controllers;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Application.Features.Administration.Commands.ApplyForTeaching;
using ToeicSpace.Identity.Application.Features.Administration.Commands.ReviewTeacher;
using ToeicSpace.Identity.Application.Features.Administration.Commands.UpdateSystemSettings;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetMyTeacherApplication;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetSystemSettings;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherApplications;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherDirectory;
using ToeicSpace.Identity.Application.Features.Users.Queries.GetAuditActors;
using ToeicSpace.Identity.Application.UnitTests.Support;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;
using ToeicSpace.Identity.Infrastructure.Persistence.Interceptors;

namespace ToeicSpace.Identity.Application.UnitTests.Administration;

public sealed class AdministrationTests
{
    [Fact]
    public async Task Settings_expose_the_same_contract_and_only_a_successful_change_is_journalled()
    {
        var request = new AdminRequest();
        var profile = new IdentityAuditProfile();
        await using var context = await IdentityTestContext.CreateAsync(new AdminAuditInterceptor(request, profile));
        var db = context.Db;
        profile.Validate(db.Model);
        var admin = await context.AddUserAsync();
        request.Begin<AdminManagementController>(admin.Id);

        var get = new GetSystemSettingsHandler(db);
        var update = new UpdateSystemSettingsHandler(db, context.Users);
        var defaults = await get.Handle(new(), default);
        defaults.Should().Be(new SystemSettingsDto(1, true, true, "", 0, null));

        var command = new UpdateSystemSettingsCommand(admin.Id, false, true, "  Apply here  ", 0);
        var saved = await update.Handle(command, default);
        saved.TeacherInstructions.Should().Be("Apply here");
        saved.Version.Should().Be(1);
        saved.UpdatedAt.Should().NotBeNull();
        var json = JsonSerializer.SerializeToElement(saved, JsonSerializerOptions.Web);
        json.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo(
            "id", "allowEmailRegistration", "allowTeacherApplications", "teacherInstructions", "version", "updatedAt");

        db.ChangeTracker.Clear();
        (await get.Handle(new(), default)).Should().Be(saved);
        (await update.Handle(command with { Version = 1 }, default)).Should().Be(saved);
        var conflict = await Assert.ThrowsAsync<AppException>(() => update.Handle(command, default));
        conflict.Code.Should().Be("settings_changed");

        var log = await db.Set<AdminAuditEntry>().SingleAsync();
        log.ActorId.Should().Be(admin.Id);
        log.EntityType.Should().Be("SystemSettings");
        log.NewValue.Should().Contain("Apply here").And.NotContain("Version");
    }

    [Fact]
    public async Task Approval_records_both_role_and_application_without_copying_private_text()
    {
        var request = new AdminRequest();
        await using var context = await IdentityTestContext.CreateAsync(
            new AdminAuditInterceptor(request, new IdentityAuditProfile()));
        var admin = await context.AddUserAsync();
        var student = await context.AddUserAsync("student@example.test", UserRole.User);
        var db = context.Db;
        var apply = new ApplyForTeachingHandler(db, context.Users);
        var id = await apply.Handle(new(student.Id, "Private statement"), default);
        request.Begin<AdminManagementController>(admin.Id);
        var list = await new GetTeacherApplicationsHandler(db).Handle(new("Pending", null, 1, 20), default);
        list.Items.Single().Eligible.Should().BeTrue();
        var review = new ReviewTeacherHandler(db, context.Users, context.RefreshTokens);
        (await review.Handle(new(id, admin.Id, true, "Private note"), default)).Should().Be(student.Id);
        var logs = await db.Set<AdminAuditEntry>().ToListAsync();
        logs.Should().HaveCount(2);
        var role = logs.Single(x => x.Action == "ChangeRole");
        role.EntityId.Should().Be(student.Id.ToString());
        role.NewValue.Should().Contain("Teacher").And.NotContain(student.Email);
        var decision = logs.Single(x => x.Action == "ChangeStatus");
        decision.NewValue.Should().Contain("Approved").And.Contain("[changed]").And.NotContain("Private");
        var mine = await new GetMyTeacherApplicationHandler(db).Handle(new(student.Id), default);
        mine.IsTeacher.Should().BeTrue();
        mine.ReviewNote.Should().Be("Private note");
        var teachers = await new GetTeacherDirectoryHandler(db).Handle(new([student.Id]), default);
        teachers.Single().Eligible.Should().BeTrue();
        var actors = await new GetAuditActorsHandler(db).Handle(new([admin.Id, admin.Id]), default);
        actors.Single().FullName.Should().Be(admin.FullName);
    }

    [Fact]
    public async Task Only_account_administration_records_user_changes_and_only_suspension_has_a_reason()
    {
        var request = new AdminRequest();
        await using var context = await IdentityTestContext.CreateAsync(
            new AdminAuditInterceptor(request, new IdentityAuditProfile()));
        var admin = await context.AddUserAsync();
        var user = await context.Db.Users.SingleAsync();
        request.Begin<MyTeacherApplicationController>(admin.Id);
        user.FullName = "Profile edit";
        await context.Db.SaveChangesAsync();
        request.Begin<AdminUsersController>(admin.Id);
        IdentityAuditProfile.SetReason(request.HttpContext!, " Reason ");
        user.Status = UserStatus.Suspended;
        await context.Db.SaveChangesAsync();
        user.Status = UserStatus.Active;
        await context.Db.SaveChangesAsync();

        var logs = await context.Db.Set<AdminAuditEntry>().ToListAsync();
        logs.Should().HaveCount(2);
        logs.Single(x => x.Action == "Suspend").Reason.Should().Be("Reason");
        logs.Single(x => x.Action == "Activate").Reason.Should().BeNull();
    }

    private sealed class AdminRequest : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }

        public void Begin<T>(Guid actor)
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("sub", actor.ToString()), new Claim(ClaimTypes.Role, "Admin")], "Test"))
            };
            HttpContext.Request.Method = "PUT";
            HttpContext.Request.RouteValues["controller"] = typeof(T).Name.Replace("Controller", "");
            HttpContext.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(typeof(T).GetCustomAttributes(true)),
                typeof(T).Name));
        }
    }
}
