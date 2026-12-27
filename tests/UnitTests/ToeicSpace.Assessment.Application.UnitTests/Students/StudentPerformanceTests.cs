using ToeicSpace.Assessment.Application.DTOs.Students;
using ToeicSpace.Assessment.Application.Features.Students.Queries.GetStudentPerformance;
using ToeicSpace.Assessment.Application.UnitTests.Analytics;

namespace ToeicSpace.Assessment.Application.UnitTests.Students;

public sealed class StudentPerformanceTests
{
    [Fact]
    public async Task Counts_starts_in_the_utc_window_but_only_completed_answers_and_full_test_scores()
    {
        using var db = new TestDatabase();
        var student = Guid.NewGuid();
        var test = db.AddTest();
        var until = db.Time.GetUtcNow().UtcDateTime;
        var start = until.AddDays(-7);
        var full = db.AddAttempt(student, test.Id, start, score: 650);
        full.TotalCorrect = 150;
        full.TotalQuestions = 200;
        var part = db.AddAttempt(student, test.Id, start.AddDays(1), score: 900, mode: AttemptMode.PartPractice);
        part.TotalCorrect = 5;
        part.TotalQuestions = 10;
        var abandoned = db.AddAttempt(student, test.Id, start.AddDays(2), AttemptStatus.Abandoned, 980);
        abandoned.TotalQuestions = 200;
        db.AddAttempt(student, test.Id, start.AddTicks(-1), score: 970);
        db.AddAttempt(student, test.Id, until, score: 990);
        db.AddAttempt(Guid.NewGuid(), test.Id, start);

        var rows = await new GetStudentPerformanceHandler(db.Context, db.Time)
            .Handle(new([student, student, Guid.NewGuid()], 7), default);

        rows.Should().Equal(new StudentPerformanceDto(student, 3, 2, 155, 210, 650, abandoned.StartTime));
    }
}
