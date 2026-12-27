namespace ToeicSpace.Identity.Application.DTOs.Administration;

public sealed record TeacherApplicationDto(Guid Id, Guid UserId, string FullName, string Email,
    string Status, DateTime SubmittedAt, string Statement, DateTime? ReviewedAt, string? ReviewNote,
    bool Eligible);
