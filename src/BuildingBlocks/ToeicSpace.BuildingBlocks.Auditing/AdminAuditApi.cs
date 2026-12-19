using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ToeicSpace.BuildingBlocks.Security.Jwt;

namespace ToeicSpace.BuildingBlocks.Auditing;

// Identity resolves locally. Other services can use its direct-admin actors endpoint.
public delegate Task<IReadOnlyDictionary<Guid, string>?> AdminAuditNames(Guid[] ids, CancellationToken ct);

public static class AdminAuditApi
{
    public const string Policy = "Audit.DirectAdmin";
    internal static readonly object ReasonKey = new();

    // The assistant also carries the Admin role. Only interactive, non-delegated tokens qualify.
    public static Guid? Actor(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && user.IsInRole("Admin") &&
        !user.HasClaim(c => c.Type is AccessTokenDefaults.ScopeClaim or "act") &&
        Guid.TryParse(user.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id) && id != Guid.Empty
            ? id : null;

    public static void SetReason(HttpContext context, string? reason) =>
        context.Items[ReasonKey] = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

    public static void AddAdminAudit<T>(this IServiceCollection services, string? identityBaseUrl = null)
        where T : DbContext
    {
        services.AddHttpContextAccessor();
        if (!string.IsNullOrWhiteSpace(identityBaseUrl))
            AuditActorDirectory.Register(services, new Uri(identityBaseUrl, UriKind.Absolute));
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy
            .RequireAuthenticatedUser().RequireAssertion(context => Actor(context.User).HasValue));
        services.AddScoped<AdminAuditInterceptor>();
        services.ConfigureDbContext<T>((provider, options) =>
            options.AddInterceptors(provider.GetRequiredService<AdminAuditInterceptor>()));
    }

    public static RouteGroupBuilder MapAdminAudit<T>(this IEndpointRouteBuilder app) where T : DbContext
    {
        var group = app.MapGroup("/api/v1/admin/audit-logs").RequireAuthorization(Policy);
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        group.MapGet("", ListAsync<T>);
        group.MapGet("/{id:guid}", DetailAsync<T>);
        return group;
    }

    private static async Task<IResult> ListAsync<T>([FromServices] T db, Guid? actorId, string? entityType,
        string? entityId, string? action, DateTimeOffset? from, DateTimeOffset? until,
        string? search, CancellationToken ct, int page = 1, int pageSize = 20,
        [FromServices] IAdminAuditProfile? profile = null,
        [FromServices] AdminAuditNames? resolveNames = null) where T : DbContext
    {
        if (page is < 1 or > 1000000 || pageSize is < 1 or > 100 || from >= until ||
            search?.Length > 100 || entityType?.Length > 64 || entityId?.Length > 192 || action?.Length > 64)
            return Results.BadRequest();

        var query = db.Set<AdminAuditEntry>().AsNoTracking();
        if (actorId.HasValue) query = query.Where(x => x.ActorId == actorId.Value);
        if (!string.IsNullOrEmpty(entityType)) query = query.Where(x => x.EntityType == entityType);
        if (!string.IsNullOrEmpty(entityId)) query = query.Where(x => x.EntityId == entityId);
        if (!string.IsNullOrEmpty(action)) query = query.Where(x => x.Action == action);
        if (from.HasValue) query = query.Where(x => x.OccurredAt >= from.Value.UtcDateTime);
        if (until.HasValue) query = query.Where(x => x.OccurredAt < until.Value.UtcDateTime);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.EntityId.Contains(term) || x.EntityType.Contains(term)
                || x.Action.Contains(term) || (x.Reason != null && x.Reason.Contains(term)));
        }

        var offset = (page - 1) * pageSize;
        var window = query.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            .Skip(offset).Take(pageSize);
        var items = profile is null
            ? await window.Select(x => new AdminAuditSummary(x.Id, x.OccurredAt, x.ActorId,
                x.EntityType, x.EntityId, x.Action, null)).ToListAsync(ct)
            : await profile.SummariesAsync(window, ct);
        // A short last page gives the exact total, except for out-of-range requests.
        var total = items.Count < pageSize && (offset == 0 || items.Count > 0)
            ? offset + items.Count
            : await query.CountAsync(ct);
        if (resolveNames is not null && items.Count > 0)
        {
            var ids = items.Select(row => row.ActorId).ToHashSet();
            foreach (var row in items)
                if (row.EntityType == "User" && Guid.TryParse(row.EntityId, out var target))
                    ids.Add(target);

            var names = await resolveNames(ids.ToArray(), ct);
            if (names is not null) return Results.Ok(new { items, total, page, pageSize, names });
        }
        return Results.Ok(new { items, total, page, pageSize });
    }

    private static async Task<IResult> DetailAsync<T>([FromServices] T db, Guid id, CancellationToken ct,
        [FromServices] IAdminAuditProfile? profile = null)
        where T : DbContext
    {
        var entry = await db.Set<AdminAuditEntry>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entry is null) return Results.NotFound();
        if (profile is null) return Results.Ok(entry);
        var currentContext = await profile.CurrentContextAsync(db, entry, ct);
        return Results.Ok(new
        {
            entry.Id, entry.OccurredAt, entry.ActorId, entry.EntityType, entry.EntityId, entry.Action,
            entry.Reason, entry.PreviousValue, entry.NewValue, currentContext
        });
    }
}
