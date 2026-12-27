using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.CanAssignTeacher;

public sealed class CanAssignTeacherHandler(IIdentityDbContext db)
    : IRequestHandler<CanAssignTeacherQuery, bool>
{
    public async Task<bool> Handle(CanAssignTeacherQuery request, CancellationToken ct)
    {
        // One round trip checks the actor's current role even when removing an assignment.
        var active = db.Users.AsNoTracking().Where(x => x.Status == UserStatus.Active &&
            x.DeletedAt == null && x.EmailVerifiedAt != null);
        var allowed = await active.Where(x => x.Id == request.AdminId && x.Role == UserRole.Admin)
            .Select(_ => (bool?)(request.TeacherId == null ||
                active.Any(t => t.Id == request.TeacherId && t.Role == UserRole.Teacher)))
            .SingleOrDefaultAsync(ct);
        return allowed ?? throw AppException.Forbidden("An active administrator is required.");
    }
}
