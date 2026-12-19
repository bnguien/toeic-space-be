using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Services;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration;

public sealed record GetSystemSettingsQuery : IRequest<SystemSettings>;
public sealed record UpdateSystemSettingsCommand(Guid AdminId, bool AllowEmailRegistration, bool AllowTeacherApplications,
    string? TeacherInstructions, int Version) : IRequest<SystemSettings>;

public sealed class GetSystemSettingsHandler(IIdentityDbContext db)
    : IRequestHandler<GetSystemSettingsQuery, SystemSettings>
{
    public async Task<SystemSettings> Handle(GetSystemSettingsQuery request, CancellationToken ct) =>
        await db.SystemSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, ct) ?? new SystemSettings();
}

public sealed class UpdateSystemSettingsValidator : AbstractValidator<UpdateSystemSettingsCommand>
{
    public UpdateSystemSettingsValidator()
    {
        RuleFor(x => x.TeacherInstructions).MaximumLength(500);
        RuleFor(x => x.Version).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateSystemSettingsHandler(IIdentityDbContext db, IUserRepository users)
    : IRequestHandler<UpdateSystemSettingsCommand, SystemSettings>
{
    public Task<SystemSettings> Handle(UpdateSystemSettingsCommand request, CancellationToken cancellationToken) =>
        users.ExecuteInSerializableTransactionAsync(async ct =>
        {
            await UserAdministrationRules.EnsureActiveAdministratorAsync(users, request.AdminId, ct);
            var settings = await db.SystemSettings.SingleOrDefaultAsync(x => x.Id == 1, ct);
            if ((settings?.Version ?? 0) != request.Version)
                throw AppException.Conflict("Reload the current settings.", "settings_changed");
            var create = settings is null;
            settings ??= new SystemSettings();
            var text = request.TeacherInstructions?.Trim() ?? "";
            if (settings.AllowEmailRegistration == request.AllowEmailRegistration &&
                settings.AllowTeacherApplications == request.AllowTeacherApplications &&
                settings.TeacherInstructions == text) return settings;
            if (create) db.SystemSettings.Add(settings);
            settings.AllowEmailRegistration = request.AllowEmailRegistration;
            settings.AllowTeacherApplications = request.AllowTeacherApplications;
            settings.TeacherInstructions = text;
            settings.UpdatedAt = DateTime.UtcNow;
            settings.Version++;
            await users.SaveChangesAsync(ct);
            return settings;
        }, cancellationToken);
}
