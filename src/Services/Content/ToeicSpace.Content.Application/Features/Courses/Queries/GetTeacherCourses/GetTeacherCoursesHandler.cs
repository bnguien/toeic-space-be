using ToeicSpace.Content.Application.Common.Pagination;
using ToeicSpace.Content.Application.DTOs.Courses;
using ToeicSpace.Content.Application.Interfaces.Repositories;

namespace ToeicSpace.Content.Application.Features.Courses.Queries.GetTeacherCourses;

public sealed class GetTeacherCoursesHandler(ITeacherCourseReader reader)
    : IRequestHandler<GetTeacherCoursesQuery, PagedResult<TeacherCourseDto>>
{
    public Task<PagedResult<TeacherCourseDto>> Handle(GetTeacherCoursesQuery request, CancellationToken ct) =>
        reader.SearchAsync(request.Search, request.TeacherId, request.Unassigned, request.Page, request.PageSize, ct);
}
