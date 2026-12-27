using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ToeicSpace.BuildingBlocks.Auditing;

// Add the journal entries to the same SaveChanges as the mutations. Never capture
// HTTP bodies, credentials, raw lesson content, answer keys, media links or outbox rows.
// Only a service profile may substitute approved plain text for a change marker.
public sealed class AdminAuditInterceptor(IHttpContextAccessor accessor, AdminAuditProfile profile)
    : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        profile.Saved();
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        profile.Saved();
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Capture(data.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(data.Context);
        return ValueTask.FromResult(result);
    }

    private void Capture(DbContext? db)
    {
        var http = accessor.HttpContext;
        if (db is null || http is null || AdminAuditApi.Actor(http.User) is not Guid actor ||
            http.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE")) return;

        if (http.Request.RouteValues["controller"] is null) return;

        // A failed/cancelled save leaves its Added rows tracked. Regenerate only the
        // automatic rows on retry, preserving explicit bulk entries.
        var changes = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        foreach (var pending in changes)
            if (pending.State == EntityState.Added && pending.Entity is AdminAuditEntry { FromTracker: true })
                pending.State = EntityState.Detached;

        if (profile.Batch(http, actor, changes) is { } batch)
        {
            batch.FromTracker = true;
            db.Add(batch);
            return;
        }

        foreach (var entry in changes)
        {
            var type = entry.Metadata.ClrType;
            var rule = profile.RuleFor(type);
            if (rule is null || !profile.ShouldCapture(http, entry)) continue;

            var key = entry.Metadata.FindPrimaryKey()!;
            var id = string.Join("/", key.Properties.Select(p => entry.Property(p.Name).CurrentValue));
            var before = new Dictionary<string, object?>();
            var after = new Dictionary<string, object?>();
            foreach (var property in entry.Properties)
            {
                var name = property.Metadata.Name;
                var original = profile.OriginalValue(property);
                if (entry.State == EntityState.Modified && (!property.IsModified ||
                    property.Metadata.GetValueComparer().Equals(original, property.CurrentValue))) continue;
                if (rule.Visible.Contains(name))
                {
                    if (entry.State != EntityState.Added) before[name] = original;
                    if (entry.State != EntityState.Deleted) after[name] = property.CurrentValue;
                }
                else if (entry.State == EntityState.Modified && !rule.Ignored.Contains(name))
                {
                    // Record that a field changed without copying its sensitive contents.
                    after[name] = "[changed]";
                }
            }
            if (entry.State == EntityState.Modified && after.Count == 0) continue;
            var action = entry.State switch
            {
                EntityState.Added => "Create",
                EntityState.Deleted => "Delete",
                _ => "Update"
            };
            action = profile.Enrich(entry, action, before, after, changes);
            db.Add(new AdminAuditEntry
            {
                FromTracker = true, ActorId = actor, EntityType = type.Name, EntityId = id, Action = action,
                Reason = profile.Reason(http, action),
                PreviousValue = before.Count == 0 ? null : JsonSerializer.Serialize(before, Json),
                NewValue = after.Count == 0 ? null : JsonSerializer.Serialize(after, Json)
            });
        }
    }
}
