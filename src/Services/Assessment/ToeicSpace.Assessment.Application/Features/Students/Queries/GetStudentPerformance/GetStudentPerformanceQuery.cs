using ToeicSpace.Assessment.Application.DTOs.Students;

namespace ToeicSpace.Assessment.Application.Features.Students.Queries.GetStudentPerformance;

public sealed record GetStudentPerformanceQuery(Guid[] Ids, int Days) : IRequest<List<StudentPerformanceDto>>;
