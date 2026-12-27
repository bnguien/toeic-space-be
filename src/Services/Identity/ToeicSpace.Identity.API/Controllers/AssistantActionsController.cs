using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Identity.API.Assistant;
using ToeicSpace.Identity.API.Assistant.Actions;
using ToeicSpace.Identity.API.Security;

namespace ToeicSpace.Identity.API.Controllers;

public sealed record ExecuteAssistantActionRequest([Required, StringLength(64)] string PreviewToken);

/// <summary>
/// Actions the assistant prepares for an admin (docs/admin-assistant.md). The two GETs are for the assistant's read-only
/// token; only an administrator's own session can execute.
/// </summary>
[ApiController]
[Produces("application/json")]
[EnableRateLimiting(RateLimitPolicies.Assistant)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssistantActionsController(AdminActionService actions, AdminActionOptions options) : ControllerBase
{
    /// <summary>Admin pages the assistant may link to.</summary>
    [HttpGet("api/v1/agent/site-map")]
    [Authorize(Roles = "Admin")]
    public IActionResult SiteMap()
        => Ok(new
        {
            baseUrl = options.SiteUrl?.TrimEnd('/') ?? string.Empty,
            pages = string.IsNullOrWhiteSpace(options.SiteUrl) ? [] : AdminSiteMap.Pages
        });

    /// <summary>What can be prepared, with parameters and an example of each.</summary>
    [HttpGet("api/v1/agent/actions/catalog")]
    [Authorize(Roles = "Admin")]
    public IActionResult Catalog()
        => Ok(new
        {
            actions = actions.Enabled
                ? AdminActionCatalog.All.Values.Select(action => new
                {
                    name = action.Name,
                    title = action.Title,
                    tier = (int)action.Tier,
                    description = action.Description,
                    example = action.Example,
                    @params = action.Parameters.Select(parameter => new
                    {
                        name = parameter.Name,
                        type = parameter.Type,
                        required = parameter.Required,
                        description = parameter.Description,
                        @enum = parameter.Enum,
                        multiple = parameter.Multiple
                    })
                })
                : []
        });

    /// <summary>Works out one action without changing anything.</summary>
    /// <param name="action">A name from the catalog.</param>
    /// <param name="parameters">A JSON object with the action's parameters.</param>
    [HttpGet("api/v1/agent/actions/preview")]
    [Authorize(Roles = "Admin")]
    public Task<IActionResult> Preview(
        [FromQuery, Required, StringLength(64)] string action,
        [FromQuery(Name = "params"), StringLength(6000)] string? parameters,
        CancellationToken ct)
        => RunAsync(async bearer =>
        {
            var adminId = ActingAdmin()
                ?? throw new AdminActionException(StatusCodes.Status403Forbidden, "action_needs_admin",
                    "Không rõ quản trị viên nào đang yêu cầu nên không soạn được thao tác.");
            // Serialised by its runtime type: the three answers have different fields.
            return Ok((object)await actions.PreviewAsync(adminId, action, ParseParameters(parameters), bearer, ct));
        });

    /// <summary>Runs a preview the signed-in administrator has just confirmed.</summary>
    [HttpPost("api/v1/admin/assistant/actions/execute")]
    [Authorize(Policy = AdminAuditApi.Policy)]
    [RequestSizeLimit(4096)]
    [ProducesResponseType(typeof(AdminActionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> Execute([FromBody] ExecuteAssistantActionRequest request, CancellationToken ct)
        => RunAsync(async bearer => Ok(await actions.ExecuteAsync(AdminAuditApi.Actor(User)!.Value, request.PreviewToken, bearer, ct)));

    private async Task<IActionResult> RunAsync(Func<string, Task<IActionResult>> run)
    {
        const string scheme = "Bearer ";
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
        {
            return Unauthorized();
        }

        if (!actions.Enabled)
        {
            return Refuse(StatusCodes.Status503ServiceUnavailable, "actions_disabled", "Thao tác qua trợ lý chưa được bật.");
        }

        try
        {
            return await run(header[scheme.Length..].Trim());
        }
        catch (AdminActionException error)
        {
            return Refuse(error.Status, error.Code, error.Message);
        }
    }

    /// <summary>The assistant's token names the admin it works for; an administrator's own token is that admin.</summary>
    private Guid? ActingAdmin()
    {
        var claim = User.HasClaim(item => item.Type == AccessTokenDefaults.ScopeClaim)
            ? AccessTokenDefaults.ActorClaim
            : AccessTokenDefaults.SubjectClaim;
        return Guid.TryParse(User.FindFirst(claim)?.Value, out var id) && id != Guid.Empty ? id : null;
    }

    private static JsonObject? ParseParameters(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json) as JsonObject ?? throw AdminActionException.Invalid("params phải là một object JSON.");
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            throw AdminActionException.Invalid("params không phải JSON hợp lệ.");
        }
    }

    private ObjectResult Refuse(int status, string code, string message)
        => StatusCode(status, new { error = code, code, message });
}
