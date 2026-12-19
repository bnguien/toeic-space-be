using ToeicSpace.Content.Application.Common.Pagination;
using ToeicSpace.Content.Domain.Enums;

namespace ToeicSpace.Content.Application.Interfaces.Repositories;

public sealed record TeacherCourse(Guid Id, string Code, string Title, CourseStatus Status,
    Guid? TeacherId, int Version, DateTime UpdatedAt);

public interface ITeacherCourseReader
{
    Task<PagedResult<TeacherCourse>> SearchAsync(string? search, Guid? teacherId, bool unassigned,
        int page, int pageSize, CancellationToken ct);
}
