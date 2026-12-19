using ToeicSpace.Content.Application.Common.Pagination;
using ToeicSpace.Content.Application.DTOs.Courses;

namespace ToeicSpace.Content.Application.Features.Courses.Queries.GetTeacherCourses;

public sealed record GetTeacherCoursesQuery(string? Search, Guid? TeacherId, bool Unassigned, int Page,
    int PageSize) : IRequest<PagedResult<TeacherCourseDto>>;
