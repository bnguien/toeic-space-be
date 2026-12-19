using ToeicSpace.Assessment.Application.DTOs.Students;
using ToeicSpace.Assessment.Application.Interfaces.Persistence;

namespace ToeicSpace.Assessment.Application.Features.Students.Queries.GetStudentPerformance;

public sealed class GetStudentPerformanceHandler(IAssessmentDbContext db, TimeProvider time)
    : IRequestHandler<GetStudentPerformanceQuery, List<StudentPerformanceDto>>
{
    public Task<List<StudentPerformanceDto>> Handle(GetStudentPerformanceQuery request, CancellationToken ct)
    {
        var until = time.GetUtcNow().UtcDateTime;
        var from = until.AddDays(-request.Days);
        var ids = request.Ids.Distinct().ToArray();
        return db.ToeicAttempts.AsNoTracking()
            .Where(x => EF.Constant(ids).Contains(x.UserId) && x.StartTime >= from && x.StartTime < until)
            .GroupBy(x => x.UserId)
            .Select(g => new StudentPerformanceDto(g.Key, g.Count(), g.Count(x => x.Status == AttemptStatus.Completed),
                g.Sum(x => x.Status == AttemptStatus.Completed ? (long)x.TotalCorrect : 0L),
                g.Sum(x => x.Status == AttemptStatus.Completed ? (long)x.TotalQuestions : 0L),
                g.Max(x => x.Status == AttemptStatus.Completed && x.Mode == AttemptMode.FullTest &&
                    x.TestId != null && x.TotalScore > 0
                    ? (int?)x.TotalScore : null), g.Max(x => x.StartTime)))
            .ToListAsync(ct);
    }
}
