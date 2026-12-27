using ToeicSpace.Content.Domain.Enums;

namespace ToeicSpace.Content.Application.DTOs.Courses;

public sealed record TeacherCourseDto(Guid Id, string Code, string Title, CourseStatus Status,
    Guid? TeacherId, int Version, DateTime UpdatedAt);
