namespace ToeicSpace.Assessment.Application.DTOs.Students;

public sealed record StudentPerformanceDto(Guid UserId, int Attempts, int Completed, long Correct,
    long Questions, int? BestFullTest, DateTime LastStartedAt);
