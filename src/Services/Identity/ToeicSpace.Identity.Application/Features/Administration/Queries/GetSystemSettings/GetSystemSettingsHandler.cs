using Microsoft.EntityFrameworkCore;
using ToeicSpace.Identity.Application.DTOs.Administration;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Mappings;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetSystemSettings;

public sealed class GetSystemSettingsHandler(IIdentityDbContext db)
    : IRequestHandler<GetSystemSettingsQuery, SystemSettingsDto>
{
    public async Task<SystemSettingsDto> Handle(GetSystemSettingsQuery request, CancellationToken ct) =>
        await db.SystemSettings.AsNoTracking()
            .Where(x => x.Id == 1)
            .Select(SystemSettingsMappings.Projection)
            .SingleOrDefaultAsync(ct) ?? new SystemSettings().ToDto();
}
