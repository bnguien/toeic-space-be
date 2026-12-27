using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ToeicSpace.Identity.API;
using ApiDependencyInjection = ToeicSpace.Identity.API.DependencyInjection;
using ToeicSpace.Identity.API.Assistant;
using ToeicSpace.Identity.API.Assistant.Actions;
using ToeicSpace.Identity.Application.Interfaces.Persistence;
using ToeicSpace.Identity.Application.Interfaces.Security;

namespace ToeicSpace.Identity.Application.UnitTests.Support;

/// <summary>
/// The Identity API pipeline (AddApiServices / UseApiServices, real policies and rate limits) on a TestServer, with
/// the real token issuer and user repository of <see cref="IdentityTestContext"/> and a fake SeasonedAgents.
/// </summary>
public sealed class IdentityApiHost : IAsyncDisposable
{
    public const string AgentKey = "test-agent-key-0123456789";
    public const string ClientKey = "test-client-key";
    public static readonly Guid AgentSubject = Guid.Parse("5b7a0b7e-5d43-4bb2-9a8e-0d6f6f0b1c11");

    private readonly WebApplication _app;

    private IdentityApiHost(WebApplication app, FakeSeasonedAgents agents, FakeGateway gateway, CapturingLoggerProvider logs)
    {
        Gateway = gateway;
        _app = app;
        Agents = agents;
        Logs = logs;
        Client = app.GetTestClient();
    }

    public HttpClient Client { get; }

    public FakeSeasonedAgents Agents { get; }

    public FakeGateway Gateway { get; }

    public CapturingLoggerProvider Logs { get; }

    public static async Task<IdentityApiHost> StartAsync(IdentityTestContext context, bool seasonedAgents = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = context.Issuer,
            ["Jwt:Audience"] = context.Audience,
            ["Jwt:PrivateKey"] = context.PrivateKey,
            ["AgentAccess:KeySha256"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AgentKey))),
            ["AgentAccess:SubjectId"] = AgentSubject.ToString(),
            ["SeasonedAgents:BaseUrl"] = seasonedAgents ? "http://seasoned-agents.test/api/" : null,
            ["SeasonedAgents:ClientKey"] = seasonedAgents ? ClientKey : null,
            ["AssistantActions:GatewayBaseUrl"] = "http://gateway.test/",
            ["AssistantActions:SiteUrl"] = "https://site.test/"
        });

        var logs = new CapturingLoggerProvider();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);

        var agents = new FakeSeasonedAgents();
        var gateway = new FakeGateway();
        ApiDependencyInjection.AddApiServices(builder.Services, builder.Configuration);
        builder.Services.AddControllers().AddApplicationPart(typeof(ToeicSpace.Identity.API.Controllers.AgentController).Assembly);
        builder.Services.AddHttpClient<SeasonedAgentsClient>().ConfigurePrimaryHttpMessageHandler(() => agents);
        builder.Services.AddHttpClient<AdminActionApi>().ConfigurePrimaryHttpMessageHandler(() => gateway);
        builder.Services.AddSingleton<IAdminActionStore, InMemoryAdminActionStore>();
        builder.Services.AddScoped<IUserRepository>(_ => context.Users);
        builder.Services.AddSingleton<IAccessTokenIssuer>(context.AccessTokenIssuer);
        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

        var app = builder.Build();
        ApiDependencyInjection.UseApiServices(app);
        app.UseRateLimiter();
        app.MapControllers();
        await app.StartAsync();

        return new IdentityApiHost(app, agents, gateway, logs);
    }

    public HttpRequestMessage Request(HttpMethod method, string path, string? bearer = null, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return request;
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <summary>Records what the Identity relay sends to SeasonedAgents and answers with a canned body.</summary>
public sealed class FakeSeasonedAgents : HttpMessageHandler
{
    public sealed record Captured(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string? Body);

    public ConcurrentQueue<Captured> Requests { get; } = new();

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public string Response { get; set; } = """{"taskId":"t-1","status":"queued"}""";

    public Captured Last => Requests.Last();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        Requests.Enqueue(new Captured(request.Method, request.RequestUri!, headers, body));
        return new HttpResponseMessage(Status) { Content = new StringContent(Response, Encoding.UTF8, "application/json") };
    }
}

/// <summary>The services behind the gateway: canned answers by path, writes are recorded.</summary>
public sealed class FakeGateway : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, string> _answers = new();

    /// <summary>"METHOD /path body" of every call that is not a read.</summary>
    public List<string> Writes { get; } = [];

    public List<string> Tokens { get; } = [];

    public Action<string>? OnWrite { get; set; }

    public (HttpStatusCode Status, string Body)? RefuseWrites { get; set; }

    public void On(string path, object answer) => _answers[path] = System.Text.Json.JsonSerializer.Serialize(answer);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        Tokens.Add(request.Headers.Authorization!.Parameter!);
        if (request.Method != HttpMethod.Get)
        {
            Writes.Add($"{request.Method} {path} {(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct))}");
            if (RefuseWrites is { } refusal)
            {
                return new HttpResponseMessage(refusal.Status) { Content = new StringContent(refusal.Body) };
            }

            OnWrite?.Invoke(path);
        }

        return _answers.TryGetValue(path, out var answer)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(request.Method == HttpMethod.Get ? HttpStatusCode.NotFound : HttpStatusCode.NoContent);
    }
}

public sealed class InMemoryAdminActionStore : IAdminActionStore
{
    private readonly ConcurrentDictionary<string, PreparedAdminAction> _items = new();

    public Task<string> SaveAsync(PreparedAdminAction action, TimeSpan lifetime, CancellationToken ct)
    {
        var token = AdminActionToken.Create();
        _items[token] = action;
        return Task.FromResult(token);
    }

    public Task<PreparedAdminAction?> FindAsync(string token, CancellationToken ct) => Task.FromResult(_items.GetValueOrDefault(token));

    public Task<bool> TryConsumeAsync(string token, CancellationToken ct) => Task.FromResult(_items.TryRemove(token, out _));
}

public sealed class CapturingLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<(string Category, LogLevel Level, string Message)> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Entries);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<(string, LogLevel, string)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => entries.Enqueue((category, logLevel, formatter(state, exception)));
    }
}
