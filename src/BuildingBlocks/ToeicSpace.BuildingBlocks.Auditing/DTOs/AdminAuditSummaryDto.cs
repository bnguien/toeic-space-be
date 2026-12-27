namespace ToeicSpace.BuildingBlocks.Auditing.DTOs;

public sealed record AdminAuditSummaryDto(Guid Id, DateTime OccurredAt, Guid ActorId,
    string EntityType, string EntityId, string Action, string? EntityName);
