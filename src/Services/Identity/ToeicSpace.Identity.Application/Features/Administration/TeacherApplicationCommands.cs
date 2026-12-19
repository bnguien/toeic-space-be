using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Services;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration;

public sealed record ApplyForTeachingCommand(Guid UserId, string Statement) : IRequest<Guid>;
public sealed record ReviewTeacherCommand(Guid Id, Guid AdminId, bool Approve, string? Note) : IRequest<Guid>;

public sealed class ApplyForTeachingValidator : AbstractValidator<ApplyForTeachingCommand>
{
    public ApplyForTeachingValidator() => RuleFor(x => x.Statement).NotEmpty().MaximumLength(1500);
}

public sealed class ReviewTeacherValidator : AbstractValidator<ReviewTeacherCommand>
{
    public ReviewTeacherValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve);
    }
}

public sealed class ApplyForTeachingHandler(IIdentityDbContext db, IUserRepository users)
    : IRequestHandler<ApplyForTeachingCommand, Guid>
{
    public Task<Guid> Handle(ApplyForTeachingCommand request, CancellationToken cancellationToken) =>
        users.ExecuteInSerializableTransactionAsync(async ct =>
        {
            if (await db.SystemSettings.AnyAsync(x => x.Id == 1 && !x.AllowTeacherApplications, ct))
                throw AppException.Conflict("Applications are closed.", "applications_closed");
            var user = await UserAdministrationRules.GetExistingAsync(users, request.UserId, ct);
            TeacherApplication.EnsureEligible(user);
            if (await db.TeacherApplications.AnyAsync(x => x.UserId == user.Id && x.Status == "Pending", ct))
                throw AppException.Conflict("Application already pending.", "already_pending");
            var application = new TeacherApplication
            {
                UserId = user.Id, Statement = request.Statement.Trim(), SubmittedAt = DateTime.UtcNow
            };
            db.TeacherApplications.Add(application);
            await users.SaveChangesAsync(ct);
            return application.Id;
        }, cancellationToken);
}

public sealed class ReviewTeacherHandler(IIdentityDbContext db, IUserRepository users,
    IRefreshTokenRepository sessions) : IRequestHandler<ReviewTeacherCommand, Guid>
{
    public Task<Guid> Handle(ReviewTeacherCommand request, CancellationToken cancellationToken) =>
        users.ExecuteInSerializableTransactionAsync(async ct =>
        {
            var application = await db.TeacherApplications.SingleOrDefaultAsync(x => x.Id == request.Id, ct)
                ?? throw AppException.NotFound(nameof(TeacherApplication), request.Id);
            UserAdministrationRules.EnsureNotSelf(request.AdminId, application.UserId);
            await UserAdministrationRules.EnsureActiveAdministratorAsync(users, request.AdminId, ct);
            var user = await UserAdministrationRules.GetExistingAsync(users, application.UserId, ct);
            application.Review(user, request.AdminId, request.Approve, request.Note, DateTime.UtcNow);
            await users.SaveChangesAsync(ct);
            if (request.Approve) await sessions.RevokeAllForUserAsync(user.Id, ct);
            return user.Id;
        }, cancellationToken);
}
