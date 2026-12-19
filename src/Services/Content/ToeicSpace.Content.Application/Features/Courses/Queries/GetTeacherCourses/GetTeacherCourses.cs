using ToeicSpace.Content.Application.Common.Pagination;
using ToeicSpace.Content.Application.Interfaces.Repositories;

namespace ToeicSpace.Content.Application.Features.Courses.Queries.GetTeacherCourses;

public sealed record GetTeacherCoursesQuery(string? Search, Guid? TeacherId, bool Unassigned, int Page,
    int PageSize) : IRequest<PagedResult<TeacherCourse>>;

public sealed class GetTeacherCoursesValidator : AbstractValidator<GetTeacherCoursesQuery>
{
    public GetTeacherCoursesValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 1000000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.TeacherId).Null().When(x => x.Unassigned);
    }
}

public sealed class GetTeacherCoursesHandler(ITeacherCourseReader reader)
    : IRequestHandler<GetTeacherCoursesQuery, PagedResult<TeacherCourse>>
{
    public Task<PagedResult<TeacherCourse>> Handle(GetTeacherCoursesQuery request, CancellationToken ct) =>
        reader.SearchAsync(request.Search, request.TeacherId, request.Unassigned, request.Page, request.PageSize, ct);
}
