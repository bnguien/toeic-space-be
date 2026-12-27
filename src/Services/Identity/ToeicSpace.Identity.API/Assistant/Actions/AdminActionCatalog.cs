using ToeicSpace.Identity.API.Assistant.Actions.Definitions;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>Everything the assistant may prepare for an admin. Anything not listed here does not exist for it.</summary>
public static class AdminActionCatalog
{
    public static IReadOnlyDictionary<string, AdminActionDefinition> All { get; } =
        AccountActions.All()
            .Concat(ClassActions.All())
            .Concat(SessionActions.All())
            .Concat(CommerceActions.All())
            .Concat(ExamActions.All())
            .ToDictionary(action => action.Name, StringComparer.Ordinal);
}
