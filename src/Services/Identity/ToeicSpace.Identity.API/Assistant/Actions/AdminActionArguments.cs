using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ToeicSpace.Identity.API.Assistant.Actions;

/// <summary>
/// The parameters of one action. The assistant copies them from what the admin typed, so numbers, money and dates are
/// accepted the way people write them ("500k", "31/12/2026"). Planners pin what they resolved (a name becomes an id), so
/// running the plan again after the confirmation targets exactly what the admin saw.
/// </summary>
public sealed partial class AdminActionArguments
{
    private const int MaxTextLength = 2000;

    /// <summary>Vietnam has no daylight saving time.</summary>
    private static readonly TimeSpan LocalOffset = TimeSpan.FromHours(7);

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy", "d/M/yy"];

    private readonly JsonObject _values;

    private AdminActionArguments(JsonObject values) => _values = values;

    public static AdminActionArguments Parse(AdminActionDefinition action, JsonObject? raw)
    {
        var values = new JsonObject();
        foreach (var (name, value) in raw ?? [])
        {
            if (action.Parameters.All(parameter => parameter.Name != name))
            {
                throw AdminActionException.Invalid($"Thao tác \"{action.Title}\" không có tham số \"{name}\".");
            }

            if (AsText(value) is { Length: > 0 } text)
            {
                values[name] = text.Length <= MaxTextLength
                    ? text
                    : throw AdminActionException.Invalid($"Tham số \"{name}\" quá dài.");
            }
        }

        foreach (var parameter in action.Parameters)
        {
            if (parameter.Required && !values.ContainsKey(parameter.Name))
            {
                throw new AdminActionException(StatusCodes.Status400BadRequest, "action_param_required",
                    $"Còn thiếu: {parameter.Description}.");
            }

            if (parameter.Enum is { } allowed && values[parameter.Name]?.GetValue<string>() is { } chosen
                && !allowed.Contains(chosen, StringComparer.OrdinalIgnoreCase))
            {
                throw AdminActionException.Invalid(
                    $"\"{chosen}\" không hợp lệ cho \"{parameter.Name}\". Chọn một trong: {string.Join(", ", allowed)}.");
            }
        }

        return new AdminActionArguments(values);
    }

    public JsonObject ToJson() => (JsonObject)_values.DeepClone();

    public void Pin(string name, string value) => _values[name] = value;

    public string? Text(string name) => _values[name]?.GetValue<string>();

    public string RequiredText(string name) => Text(name) ?? throw AdminActionException.Invalid($"Còn thiếu \"{name}\".");

