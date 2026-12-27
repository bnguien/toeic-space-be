using System.Text.Json.Serialization;

namespace ToeicSpace.Content.API.Contracts;

public sealed record AssignCourseTeacherRequest(
    [property: JsonRequired] Guid? TeacherId,
    [property: JsonRequired] int ExpectedVersion);
