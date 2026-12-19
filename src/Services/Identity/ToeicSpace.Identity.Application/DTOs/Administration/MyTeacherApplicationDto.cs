namespace ToeicSpace.Identity.Application.DTOs.Administration;

public sealed record MyTeacherApplicationDto(bool Open, bool IsTeacher, string Instructions, string? Status, string? ReviewNote,
    DateTime? SubmittedAt);
