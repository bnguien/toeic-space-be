using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Identity.Infrastructure.Persistence;
using ToeicSpace.Identity.Infrastructure.Persistence.Interceptors;

namespace ToeicSpace.Identity.Application.UnitTests.Administration;

public sealed class AuditApiTests
{
    [Fact]
    public async Task List_resolves_actor_and_target_and_only_detail_exposes_snapshots()
    {
        var actor = Guid.NewGuid();
        var target = Guid.NewGuid();
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddDbContext<IdentityDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        builder.Services.AddSingleton<AdminAuditProfile, IdentityAuditProfile>();
        builder.Services.AddAdminAudit<IdentityDbContext>();
        builder.Services.AddScoped<AdminAuditNames>(_ => (ids, _) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>?>(ids.ToDictionary(
                id => id, id => id == actor ? "Administrator" : "Learner")));
        await using var app = builder.Build();
        app.MapAdminAudit<IdentityDbContext>();

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var entry = new AdminAuditEntry
        {
            ActorId = actor, EntityType = "User", EntityId = target.ToString(), Action = "ChangeRole",
            PreviousValue = """{"Role":"User"}""", NewValue = """{"Role":"Teacher"}"""
        };
        db.Add(entry);
        await db.SaveChangesAsync();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(x => x.Endpoints)
            .OfType<RouteEndpoint>().ToList();
        async Task<JsonElement> ReadAsync(Guid? id)
        {
            var endpoint = endpoints.Single(e => e.RoutePattern.Parameters.Any() == id.HasValue);
            endpoint.Metadata.GetMetadata<IAuthorizeData>()!.Policy.Should().Be(AdminAuditApi.Policy);
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Method = "GET";
            if (id.HasValue) http.Request.RouteValues["id"] = id.ToString();
            else http.Request.QueryString = new QueryString("?entityType=User&action=ChangeRole");
            await using var response = new MemoryStream();
            http.Response.Body = response;
            await endpoint.RequestDelegate!(http);
            http.Response.StatusCode.Should().Be(200);
            http.Response.Headers.CacheControl.ToString().Should().Be("no-store");
            return JsonSerializer.Deserialize<JsonElement>(response.ToArray());
        }

        var list = await ReadAsync(null);
        list.GetProperty("total").GetInt32().Should().Be(1);
        list.GetProperty("names").GetProperty(actor.ToString()).GetString().Should().Be("Administrator");
        list.GetProperty("names").GetProperty(target.ToString()).GetString().Should().Be("Learner");
        list.GetProperty("items")[0].TryGetProperty("newValue", out _).Should().BeFalse();

        var detail = await ReadAsync(entry.Id);
        detail.GetProperty("previousValue").GetString().Should().Be(entry.PreviousValue);
        detail.GetProperty("newValue").GetString().Should().Be(entry.NewValue);
        detail.TryGetProperty("fromTracker", out _).Should().BeFalse();
    }
}
