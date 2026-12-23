namespace ToeicSpace.Identity.Application.DTOs.Administration;

public sealed record SystemSettingsDto(
    int Id,
    bool AllowEmailRegistration,
    bool AllowTeacherApplications,
    string TeacherInstructions,
    int Version,
    DateTime? UpdatedAt);