    /// <summary>A list written as "a, b và c" or with one item per line.</summary>
    public IReadOnlyList<string> List(string name)
        => ListSeparator().Split(Text(name) ?? string.Empty)
            .Select(item => item.Trim())
            .Where(item => item.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public int? Integer(string name, int min, int max)
    {
        if (Text(name) is not { } text)
        {
            return null;
        }

        return int.TryParse(text.Replace(".", "").Replace(",", ""), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= min && number <= max
                ? number
                : throw AdminActionException.Invalid($"\"{name}\" phải là số từ {min} đến {max}.");
    }

    public decimal? Percent(string name)
    {
        if (Text(name) is not { } text)
        {
            return null;
        }

        return decimal.TryParse(text.TrimEnd('%', ' ').Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var number) && number is > 0 and <= 100 && decimal.Round(number, 2) == number
            ? number
            : throw AdminActionException.Invalid($"\"{name}\" phải là phần trăm từ 0 đến 100.");
    }

    /// <summary>Whole đồng: "500000", "500.000đ", "500k", "1,5tr".</summary>
    public decimal? Money(string name)
    {
        if (Text(name) is not { } text)
        {
            return null;
        }

        var match = MoneyPattern().Match(text.Trim().ToLowerInvariant());
        if (match.Success)
        {
            var unit = match.Groups["unit"].Value switch
            {
                "k" or "nghìn" or "ngàn" => 1_000m,
                "tr" or "triệu" or "m" or "củ" => 1_000_000m,
                _ => 1m
            };
            var digits = match.Groups["number"].Value;
            // Without a unit, dots and commas group thousands; with one they are a decimal mark.
            digits = unit == 1m || ThousandsGroups().IsMatch(digits)
                ? digits.Replace(".", "").Replace(",", "")
                : digits.Replace(',', '.');
            if (decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                && Tail(match.Groups["tail"].Value) is var tail && (tail == 0 || number == decimal.Truncate(number))
                && (number + tail) * unit is var amount && amount <= 1_000_000_000m && amount == decimal.Truncate(amount))
            {
                return amount;
            }
        }

        throw AdminActionException.Invalid($"\"{name}\" phải là số tiền, ví dụ 500000 hoặc 500k.");
    }

    /// <summary>What follows the unit is a fraction of it: "1tr5" is 1.5 million, "1tr250" is 1.25 million.</summary>
    private static decimal Tail(string text) => text switch
    {
        "" => 0,
        "rưỡi" => 0.5m,
        _ => decimal.Parse($"0.{text}", CultureInfo.InvariantCulture)
    };

    public DateOnly? Date(string name)
    {
        if (Text(name) is not { } text)
        {
            return null;
        }

        return DateOnly.TryParseExact(text.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw AdminActionException.Invalid($"\"{name}\" phải là ngày, ví dụ 2026-12-31.");
    }

    public DateOnly RequiredDate(string name) => Date(name) ?? throw AdminActionException.Invalid($"Còn thiếu \"{name}\".");

    /// <summary>"19:30", "19h30", "19h".</summary>
    public TimeOnly? Time(string name)
    {
        if (Text(name) is not { } text)
        {
            return null;
        }

        if (SameTimePattern().IsMatch(text))
        {
            return null;
        }

        var match = TimePattern().Match(text.Trim().ToLowerInvariant());
        return match.Success
            && int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture) is var hour and < 24
            && (match.Groups["m"].Success ? int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture) : 0) is var minute and < 60
                ? new TimeOnly(hour, minute)
                : throw AdminActionException.Invalid($"\"{name}\" phải là giờ, ví dụ 19:30.");
    }

    public static DateTime ToUtc(DateOnly date, TimeOnly time)
        => new DateTimeOffset(date.ToDateTime(time), LocalOffset).UtcDateTime;

    public static DateTimeOffset ToLocal(DateTime utc)
        => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(LocalOffset);

    private static string? AsText(JsonNode? value) => value switch
    {
        null => null,
        JsonArray items => string.Join(", ", items.Select(AsText).Where(item => !string.IsNullOrWhiteSpace(item))),
        JsonValue scalar when scalar.GetValueKind() == JsonValueKind.String => scalar.GetValue<string>().Trim(),
        JsonValue scalar => scalar.ToJsonString(),
        _ => throw AdminActionException.Invalid("Tham số phải là chữ, số hoặc danh sách.")
    };

    [GeneratedRegex(@"\s*[,;\n]\s*|\s+và\s+", RegexOptions.IgnoreCase)]
    private static partial Regex ListSeparator();

    [GeneratedRegex(@"^(?<number>\d+(?:[.,]\d+)*)\s*(?:(?<unit>k|nghìn|ngàn|triệu|tr|m|củ)(?:\s*(?<tail>\d{1,3}|rưỡi)k?)?)?\s*(?:đ|đồng|vnd|vnđ)?$")]
    private static partial Regex MoneyPattern();

    [GeneratedRegex(@"^\d{1,3}(?:[.,]\d{3})+$")]
    private static partial Regex ThousandsGroups();

    [GeneratedRegex(@"^(?<h>\d{1,2})(?:[:h](?<m>\d{2})?)?$")]
    private static partial Regex TimePattern();

    /// <summary>"cùng giờ", "giờ cũ", "giữ nguyên": the time does not change.</summary>
    [GeneratedRegex(@"\b(cùng|giữ|như|vẫn|nguyên)\b|\bcũ\b", RegexOptions.IgnoreCase)]
    private static partial Regex SameTimePattern();
}
