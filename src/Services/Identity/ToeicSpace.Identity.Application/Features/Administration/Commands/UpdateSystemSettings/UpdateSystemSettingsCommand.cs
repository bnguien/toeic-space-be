using ToeicSpace.Identity.Application.DTOs.Administration;

namespace ToeicSpace.Identity.Application.Features.Administration.Commands.UpdateSystemSettings;

public sealed record UpdateSystemSettingsCommand(Guid AdminId, bool AllowEmailRegistration, bool AllowTeacherApplications,
    string? TeacherInstructions, int Version) : IRequest<SystemSettingsDto>;
