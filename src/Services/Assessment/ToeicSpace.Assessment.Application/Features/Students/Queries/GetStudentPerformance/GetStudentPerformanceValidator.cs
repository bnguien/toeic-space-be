namespace ToeicSpace.Assessment.Application.Features.Students.Queries.GetStudentPerformance;

public sealed class GetStudentPerformanceValidator : AbstractValidator<GetStudentPerformanceQuery>
{
    public GetStudentPerformanceValidator()
    {
        RuleFor(x => x.Ids).Must(ids => ids is { Length: >= 1 and <= 50 });
        RuleFor(x => x.Days).Must(days => days is 7 or 30 or 90);
    }
}
