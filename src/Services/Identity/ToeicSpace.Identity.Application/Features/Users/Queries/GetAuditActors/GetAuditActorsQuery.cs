using ToeicSpace.Identity.Application.DTOs.Users;

namespace ToeicSpace.Identity.Application.Features.Users.Queries.GetAuditActors;

public sealed record GetAuditActorsQuery(Guid[] Ids) : IRequest<IReadOnlyList<AuditActorDto>>;
