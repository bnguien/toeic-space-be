using System.Text.Json.Serialization;

namespace ToeicSpace.Identity.API.Contracts;

public sealed record UpdateSystemSettingsRequest(
    [property: JsonRequired] bool AllowEmailRegistration,
    [property: JsonRequired] bool AllowTeacherApplications,
    [property: JsonRequired] string TeacherInstructions,
    [property: JsonRequired] int Version);
