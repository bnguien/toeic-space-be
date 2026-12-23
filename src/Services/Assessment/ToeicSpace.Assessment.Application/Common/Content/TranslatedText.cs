using System.Text.RegularExpressions;

namespace ToeicSpace.Assessment.Application.Common.Content;

/// <summary>
/// Imported content stores the Vietnamese translation in the same column as the original:
/// passages after a <c>&lt;translation_split&gt;</c> marker, Part 3/4 transcripts after an <c>&lt;hr&gt;</c>.
/// The API returns the two halves separately so translations can be withheld from learners
/// (a Part 6 translation spells out the missing sentences).
/// </summary>
public static partial class TranslatedText
{
    public static string? PassageText(string? content)
        => Split(content, PassageSeparator()).Text;

    public static string? PassageTranslation(string? content)
        => Split(content, PassageSeparator()).Translation;

    public static string? TranscriptText(string? transcript)
        => Split(transcript, TranscriptSeparator()).Text;

    public static string? TranscriptTranslation(string? transcript)
        => Split(transcript, TranscriptSeparator()).Translation;

    public static bool HasPassageSeparator(string? content)
        => content != null && PassageSeparator().IsMatch(content);

    public static bool HasTranscriptSeparator(string? transcript)
        => transcript != null && TranscriptSeparator().IsMatch(transcript);

    // Older imports and internal callers already supply the combined value. A detail editor
    // sends both halves separately. Preserve the original markup on metadata-only edits.
    public static string? CombinePassage(string? text, string? translation, string? stored)
        => Combine(text, translation, stored, PassageSeparator(), "<translation_split>");

    public static string? CombineTranscript(string? text, string? translation, string? stored)
        => Combine(text, translation, stored, TranscriptSeparator(), "<hr>");

    private static string? Combine(string? text, string? translation, string? stored, Regex separator, string marker)
    {
        var original = NullIfBlank(text ?? string.Empty);
        var translated = NullIfBlank(translation ?? string.Empty);
        if (translated is null)
        {
            return original;
        }

        var previous = Split(stored, separator);
        return previous.Text == original && previous.Translation == translated
            ? stored
            : original + marker + translated;
    }

    private static (string? Text, string? Translation) Split(string? value, Regex separator)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (null, null);
        }

        var parts = separator.Split(value, count: 2);

        return parts.Length == 1
            ? (value.Trim(), null)
            : (NullIfBlank(parts[0]), NullIfBlank(LeadingBreaks().Replace(parts[1], string.Empty)));
    }

    private static string? NullIfBlank(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"<\s*translation_split\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex PassageSeparator();

    [GeneratedRegex(@"<\s*hr\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex TranscriptSeparator();

    [GeneratedRegex(@"^(\s|<\s*br\s*/?\s*>)+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingBreaks();
}
