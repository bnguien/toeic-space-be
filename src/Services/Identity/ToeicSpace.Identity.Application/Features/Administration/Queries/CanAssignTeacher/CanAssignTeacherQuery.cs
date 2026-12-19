namespace ToeicSpace.Identity.Application.Features.Administration.Queries.CanAssignTeacher;

public sealed record CanAssignTeacherQuery(Guid AdminId, Guid? TeacherId) : IRequest<bool>;
