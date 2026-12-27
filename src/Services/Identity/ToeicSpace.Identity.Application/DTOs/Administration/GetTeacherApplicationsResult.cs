namespace ToeicSpace.Identity.Application.DTOs.Administration;

public sealed record GetTeacherApplicationsResult(List<TeacherApplicationDto> Items, int TotalCount);
