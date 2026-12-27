using ToeicSpace.Identity.Application.DTOs.Administration;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetMyTeacherApplication;

public sealed record GetMyTeacherApplicationQuery(Guid UserId) : IRequest<MyTeacherApplicationDto>;
