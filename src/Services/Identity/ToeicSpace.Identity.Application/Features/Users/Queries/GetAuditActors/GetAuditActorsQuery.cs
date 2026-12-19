namespace ToeicSpace.Identity.Application.Features.Users.Queries.GetAuditActors;

public sealed record AuditActor(Guid Id, string FullName);

public sealed record GetAuditActorsQuery(Guid[] Ids) : IRequest<IReadOnlyList<AuditActor>>;
