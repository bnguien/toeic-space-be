using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Services;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Commands.ReviewTeacher;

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
