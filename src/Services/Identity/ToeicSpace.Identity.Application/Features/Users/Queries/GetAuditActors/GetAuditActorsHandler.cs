using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;

namespace ToeicSpace.Identity.Application.Features.Users.Queries.GetAuditActors;

public sealed class GetAuditActorsHandler(IIdentityDbContext db)
    : IRequestHandler<GetAuditActorsQuery, IReadOnlyList<AuditActor>>
{
    public async Task<IReadOnlyList<AuditActor>> Handle(GetAuditActorsQuery request, CancellationToken cancellationToken)
    {
        var ids = request.Ids.Distinct().ToArray();
        return await db.Users.AsNoTracking()
            .Where(user => EF.Constant(ids).Contains(user.Id))
            .Select(user => new AuditActor(user.Id, user.FullName))
            .ToListAsync(cancellationToken);
    }
}
