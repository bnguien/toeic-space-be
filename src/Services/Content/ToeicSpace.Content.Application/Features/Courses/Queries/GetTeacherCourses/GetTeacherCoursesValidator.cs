namespace ToeicSpace.Content.Application.Features.Courses.Queries.GetTeacherCourses;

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
