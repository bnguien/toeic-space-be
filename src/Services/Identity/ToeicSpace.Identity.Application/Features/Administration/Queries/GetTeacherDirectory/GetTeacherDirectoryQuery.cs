using ToeicSpace.Identity.Application.DTOs.Administration;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherDirectory;

public sealed record GetTeacherDirectoryQuery(Guid[] Ids) : IRequest<List<TeacherReferenceDto>>;
