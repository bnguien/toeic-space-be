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
