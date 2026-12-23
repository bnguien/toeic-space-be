namespace ToeicSpace.Identity.Domain.Entities;

public sealed class SystemSettings
{
    public int Id { get; init; } = 1;
    public bool AllowEmailRegistration { get; set; } = true;
    public bool AllowTeacherApplications { get; set; } = true;
    public string TeacherInstructions { get; set; } = string.Empty;
    public int Version { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
