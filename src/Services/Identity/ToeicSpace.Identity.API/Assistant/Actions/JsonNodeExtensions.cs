using System.Globalization;
using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>Reads fields of a service answer without a copy of each service's DTOs.</summary>
internal static class JsonNodeExtensions
{
    public static string? Text(this JsonNode? node, string name) => node?[name]?.ToString();

    public static string Id(this JsonNode? node) => node.Text("id") ?? throw new InvalidOperationException("The answer has no id.");

    public static bool Flag(this JsonNode? node, string name) => node?[name] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    public static int Count(this JsonNode? node, string name) => node?[name] is JsonValue value && value.TryGetValue<int>(out var count) ? count : 0;

    public static decimal? Amount(this JsonNode? node, string name)
        => node?[name] is JsonValue value && value.TryGetValue<decimal>(out var amount) ? amount : null;

    public static DateTime? Utc(this JsonNode? node, string name)
        => DateTime.TryParse(node.Text(name), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var moment) ? moment : null;

    public static IReadOnlyList<JsonNode> Items(this JsonNode? node)
        => ((node as JsonArray) ?? node?["items"] as JsonArray)?.OfType<JsonNode>().ToList() ?? [];

    public static JsonNode? Copy(this JsonNode? node, string name) => node?[name]?.DeepClone();
}
