using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration;

public sealed record MyApplicationQuery(Guid UserId) : IRequest<MyApplication>;
public sealed record MyApplication(bool Open, bool IsTeacher, string Instructions, string? Status, string? ReviewNote,
    DateTime? SubmittedAt);
public sealed class MyApplicationHandler(IIdentityDbContext db) : IRequestHandler<MyApplicationQuery, MyApplication>
{
    public async Task<MyApplication> Handle(MyApplicationQuery request, CancellationToken ct)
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

public sealed record TeacherApplicationsQuery(string Status, string? Search, int Page, int PageSize)
    : IRequest<ApplicationPage>;
public sealed record ApplicationItem(Guid Id, Guid UserId, string FullName, string Email,
    string Status, DateTime SubmittedAt, string Statement, DateTime? ReviewedAt, string? ReviewNote,
    bool Eligible);
public sealed record ApplicationPage(List<ApplicationItem> Items, int TotalCount);
public sealed class TeacherApplicationsValidator : AbstractValidator<TeacherApplicationsQuery>
{
    public TeacherApplicationsValidator()
    {
        RuleFor(x => x.Status).Must(s => s is "Pending" or "Approved" or "Rejected");
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).InclusiveBetween(1, 1000000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}

public sealed class TeacherApplicationsHandler(IIdentityDbContext db)
    : IRequestHandler<TeacherApplicationsQuery, ApplicationPage>
{
    public async Task<ApplicationPage> Handle(TeacherApplicationsQuery request, CancellationToken ct)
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
            .Select(x => new ApplicationItem(x.a.Id, x.u.Id, x.u.FullName, x.u.Email, x.a.Status,
                x.a.SubmittedAt, x.a.Statement, x.a.ReviewedAt, x.a.ReviewNote,
                x.u.Role == UserRole.User && x.u.Status == UserStatus.Active &&
                x.u.DeletedAt == null && x.u.EmailVerifiedAt != null)).ToListAsync(ct);
        var total = items.Count < request.PageSize && (offset == 0 || items.Count > 0)
            ? offset + items.Count : await query.CountAsync(ct);
        return new(items, total);
    }
}

public sealed record CanAssignTeacherQuery(Guid AdminId, Guid? TeacherId) : IRequest<bool>;

public sealed class CanAssignTeacherHandler(IIdentityDbContext db) : IRequestHandler<CanAssignTeacherQuery, bool>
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

public sealed record TeacherReference(Guid Id, string FullName, bool Eligible);
public sealed record TeacherDirectoryQuery(Guid[] Ids) : IRequest<List<TeacherReference>>;
public sealed class TeacherDirectoryHandler(IIdentityDbContext db)
    : IRequestHandler<TeacherDirectoryQuery, List<TeacherReference>>
{
    public Task<List<TeacherReference>> Handle(TeacherDirectoryQuery request, CancellationToken ct)
    {
        if (request.Ids.Length is < 1 or > 50)
            throw AppException.Validation("Provide between 1 and 50 IDs.");
        var ids = request.Ids.Distinct().ToArray();
        return db.Users.AsNoTracking().Where(x => EF.Constant(ids).Contains(x.Id))
            .Select(x => new TeacherReference(x.Id, x.FullName, x.Role == UserRole.Teacher &&
                x.Status == UserStatus.Active && x.DeletedAt == null && x.EmailVerifiedAt != null))
            .ToListAsync(ct);
    }
}
