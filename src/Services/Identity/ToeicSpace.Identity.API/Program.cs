using System.Data.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.Storage.Extensions;
using ToeicSpace.Identity.API;
using ToeicSpace.Identity.Application.Features.Users.Queries.GetAuditActors;
using ToeicSpace.Identity.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplicationServices()
    .AddInfrastructureServices(builder.Configuration)
    .AddApiServices(builder.Configuration)
    .AddCloudflareR2Storage(builder.Configuration);

builder.Services.AddAdminAudit<IdentityDbContext>();
builder.Services.AddScoped<AdminAuditNames>(provider =>
{
    var sender = provider.GetRequiredService<ISender>();
    return async (ids, ct) =>
    {
        var names = new Dictionary<Guid, string>();
        // One query for a standard page. Keep the actor query's 100-ID limit on larger pages.
        try
        {
            foreach (var batch in ids.Chunk(100))
            {
                var users = await sender.Send(new GetAuditActorsQuery(batch), ct);
                foreach (var user in users) names[user.Id] = user.FullName;
            }
            return names;
        }
        catch (DbException) when (!ct.IsCancellationRequested)
        {
            // Keep the journal readable. The client can retry via the separate actors endpoint.
            provider.GetRequiredService<ILogger<Program>>().LogWarning("Audit account names unavailable.");
            return null;
        }
    };
});
var app = builder.Build();

// Must run first so HTTPS redirection, rate limits and logs see the real client.
app.UseForwardedHeaders();

app.UseHttpsRedirection();

app.UseApiServices();

app.UseRateLimiter();

app.MapControllers();
app.MapAdminAudit<IdentityDbContext>().MapGet("/actors",
    ([FromQuery] Guid[] ids, ISender sender, CancellationToken ct) =>
        sender.Send(new GetAuditActorsQuery(ids), ct));

app.Run();
