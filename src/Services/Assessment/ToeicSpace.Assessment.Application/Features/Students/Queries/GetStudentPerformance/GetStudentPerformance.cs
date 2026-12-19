using ToeicSpace.Assessment.Application.Interfaces.Persistence;

namespace ToeicSpace.Assessment.Application.Features.Students.Queries.GetStudentPerformance;

public sealed record GetStudentPerformanceQuery(Guid[] Ids, int Days) : IRequest<List<StudentPerformance>>;
public sealed record StudentPerformance(Guid UserId, int Attempts, int Completed, long Correct,
    long Questions, int? BestFullTest, DateTime LastStartedAt);

public sealed class GetStudentPerformanceValidator : AbstractValidator<GetStudentPerformanceQuery>
{
    public GetStudentPerformanceValidator()
    {
        RuleFor(x => x.Ids).Must(ids => ids is { Length: >= 1 and <= 50 });
        RuleFor(x => x.Days).Must(days => days is 7 or 30 or 90);
    }
}

public sealed class GetStudentPerformanceHandler(IAssessmentDbContext db, TimeProvider time)
    : IRequestHandler<GetStudentPerformanceQuery, List<StudentPerformance>>
{
    public Task<List<StudentPerformance>> Handle(GetStudentPerformanceQuery request, CancellationToken ct)
    {
        var until = time.GetUtcNow().UtcDateTime;
        var from = until.AddDays(-request.Days);
        var ids = request.Ids.Distinct().ToArray();
        return db.ToeicAttempts.AsNoTracking()
            .Where(x => EF.Constant(ids).Contains(x.UserId) && x.StartTime >= from && x.StartTime < until)
            .GroupBy(x => x.UserId)
            .Select(g => new StudentPerformance(g.Key, g.Count(), g.Count(x => x.Status == AttemptStatus.Completed),
                g.Sum(x => x.Status == AttemptStatus.Completed ? (long)x.TotalCorrect : 0L),
                g.Sum(x => x.Status == AttemptStatus.Completed ? (long)x.TotalQuestions : 0L),
                g.Max(x => x.Status == AttemptStatus.Completed && x.Mode == AttemptMode.FullTest &&
                    x.TestId != null && x.TotalScore > 0
                    ? (int?)x.TotalScore : null), g.Max(x => x.StartTime)))
            .ToListAsync(ct);
    }
}
