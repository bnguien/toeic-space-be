namespace ToeicSpace.Identity.Application.Features.Administration.Commands.ApplyForTeaching;

public sealed record ApplyForTeachingCommand(Guid UserId, string Statement) : IRequest<Guid>;
