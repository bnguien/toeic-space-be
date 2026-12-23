using Microsoft.EntityFrameworkCore;
using ToeicSpace.Content.Application.Features.Courses.Commands.AssignCourseTeacher;
using ToeicSpace.Content.Application.Interfaces.Services;
using ToeicSpace.Content.Domain.Entities;
using ToeicSpace.Content.Domain.Enums;
using ToeicSpace.Content.Domain.Exceptions;
using ToeicSpace.Content.Infrastructure.Persistence;
using ToeicSpace.Content.Infrastructure.Persistence.Repositories;
using Xunit;

namespace ToeicSpace.Content.Tests;

public sealed class AssignCourseTeacherTests
{
    [Fact]
    public async Task Assigns_and_removes_a_teacher_and_skips_unchanged_requests()
    {
        await using var db = NewDb();
        var course = await AddCourseAsync(db);
        var directory = new FakeTeacherDirectory();
        var handler = Handler(db, directory);
        var teacher = Guid.NewGuid();

        Assert.Equal(4, await handler.Handle(new(course.Id, teacher, 3), default));
        Assert.Equal(teacher, (await StoredAsync(db)).TeacherId);

        Assert.Equal(4, await handler.Handle(new(course.Id, teacher, 4), default));
        Assert.Equal([teacher], directory.Checked);

        // Removing an assignment still verifies the administrator.
        Assert.Equal(5, await handler.Handle(new(course.Id, null, 4), default));
        Assert.Null((await StoredAsync(db)).TeacherId);
        Assert.Equal([teacher, null], directory.Checked);
    }

    [Theory]
    [InlineData(2, CourseStatus.Draft, true, "concurrency_conflict")]
    [InlineData(3, CourseStatus.Archived, true, "invalid_state")]
    [InlineData(3, CourseStatus.Draft, false, "teacher_ineligible")]
    public async Task Refused_assignments_leave_the_course_unchanged(
        int expectedVersion, CourseStatus status, bool eligible, string code)
    {
        await using var db = NewDb();
        var course = await AddCourseAsync(db, status);
        var handler = Handler(db, new FakeTeacherDirectory { Eligible = eligible });

        var error = await Assert.ThrowsAsync<ContentRuleException>(() =>
            handler.Handle(new(course.Id, Guid.NewGuid(), expectedVersion), default));

        Assert.Equal(code, error.Code);
        Assert.Equal(409, error.StatusCode);
        var stored = await StoredAsync(db);
        Assert.Null(stored.TeacherId);
        Assert.Equal(3, stored.Version);
    }

    [Fact]
    public async Task Unknown_courses_are_not_found()
    {
        await using var db = NewDb();
        var error = await Assert.ThrowsAsync<ContentRuleException>(() =>
            Handler(db, new FakeTeacherDirectory()).Handle(new(Guid.NewGuid(), null, 0), default));
        Assert.Equal("course_not_found", error.Code);
    }

    [Fact]
    public void Validator_accepts_removal_but_not_empty_ids_or_negative_versions()
    {
        var validator = new AssignCourseTeacherValidator();
        var id = Guid.NewGuid();
        Assert.True(validator.Validate(new AssignCourseTeacherCommand(id, null, 0)).IsValid);
        Assert.True(validator.Validate(new AssignCourseTeacherCommand(id, id, 0)).IsValid);
        Assert.False(validator.Validate(new AssignCourseTeacherCommand(Guid.Empty, id, 0)).IsValid);
        Assert.False(validator.Validate(new AssignCourseTeacherCommand(id, Guid.Empty, 0)).IsValid);
        Assert.False(validator.Validate(new AssignCourseTeacherCommand(id, id, -1)).IsValid);
    }

    private static ContentDbContext NewDb() => new(new DbContextOptionsBuilder<ContentDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<Course> AddCourseAsync(ContentDbContext db, CourseStatus status = CourseStatus.Draft)
    {
        var course = new Course { Code = "LR", Title = "TOEIC", Slug = "lr", Status = status, Version = 3 };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return course;
    }

    private static Task<Course> StoredAsync(ContentDbContext db) => db.Courses.AsNoTracking().SingleAsync();

    private static AssignCourseTeacherHandler Handler(ContentDbContext db, ITeacherDirectory directory) =>
        new(new CourseRepository(db), directory, new UnitOfWork(db), TimeProvider.System);

    private sealed class FakeTeacherDirectory : ITeacherDirectory
    {
        public bool Eligible { get; init; } = true;

        public List<Guid?> Checked { get; } = [];

        public Task<bool> CanAssignAsync(Guid? teacherId, CancellationToken ct)
        {
            Checked.Add(teacherId);
            return Task.FromResult(Eligible);
        }
    }
}
