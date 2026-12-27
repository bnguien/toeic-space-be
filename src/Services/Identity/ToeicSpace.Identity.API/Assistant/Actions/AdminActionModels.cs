using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>
/// How much care an action needs. <see cref="Light"/> and <see cref="Careful"/> are prepared by the assistant and run
/// after the admin confirms; <see cref="OnPage"/> is only ever done on its own page, the assistant hands over the link.
/// </summary>
public enum AdminActionTier
{
    Light = 1,
    Careful = 2,
    OnPage = 3
}

public sealed record AdminActionParameter(
    string Name,
    string Description,
    bool Required = false,
    string Type = "string",
    IReadOnlyList<string>? Enum = null,
    bool Multiple = false);

/// <summary>One line of the confirmation card. Values are already formatted for display.</summary>
public sealed record AdminActionChange(string Entity, string? Id, string Field, string? Before, string? After);

/// <summary>A call to a TOEIC Space service, relative to the gateway (e.g. <c>classroom/api/v1/classes</c>).</summary>
public sealed record AdminApiRequest(HttpMethod Method, string Path, JsonObject? Body = null);

/// <summary>The action (with its parameters) that puts things back.</summary>
public sealed record AdminActionUndo(string Action, JsonObject Parameters);

/// <summary>What an action will do, worked out from the current data. Nothing has changed yet.</summary>
public sealed record AdminActionPlan(
    string Summary,
    AdminApiRequest Request,
    IReadOnlyList<AdminActionChange> Changes)
{
    public int Affected { get; init; } = 1;

    public AdminActionUndo? Undo { get; init; }

    /// <summary>A second call that needs the first answer (create a class, then assign its teacher).</summary>
    public Func<JsonNode?, AdminApiRequest?>? FollowUp { get; init; }

    /// <summary>Admin page that shows the result.</summary>
    public string? Page { get; init; }
}

public sealed record AdminActionRedirect(string Path, string Title);

/// <summary>One thing the assistant may prepare. Exactly one of <see cref="Plan"/> and <see cref="Redirect"/> is set.</summary>
public sealed record AdminActionDefinition(
    string Name,
    string Title,
    AdminActionTier Tier,
    string Description,
    IReadOnlyList<AdminActionParameter> Parameters,
    string Example)
{
    public Func<AdminActionContext, CancellationToken, Task<AdminActionPlan>>? Plan { get; init; }

    public Func<AdminActionContext, CancellationToken, Task<AdminActionRedirect>>? Redirect { get; init; }
}

public sealed record AdminActionCandidate(string Id, string Label);

/// <summary>A refusal the assistant or the admin can act on. The message is shown as is.</summary>
public class AdminActionException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;

    public string Code { get; } = code;

    public static AdminActionException Invalid(string message) => new(StatusCodes.Status400BadRequest, "action_param_invalid", message);

    public static AdminActionException NotFound(string message) => new(StatusCodes.Status404NotFound, "not_found", message);

    public static AdminActionException NothingToDo(string message) => new(StatusCodes.Status409Conflict, "action_nothing_to_do", message);
}

/// <summary>Free text matched several things: the assistant asks which one.</summary>
public sealed class AmbiguousTargetException(string message, IReadOnlyList<AdminActionCandidate> candidates) : Exception(message)
{
    public IReadOnlyList<AdminActionCandidate> Candidates { get; } = candidates;
}
