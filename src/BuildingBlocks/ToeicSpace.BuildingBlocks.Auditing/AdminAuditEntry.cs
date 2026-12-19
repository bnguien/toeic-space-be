using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace ToeicSpace.BuildingBlocks.Auditing;

// Stored in the owning service's database. No FK to a mutable or deletable account.
public sealed class AdminAuditEntry
{
    // Internal marker for retrying a failed SaveChanges. Not mapped into the database.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    internal bool FromTracker { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
    public required Guid ActorId { get; init; }
    public required string EntityType { get; init; }
    public required string EntityId { get; init; }
    public required string Action { get; init; }
    public string? Reason { get; init; }
    public string? PreviousValue { get; init; }
    public string? NewValue { get; init; }

    public static void Configure(ModelBuilder model)
    {
        var entry = model.Entity<AdminAuditEntry>();
        entry.ToTable("AdminAuditLogs");
        entry.HasKey(x => x.Id);
        entry.Property(x => x.Id).ValueGeneratedNever();
        entry.Property(x => x.EntityType).HasMaxLength(64);
        entry.Property(x => x.EntityId).HasMaxLength(192);
        entry.Property(x => x.Action).HasMaxLength(64);
        entry.Property(x => x.Reason).HasMaxLength(500);
        entry.HasIndex(x => new { x.OccurredAt, x.Id });
        entry.HasIndex(x => new { x.ActorId, x.OccurredAt });
        entry.HasIndex(x => new { x.EntityType, x.EntityId, x.OccurredAt });
    }

    // ExecuteUpdate bypasses the change tracker. Commit both writes or neither.
    public static async Task<int> RecordBulkAsync(DbContext db, Guid actor, string type, Guid target,
        string action, Func<Task<int>> update, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var count = await update();
        if (count > 0)
        {
            db.Add(new AdminAuditEntry
            {
                ActorId = actor, EntityType = type, EntityId = target.ToString(), Action = action,
                NewValue = JsonSerializer.Serialize(new { Count = count })
            });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return count;
    }
}
