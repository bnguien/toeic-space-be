using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using ToeicSpace.Assessment.Infrastructure.Persistence.Interceptors;
using ToeicSpace.BuildingBlocks.Auditing;

namespace ToeicSpace.Assessment.Application.UnitTests.Support;

internal sealed class AdminAuditRequest : IHttpContextAccessor
{
    public HttpContext? HttpContext { get; set; }
    public Guid ActorId { get; } = Guid.NewGuid();
    public AdminAuditInterceptor Interceptor => new(this, new ExamBankAuditProfile());

    public void Begin(string controller, string method, string role = "Admin", string? delegated = null)
    {
        var identity = new ClaimsIdentity("Test");
        identity.AddClaim(new Claim("sub", ActorId.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Role, role));
        if (delegated != null) identity.AddClaim(new Claim(delegated, "agent.read"));

        HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        HttpContext.Request.Method = method;
        HttpContext.Request.RouteValues["controller"] = controller;
    }
}
