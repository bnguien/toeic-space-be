namespace ToeicSpace.Identity.Application.Features.Administration.Commands.ReviewTeacher;

public sealed record ReviewTeacherCommand(Guid Id, Guid AdminId, bool Approve, string? Note) : IRequest<Guid>;
