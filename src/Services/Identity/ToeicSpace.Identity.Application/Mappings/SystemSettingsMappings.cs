using System.Linq.Expressions;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Domain.Entities;

namespace ToeicSpace.Identity.Application.Mappings;

internal static class SystemSettingsMappings
{
    public static readonly Expression<Func<SystemSettings, SystemSettingsDto>> Projection = settings =>
        new SystemSettingsDto(settings.Id, settings.AllowEmailRegistration, settings.AllowTeacherApplications,
            settings.TeacherInstructions, settings.Version, settings.UpdatedAt);

    private static readonly Func<SystemSettings, SystemSettingsDto> Map = Projection.Compile();

    public static SystemSettingsDto ToDto(this SystemSettings settings) => Map(settings);
}
