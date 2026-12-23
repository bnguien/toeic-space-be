namespace ToeicSpace.Content.Application.Features.Courses.Commands.AssignCourseTeacher;

public sealed class AssignCourseTeacherValidator : AbstractValidator<AssignCourseTeacherCommand>
{
    public AssignCourseTeacherValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        // Null removes the assignment. An empty GUID is never a teacher.
        RuleFor(x => x.TeacherId).NotEqual(Guid.Empty);
        RuleFor(x => x.ExpectedVersion).GreaterThanOrEqualTo(0);
    }
}
