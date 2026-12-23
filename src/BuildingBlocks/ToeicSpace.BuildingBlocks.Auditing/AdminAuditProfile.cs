using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using ToeicSpace.BuildingBlocks.Auditing.DTOs;

namespace ToeicSpace.BuildingBlocks.Auditing;

/// <summary>Each service must classify every mapped type. Only explicitly selected values are journalled.</summary>
public abstract class AdminAuditProfile
{
    internal sealed record Rule(string[] Visible, string[] Ignored);

    private readonly Dictionary<Type, Rule?> rules = new() { [typeof(AdminAuditEntry)] = null };

    protected void Track<T>(string[] visible, params string[] ignored) =>
        rules.Add(typeof(T), new Rule(visible, ignored));

    protected void Exclude<T>() => rules.Add(typeof(T), null);

    internal Rule? RuleFor(Type type) => rules.TryGetValue(type, out var rule)
        ? rule
        : throw new InvalidOperationException(
            $"{GetType().Name} must explicitly track or exclude {type.FullName}.");

    public void Validate(IModel model)
    {
        foreach (var entity in model.GetEntityTypes())
        {
            var rule = RuleFor(entity.ClrType);
            if (rule is null) continue;

            if (entity.FindPrimaryKey() is null)
                throw new InvalidOperationException($"Cannot audit keyless entity {entity.Name}.");

            foreach (var field in rule.Visible.Concat(rule.Ignored))
                if (entity.FindProperty(field) is null)
                    throw new InvalidOperationException($"Unknown audit property {entity.Name}.{field}.");
        }
    }

    public virtual bool ShouldCapture(HttpContext request, EntityEntry entry) => true;

    public virtual AdminAuditEntry? Batch(HttpContext request, Guid actor, IReadOnlyList<EntityEntry> changes) => null;

    public virtual object? OriginalValue(PropertyEntry property) => property.OriginalValue;

    public virtual void Saved() { }

    public virtual string Enrich(EntityEntry entry, string action, Dictionary<string, object?> before,
        Dictionary<string, object?> after, IReadOnlyList<EntityEntry> changes) => action;

    public virtual string? Reason(HttpContext request, string action) => null;

    public virtual IEnumerable<Guid> NameIds(AdminAuditSummaryDto row)
    {
        yield return row.ActorId;
    }

    public virtual Task<List<AdminAuditSummaryDto>> SummariesAsync(
        IQueryable<AdminAuditEntry> window, CancellationToken ct) =>
        window.Select(x => new AdminAuditSummaryDto(x.Id, x.OccurredAt, x.ActorId,
            x.EntityType, x.EntityId, x.Action, null)).ToListAsync(ct);

    public virtual Task<object?> CurrentContextAsync(DbContext db, AdminAuditEntry entry, CancellationToken ct) =>
        Task.FromResult<object?>(null);
}
