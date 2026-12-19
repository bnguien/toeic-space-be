using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetMyTeacherApplication;

public sealed class GetMyTeacherApplicationHandler(IIdentityDbContext db)
    : IRequestHandler<GetMyTeacherApplicationQuery, MyTeacherApplicationDto>
{
    public async Task<MyTeacherApplicationDto> Handle(GetMyTeacherApplicationQuery request, CancellationToken ct)
    {
        var profile = await (
            from user in db.Users.AsNoTracking()
            where user.Id == request.UserId && user.Status == UserStatus.Active &&
                user.DeletedAt == null && user.EmailVerifiedAt != null &&
                (user.Role == UserRole.User || user.Role == UserRole.Teacher)
            join config in db.SystemSettings.AsNoTracking() on 1 equals config.Id into configs
            from config in configs.DefaultIfEmpty()
            select new
            {
                IsTeacher = user.Role == UserRole.Teacher,
                Open = config == null || config.AllowTeacherApplications,
                Instructions = config == null ? "" : config.TeacherInstructions
            }).SingleOrDefaultAsync(ct) ?? throw AppException.Forbidden();
        var last = await db.TeacherApplications.AsNoTracking().Where(x => x.UserId == request.UserId)
            .OrderByDescending(x => x.SubmittedAt).ThenByDescending(x => x.Id)
            .Select(x => new { x.Status, x.ReviewNote, x.SubmittedAt }).FirstOrDefaultAsync(ct);
        return new(profile.Open, profile.IsTeacher, profile.Instructions,
            last?.Status, last?.ReviewNote, last?.SubmittedAt);
    }
}
