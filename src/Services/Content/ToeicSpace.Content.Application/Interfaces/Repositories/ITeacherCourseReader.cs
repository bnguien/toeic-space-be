using ToeicSpace.Content.Application.Common.Pagination;
using ToeicSpace.Content.Application.DTOs.Courses;

namespace ToeicSpace.Content.Application.Interfaces.Repositories;

public interface ITeacherCourseReader
{
    Task<PagedResult<TeacherCourseDto>> SearchAsync(string? search, Guid? teacherId, bool unassigned,
        int page, int pageSize, CancellationToken ct);
}
