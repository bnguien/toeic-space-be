using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Mappings;
using ToeicSpace.Identity.Application.Services;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Commands.UpdateSystemSettings;

public sealed class UpdateSystemSettingsHandler(IIdentityDbContext db, IUserRepository users)
    : IRequestHandler<UpdateSystemSettingsCommand, SystemSettingsDto>
{
    public Task<SystemSettingsDto> Handle(UpdateSystemSettingsCommand request, CancellationToken cancellationToken) =>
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
                settings.TeacherInstructions == text) return settings.ToDto();
            if (create) db.SystemSettings.Add(settings);
            settings.AllowEmailRegistration = request.AllowEmailRegistration;
            settings.AllowTeacherApplications = request.AllowTeacherApplications;
            settings.TeacherInstructions = text;
            settings.UpdatedAt = DateTime.UtcNow;
            settings.Version++;
            await users.SaveChangesAsync(ct);
            return settings.ToDto();
        }, cancellationToken);
}
