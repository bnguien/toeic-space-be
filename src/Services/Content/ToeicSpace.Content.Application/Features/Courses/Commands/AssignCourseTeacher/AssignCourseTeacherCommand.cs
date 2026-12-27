namespace ToeicSpace.Content.Application.Features.Courses.Commands.AssignCourseTeacher;

public sealed record AssignCourseTeacherCommand(Guid CourseId, Guid? TeacherId, int ExpectedVersion) : IRequest<int>;
