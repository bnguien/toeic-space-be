using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ToeicSpace.BuildingBlocks.Auditing;

public sealed record AdminAuditSummary(Guid Id, DateTime OccurredAt, Guid ActorId,
    string EntityType, string EntityId, string Action, string? EntityName);

/// <summary>Optional service-specific rules for the existing admin journal.</summary>
public interface IAdminAuditProfile
{
    // Called once per real change, after ignoring timestamp/version-only writes.
    string Enrich(EntityEntry entry, string action, Dictionary<string, object?> before,
        Dictionary<string, object?> after, IReadOnlyList<EntityEntry> changes);

    Task<List<AdminAuditSummary>> SummariesAsync(IQueryable<AdminAuditEntry> window, CancellationToken ct);

    Task<object?> CurrentContextAsync(DbContext db, AdminAuditEntry entry, CancellationToken ct);
}
