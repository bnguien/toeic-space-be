using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>What the assistant gets back: one of a prepared action, a page to open, or a choice to make.</summary>
public abstract record AdminActionPreview(string Action, int Tier, string Title);

public sealed record PreparedPreview(
    string Action,
    int Tier,
    string Title,
    string PreviewToken,
    string Summary,
    IReadOnlyList<AdminActionChange> Changes,
    int Affected,
    bool Reversible,
    bool AutoAllowed,
    DateTimeOffset ExpiresAt) : AdminActionPreview(Action, Tier, Title);

public sealed record RedirectPreview(string Action, int Tier, string Title, string Summary, AdminActionRedirect Redirect)
    : AdminActionPreview(Action, Tier, Title);

public sealed record ChoicePreview(string Action, int Tier, string Title, string Message, IReadOnlyList<AdminActionCandidate> Candidates)
    : AdminActionPreview(Action, Tier, Title);

public sealed record AdminActionResult(string Action, string Summary, string? Page, string? UndoToken, string? Warning);

/// <summary>
/// Preview: works out what an action would do with read-only access and keeps it for ten minutes. Execute: the same
/// admin confirms, the plan is worked out again with that admin's own session, and it only runs when nothing changed in
/// between. The assistant itself never holds a token that can write.
/// </summary>
public sealed class AdminActionService(
    AdminActionApi api,
    IAdminActionStore store,
    TimeProvider clock,
    ILogger<AdminActionService> logger)
{
    private const int MaxChanges = 20;

    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan UndoLifetime = TimeSpan.FromHours(1);

    public bool Enabled => api.Enabled;

    public async Task<AdminActionPreview> PreviewAsync(Guid adminId, string name, JsonObject? parameters, string bearer, CancellationToken ct)
    {
        var action = Find(name);
        var tier = (int)action.Tier;
        var context = Context(action, parameters, bearer);
        try
        {
            if (action.Redirect is { } redirect)
            {
                return new RedirectPreview(action.Name, tier, action.Title, action.Description, await redirect(context, ct));
            }

            var plan = await action.Plan!(context, ct);
            var token = await store.SaveAsync(
                new PreparedAdminAction(adminId, action.Name, context.Arguments.ToJson(), Fingerprint(plan)), PreviewLifetime, ct);
            return new PreparedPreview(action.Name, tier, action.Title, token, plan.Summary, [.. plan.Changes.Take(MaxChanges)],
                plan.Affected, plan.Undo is not null, AutoAllowed: false, clock.GetUtcNow().Add(PreviewLifetime));
        }
        catch (AmbiguousTargetException many)
        {
            return new ChoicePreview(action.Name, tier, action.Title, many.Message, many.Candidates);
        }
    }

    public async Task<AdminActionResult> ExecuteAsync(Guid adminId, string token, string bearer, CancellationToken ct)
    {
        // Unknown, expired and somebody else's previews answer the same.
        if (!AdminActionToken.IsWellFormed(token) || await store.FindAsync(token, ct) is not { } prepared || prepared.AdminId != adminId)
        {
            throw Expired();
        }

        var action = Find(prepared.Action);
        AdminActionPlan plan;
        try
        {
            plan = await action.Plan!(Context(action, prepared.Parameters, bearer), ct);
        }
        catch (AmbiguousTargetException)
        {
            throw Stale();
        }

        if (Fingerprint(plan) != prepared.Fingerprint)
        {
            throw Stale();
        }

        if (!await store.TryConsumeAsync(token, ct))
        {
            throw Expired();
        }

        // Once the first call is sent the outcome must be known, even if the browser goes away.
        var answer = await api.SendAsync(plan.Request, bearer, CancellationToken.None);
        logger.LogInformation("Admin {AdminId} confirmed assistant action {Action}: {Method} {Path}",
            adminId, action.Name, plan.Request.Method, plan.Request.Path);

        var warning = await FollowUpAsync(plan, answer, bearer) ?? SkippedRows(answer);
        return new AdminActionResult(action.Name, plan.Summary, plan.Page, await PrepareUndoAsync(adminId, plan, bearer), warning);
    }

    /// <summary>Bulk calls answer 200 with failed rows; the admin must not read that as "all done".</summary>
    private static string? SkippedRows(JsonNode? answer)
        => answer.Count("failedCount") is > 0 and var failed
            ? $"{failed} trên {answer.Count("totalCount")} mục không làm được: " +
              string.Join("; ", answer.Items().Select(item => item.Text("message")).Where(message => message is not null).Distinct().Take(3))
            : null;

    private async Task<string?> FollowUpAsync(AdminActionPlan plan, JsonNode? answer, string bearer)
    {
        if (plan.FollowUp?.Invoke(answer) is not { } next)
        {
            return null;
        }

        try
        {
            await api.SendAsync(next, bearer, CancellationToken.None);
            return null;
        }
        catch (AdminActionException error)
        {
            return $"Đã làm bước đầu, bước sau chưa được. {error.Message}";
        }
    }

    /// <summary>The way back is a normal preview, already worked out, that the panel offers as "Hoàn tác".</summary>
    private async Task<string?> PrepareUndoAsync(Guid adminId, AdminActionPlan done, string bearer)
    {
        if (done.Undo is not { } undo)
        {
            return null;
        }

        try
        {
            var action = Find(undo.Action);
            var context = Context(action, undo.Parameters, bearer);
            var plan = await action.Plan!(context, CancellationToken.None);
            return await store.SaveAsync(
                new PreparedAdminAction(adminId, action.Name, context.Arguments.ToJson(), Fingerprint(plan)), UndoLifetime, CancellationToken.None);
        }
        catch (Exception error) when (error is AdminActionException or AmbiguousTargetException or StackExchange.Redis.RedisException)
        {
            // The action itself is done; it just cannot be offered back.
            logger.LogWarning("No undo for assistant action {Action}: {Reason}", undo.Action, error.Message);
            return null;
        }
    }

    private AdminActionContext Context(AdminActionDefinition action, JsonObject? parameters, string bearer)
        => new(AdminActionArguments.Parse(action, parameters), api, bearer);

    private static AdminActionDefinition Find(string name)
        => AdminActionCatalog.All.GetValueOrDefault(name)
            ?? throw new AdminActionException(StatusCodes.Status404NotFound, "action_unknown", $"Không có thao tác \"{name}\".");

    private static string Fingerprint(AdminActionPlan plan)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            Method = plan.Request.Method.Method,
            plan.Request.Path,
            Body = plan.Request.Body?.ToJsonString(),
            plan.Changes,
            plan.Affected
        }))));

    private static AdminActionException Expired()
        => new(StatusCodes.Status410Gone, "preview_expired", "Bản xem trước đã hết hạn hoặc đã dùng. Nhờ trợ lý soạn lại.");

    private static AdminActionException Stale()
        => new(StatusCodes.Status409Conflict, "preview_stale", "Dữ liệu vừa thay đổi so với bản xem trước. Nhờ trợ lý soạn lại.");
}
