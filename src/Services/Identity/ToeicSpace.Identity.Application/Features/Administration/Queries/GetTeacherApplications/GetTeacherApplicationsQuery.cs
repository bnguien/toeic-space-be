using ToeicSpace.Identity.Application.DTOs.Administration;

namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherApplications;

public sealed record GetTeacherApplicationsQuery(string Status, string? Search, int Page, int PageSize)
    : IRequest<GetTeacherApplicationsResult>;
