using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Domain.Enums;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherApplications;

public sealed class GetTeacherApplicationsHandler(IIdentityDbContext db)
    : IRequestHandler<GetTeacherApplicationsQuery, GetTeacherApplicationsResult>
{
    public async Task<GetTeacherApplicationsResult> Handle(GetTeacherApplicationsQuery request, CancellationToken ct)
    {
        var query = from a in db.TeacherApplications.AsNoTracking()
                    join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                    where a.Status == request.Status
                    select new { a, u };
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(x => x.u.FullName.Contains(term) || x.u.Email.Contains(term));
        }
        var offset = (request.Page - 1) * request.PageSize;
        var items = await query.OrderByDescending(x => x.a.SubmittedAt).ThenByDescending(x => x.a.Id)
            .Skip(offset).Take(request.PageSize)
            .Select(x => new TeacherApplicationDto(x.a.Id, x.u.Id, x.u.FullName, x.u.Email, x.a.Status,
                x.a.SubmittedAt, x.a.Statement, x.a.ReviewedAt, x.a.ReviewNote,
                x.u.Role == UserRole.User && x.u.Status == UserStatus.Active &&
                x.u.DeletedAt == null && x.u.EmailVerifiedAt != null)).ToListAsync(ct);
        var total = items.Count < request.PageSize && (offset == 0 || items.Count > 0)
            ? offset + items.Count : await query.CountAsync(ct);
        return new(items, total);
    }
}
