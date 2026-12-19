using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherDirectory;

public sealed class GetTeacherDirectoryHandler(IIdentityDbContext db)
    : IRequestHandler<GetTeacherDirectoryQuery, List<TeacherReferenceDto>>
{
    public Task<List<TeacherReferenceDto>> Handle(GetTeacherDirectoryQuery request, CancellationToken ct)
    {
        if (request.Ids.Length is < 1 or > 50)
            throw AppException.Validation("Provide between 1 and 50 IDs.");
        var ids = request.Ids.Distinct().ToArray();
        return db.Users.AsNoTracking().Where(x => EF.Constant(ids).Contains(x.Id))
            .Select(x => new TeacherReferenceDto(x.Id, x.FullName, x.Role == UserRole.Teacher &&
                x.Status == UserStatus.Active && x.DeletedAt == null && x.EmailVerifiedAt != null))
            .ToListAsync(ct);
    }
}
