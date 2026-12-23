using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Services;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Commands.ApplyForTeaching;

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
