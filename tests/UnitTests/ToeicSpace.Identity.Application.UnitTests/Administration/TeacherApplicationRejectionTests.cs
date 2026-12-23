using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Features.Administration.Commands.ApplyForTeaching;
using ToeicSpace.Identity.Application.Features.Administration.Commands.ReviewTeacher;
using ToeicSpace.Identity.Application.Features.Administration.Commands.UpdateSystemSettings;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherDirectory;
using ToeicSpace.Identity.Application.UnitTests.Support;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.UnitTests.Administration;

public sealed class TeacherApplicationRejectionTests
{
    [Fact]
    public async Task Rejection_keeps_the_learner_role_and_session_and_allows_a_new_application()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var admin = await context.AddUserAsync();
        var student = await context.AddUserAsync("student@example.test", UserRole.User);
        await context.SessionIssuer.IssueAsync(student, null, default);
        var id = await Apply(context).Handle(new(student.Id, "First"), default);

        await Review(context).Handle(new(id, admin.Id, false, "  Add a certificate  "), default);

        context.Db.ChangeTracker.Clear();
        var application = await context.Db.TeacherApplications.AsNoTracking().SingleAsync();
        application.Status.Should().Be("Rejected");
        application.ReviewNote.Should().Be("Add a certificate");
        application.ReviewedBy.Should().Be(admin.Id);
        (await RoleAsync(context, student.Id)).Should().Be(UserRole.User);
        (await context.RefreshTokenRowsAsync(student.Id)).Should().ContainSingle(token => !token.IsRevoked);

        (await Apply(context).Handle(new(student.Id, "Second"), default)).Should().NotBe(id);
    }

    [Fact]
    public async Task Approval_promotes_the_learner_and_revokes_every_session()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var admin = await context.AddUserAsync();
        var student = await context.AddUserAsync("student@example.test", UserRole.User);
        await context.SessionIssuer.IssueAsync(student, null, default);
        var id = await Apply(context).Handle(new(student.Id, "Statement"), default);

        await Review(context).Handle(new(id, admin.Id, true, null), default);

        (await RoleAsync(context, student.Id)).Should().Be(UserRole.Teacher);
        (await context.RefreshTokenRowsAsync(student.Id)).Should().ContainSingle(token => token.IsRevoked);
    }

    [Fact]
    public async Task A_second_pending_application_is_refused()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var student = await context.AddUserAsync("student@example.test", UserRole.User);
        await Apply(context).Handle(new(student.Id, "First"), default);

        await AssertFailsAsync(() => Apply(context).Handle(new(student.Id, "Second"), default),
            ErrorType.Conflict, "already_pending");

        (await context.Db.TeacherApplications.CountAsync()).Should().Be(1);
    }

    [Theory]
    [InlineData(UserRole.Teacher, UserStatus.Active, true)]
    [InlineData(UserRole.User, UserStatus.Suspended, true)]
    [InlineData(UserRole.User, UserStatus.Active, false)]
    public async Task Only_active_verified_learners_can_apply(UserRole role, UserStatus status, bool verified)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var user = await context.AddUserAsync("user@example.test", role, status, verified);

        await AssertFailsAsync(() => Apply(context).Handle(new(user.Id, "Statement"), default),
            ErrorType.Conflict, "teacher_ineligible");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_reviewed_application_cannot_be_reviewed_again(bool approve)
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var admin = await context.AddUserAsync();
        var student = await context.AddUserAsync("student@example.test", UserRole.User);
        var id = await Apply(context).Handle(new(student.Id, "Statement"), default);
        await Review(context).Handle(new(id, admin.Id, false, "No"), default);

        await AssertFailsAsync(() => Review(context).Handle(new(id, admin.Id, approve, "Again"), default),
            ErrorType.Conflict, "already_reviewed");

        (await RoleAsync(context, student.Id)).Should().Be(UserRole.User);
    }

    [Fact]
    public async Task A_former_admin_cannot_approve_with_an_old_token()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var former = await context.AddUserAsync("former@example.test", UserRole.Teacher);
        var student = await context.AddUserAsync("student@example.test", UserRole.User);
        var id = await Apply(context).Handle(new(student.Id, "Statement"), default);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            Review(context).Handle(new(id, former.Id, true, null), default));

        error.Type.Should().Be(ErrorType.Forbidden);
        (await RoleAsync(context, student.Id)).Should().Be(UserRole.User);
    }

    [Fact]
    public async Task Closing_applications_and_registration_takes_effect_but_pending_applications_stay_reviewable()
    {
        await using var context = await IdentityTestContext.CreateAsync();
        var admin = await context.AddUserAsync();
        var pending = await context.AddUserAsync("pending@example.test", UserRole.User);
        var late = await context.AddUserAsync("late@example.test", UserRole.User);
        var id = await Apply(context).Handle(new(pending.Id, "Statement"), default);
        (await context.Users.IsEmailRegistrationOpenAsync(default)).Should().BeTrue();

        await new UpdateSystemSettingsHandler(context.Db, context.Users)
            .Handle(new(admin.Id, false, false, "", 0), default);

        (await context.Users.IsEmailRegistrationOpenAsync(default)).Should().BeFalse();
        await AssertFailsAsync(() => Apply(context).Handle(new(late.Id, "Statement"), default),
            ErrorType.Conflict, "applications_closed");
        await Review(context).Handle(new(id, admin.Id, true, null), default);
        (await RoleAsync(context, pending.Id)).Should().Be(UserRole.Teacher);
    }

    [Fact]
    public void Requests_are_validated_before_the_handlers()
    {
        var review = new ReviewTeacherValidator();
        review.Validate(new ReviewTeacherCommand(Guid.NewGuid(), Guid.NewGuid(), false, " ")).IsValid.Should().BeFalse();
        review.Validate(new ReviewTeacherCommand(Guid.NewGuid(), Guid.NewGuid(), true, null)).IsValid.Should().BeTrue();

        var directory = new GetTeacherDirectoryValidator();
        directory.Validate(new GetTeacherDirectoryQuery([])).IsValid.Should().BeFalse();
        directory.Validate(new GetTeacherDirectoryQuery(new Guid[50])).IsValid.Should().BeTrue();
        directory.Validate(new GetTeacherDirectoryQuery(new Guid[51])).IsValid.Should().BeFalse();
    }

    private static ApplyForTeachingHandler Apply(IdentityTestContext context) => new(context.Db, context.Users);

    private static ReviewTeacherHandler Review(IdentityTestContext context) =>
        new(context.Db, context.Users, context.RefreshTokens);

    private static Task<UserRole> RoleAsync(IdentityTestContext context, Guid id) =>
        context.Db.Users.AsNoTracking().Where(user => user.Id == id).Select(user => user.Role).SingleAsync();

    private static async Task AssertFailsAsync(Func<Task> action, ErrorType type, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(action);
        error.Type.Should().Be(type);
        error.Code.Should().Be(code);
    }
}
