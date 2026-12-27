using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using StackExchange.Redis;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>A preview waiting for the admin's confirmation.</summary>
public sealed record PreparedAdminAction(Guid AdminId, string Action, JsonObject Parameters, string Fingerprint);

/// <summary>Holds previews for a few minutes. The token is random and says nothing about the action.</summary>
public interface IAdminActionStore
{
    Task<string> SaveAsync(PreparedAdminAction action, TimeSpan lifetime, CancellationToken ct);

    Task<PreparedAdminAction?> FindAsync(string token, CancellationToken ct);

    /// <summary>Removes the preview. False when somebody already used it, so an action never runs twice.</summary>
    Task<bool> TryConsumeAsync(string token, CancellationToken ct);
}

public static class AdminActionToken
{
    private const string Prefix = "tsp_";

    public static string Create() => Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));

    public static bool IsWellFormed(string? token)
        => token is { Length: 52 } && token.StartsWith(Prefix, StringComparison.Ordinal) && token.AsSpan(4).IndexOfAnyExcept("0123456789abcdef") < 0;
}

public sealed class RedisAdminActionStore(IConnectionMultiplexer redis) : IAdminActionStore
{
    private IDatabase Database => redis.GetDatabase();

    public async Task<string> SaveAsync(PreparedAdminAction action, TimeSpan lifetime, CancellationToken ct)
    {
        var token = AdminActionToken.Create();
        await Database.StringSetAsync(Key(token), JsonSerializer.Serialize(action), lifetime).WaitAsync(ct);
        return token;
    }

    public async Task<PreparedAdminAction?> FindAsync(string token, CancellationToken ct)
    {
        var value = await Database.StringGetAsync(Key(token)).WaitAsync(ct);
        return value.HasValue ? JsonSerializer.Deserialize<PreparedAdminAction>(value.ToString()) : null;
    }

    public Task<bool> TryConsumeAsync(string token, CancellationToken ct) => Database.KeyDeleteAsync(Key(token)).WaitAsync(ct);

    private static RedisKey Key(string token) => $"identity:assistant-action:{token}";
}
