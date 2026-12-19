using ToeicSpace.Content.Application.Interfaces;
using ToeicSpace.Content.Application.Interfaces.Repositories;
using ToeicSpace.Content.Application.Interfaces.Services;
using ToeicSpace.Content.Domain.Enums;
using ToeicSpace.Content.Domain.Exceptions;

namespace ToeicSpace.Content.Application.Features.Courses.Commands.AssignCourseTeacher;

public sealed record AssignCourseTeacherCommand(Guid CourseId, Guid? TeacherId, int ExpectedVersion) : IRequest<int>;

public sealed class AssignCourseTeacherHandler(ICourseRepository courses, ITeacherDirectory directory,
    IUnitOfWork unit, TimeProvider clock) : IRequestHandler<AssignCourseTeacherCommand, int>
{
    public async Task<int> Handle(AssignCourseTeacherCommand request, CancellationToken ct)
    {
        var course = await courses.GetAsync(request.CourseId, ct) ?? throw ContentRuleException.NotFound();
        if (course.Version != request.ExpectedVersion)
            throw new ContentRuleException("concurrency_conflict", "Reload the course before assigning.", 409);
        if (course.Status == CourseStatus.Archived) throw ContentRuleException.InvalidState();
        if (course.TeacherId == request.TeacherId) return course.Version;
        if (!await directory.CanAssignAsync(request.TeacherId, ct))
            throw new ContentRuleException("teacher_ineligible", "Select an active verified teacher.", 409);

        course.TeacherId = request.TeacherId;
        course.Touch(clock.GetUtcNow().UtcDateTime);
        await unit.SaveChangesAsync(ct);
        return course.Version;
    }
}
