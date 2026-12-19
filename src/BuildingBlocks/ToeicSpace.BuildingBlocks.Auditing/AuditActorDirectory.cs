using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ToeicSpace.BuildingBlocks.Auditing;

internal static class AuditActorDirectory
{
    private sealed record ActorName(Guid Id, string FullName);

    public static void Register(IServiceCollection services, Uri identity)
    {
        services.AddHttpClient(nameof(AuditActorDirectory), client =>
        {
            client.BaseAddress = identity;
            client.Timeout = TimeSpan.FromSeconds(1);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });
        services.AddScoped<AdminAuditNames>(provider =>
        {
            var accessor = provider.GetRequiredService<IHttpContextAccessor>();
            var factory = provider.GetRequiredService<IHttpClientFactory>();
            return (ids, ct) => ResolveAsync(accessor.HttpContext, factory, ids, ct);
        });
    }

    private static async Task<IReadOnlyDictionary<Guid, string>?> ResolveAsync(
        HttpContext? http, IHttpClientFactory factory, Guid[] ids, CancellationToken ct)
    {
        // The UI already knows its own viewer. Other services have at most 100 distinct actors.
        if (http is null || AdminAuditApi.Actor(http.User) is not Guid viewer ||
            (ids.Length == 1 && ids[0] == viewer) ||
            !AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization.ToString(), out var authorization) ||
            !authorization.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)) return null;

        using var client = factory.CreateClient(nameof(AuditActorDirectory));
        var query = string.Join("&", ids.Select(id => $"ids={id:D}"));
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/admin/audit-logs/actors?{query}");
        request.Headers.Authorization = authorization;
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            var actors = await response.Content.ReadFromJsonAsync<ActorName[]>(ct);
            if (actors is null) return null;
            var names = new Dictionary<Guid, string>();
            foreach (var actor in actors)
            {
                if (actor is null || string.IsNullOrWhiteSpace(actor.FullName)) continue;
                names[actor.Id] = actor.FullName;
            }
            return names;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            // Name lookup is optional. The client can retry against Identity directly.
            return null;
        }
    }
}
