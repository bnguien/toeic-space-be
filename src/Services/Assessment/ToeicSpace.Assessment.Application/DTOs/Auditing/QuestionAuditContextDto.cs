namespace ToeicSpace.Assessment.Application.DTOs.Auditing;

public sealed record QuestionAuditContextDto(
    string Part,
    int? QuestionNumber,
    Guid? TestId,
    Guid? PassageId,
    int Version,
    bool Deleted,
    string? QuestionPreview,
    string? Explanation,
    string? TestCode,
    string? TestTitle,
    string? PassageTitle);
