using System.Text.Json.Serialization;

namespace ToeicSpace.BuildingBlocks.Auditing.DTOs;

public sealed record AdminAuditDetailDto(
    Guid Id,
    DateTime OccurredAt,
    Guid ActorId,
    string EntityType,
    string EntityId,
    string Action,
    string? Reason,
    string? PreviousValue,
    string? NewValue,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? CurrentContext);
