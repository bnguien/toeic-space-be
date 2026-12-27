using ToeicSpace.Identity.Application.DTOs.Administration;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetSystemSettings;

public sealed record GetSystemSettingsQuery : IRequest<SystemSettingsDto>;
