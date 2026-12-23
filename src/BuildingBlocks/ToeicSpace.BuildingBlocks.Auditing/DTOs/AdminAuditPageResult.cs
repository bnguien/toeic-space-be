using System.Text.Json.Serialization;

namespace ToeicSpace.BuildingBlocks.Auditing.DTOs;

public sealed record AdminAuditPageResult(
    IReadOnlyList<AdminAuditSummaryDto> Items,
    int Total,
    int Page,
    int PageSize,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<Guid, string>? Names);
