using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ToeicSpace.Assessment.Application.Common.Content;
using ToeicSpace.Assessment.Application.DTOs.Auditing;
using ToeicSpace.Assessment.Domain.Entities;
using ToeicSpace.Assessment.Infrastructure.Messaging.Outbox;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.Auditing.DTOs;

namespace ToeicSpace.Assessment.Infrastructure.Persistence.Interceptors;

/// <summary>Capture historical identifiers and plain text in the same save as the bank change.</summary>
public sealed partial class ExamBankAuditProfile : AdminAuditProfile
{
    public ExamBankAuditProfile()
    {
        Track<ToeicPassage>([nameof(ToeicPassage.DeletedAt), nameof(ToeicPassage.OrderIndex),
            nameof(ToeicPassage.Part), nameof(ToeicPassage.PassageType), nameof(ToeicPassage.TestId),
            nameof(ToeicPassage.Title)], nameof(ToeicPassage.UpdatedAt));
        Track<ToeicPracticeSet>([nameof(ToeicPracticeSet.Code), nameof(ToeicPracticeSet.DeletedAt),
            nameof(ToeicPracticeSet.DurationMinutes), nameof(ToeicPracticeSet.Kind),
            nameof(ToeicPracticeSet.Level), nameof(ToeicPracticeSet.OrderIndex), nameof(ToeicPracticeSet.Part),
            nameof(ToeicPracticeSet.Status), nameof(ToeicPracticeSet.Title)], nameof(ToeicPracticeSet.UpdatedAt));
        Track<ToeicPracticeSetItem>([nameof(ToeicPracticeSetItem.PracticeSetId),
            nameof(ToeicPracticeSetItem.QuestionId), nameof(ToeicPracticeSetItem.OrderIndex)]);
        Track<ToeicQuestion>([nameof(ToeicQuestion.DeletedAt), nameof(ToeicQuestion.DifficultyLevel),
            nameof(ToeicQuestion.OrderIndex), nameof(ToeicQuestion.Part), nameof(ToeicQuestion.PassageId),
            nameof(ToeicQuestion.QuestionNumber), nameof(ToeicQuestion.Section), nameof(ToeicQuestion.Status),
            nameof(ToeicQuestion.TestId)], nameof(ToeicQuestion.UpdatedAt), nameof(ToeicQuestion.Version));
        Track<ToeicTest>([nameof(ToeicTest.Category), nameof(ToeicTest.Code), nameof(ToeicTest.DeletedAt),
            nameof(ToeicTest.DurationMinutes), nameof(ToeicTest.IsActive), nameof(ToeicTest.Status),
            nameof(ToeicTest.Title), nameof(ToeicTest.TotalQuestions), nameof(ToeicTest.Year)],
            nameof(ToeicTest.UpdatedAt));

        Exclude<PracticeAttemptState>();
        Exclude<ToeicAttempt>();
        Exclude<ToeicAttemptAnswer>();
        Exclude<ToeicAttemptQuestion>();
        Exclude<ToeicAttemptSnapshot>();
        Exclude<OutboxMessage>();
    }

    private const string Hidden = "[changed]";

    public override string Enrich(EntityEntry entry, string action, Dictionary<string, object?> before,
        Dictionary<string, object?> after, IReadOnlyList<EntityEntry> changes)
    {
        if (action == "Update")
        {
            if (after.TryGetValue(nameof(ToeicTest.DeletedAt), out var deletedAt))
                action = deletedAt is null ? "Restore" : "Delete";
            else if (after.ContainsKey(nameof(ToeicTest.Status)))
                action = "ChangeStatus";
        }

        // Equal values identify the target but do not appear in the UI's changed fields.
        void Include(params string[] names)
        {
            foreach (var name in names)
            {
                var property = entry.Property(name);
                if (entry.State != EntityState.Added) before[name] = property.OriginalValue;
                if (entry.State != EntityState.Deleted) after[name] = property.CurrentValue;
            }
        }

        // Only explicitly selected text fields may replace the interceptor's marker.
        void Compare(string field, Func<string?, string?>? extract = null, string? label = null)
        {
            if (entry.State == EntityState.Modified && !after.ContainsKey(field)) return;
            var property = entry.Property(field);
            var oldText = entry.State == EntityState.Added ? null : property.OriginalValue as string;
            var newText = entry.State == EntityState.Deleted ? null : property.CurrentValue as string;
            if (extract != null)
            {
                oldText = extract(oldText);
                newText = extract(newText);
            }
            var key = label ?? field;
            if (oldText == newText)
            {
                after.Remove(key);
                return;
            }
            var left = PlainText(oldText);
            var right = PlainText(newText);
            if (left == Hidden || right == Hidden || left == right)
            {
                after[key] = Hidden;
                return;
            }
            if (entry.State != EntityState.Added) before[key] = left;
            if (entry.State != EntityState.Deleted) after[key] = right;
        }

        switch (entry.Entity)
        {
            case ToeicTest test:
                Include(nameof(test.Code), nameof(test.Title));
                Compare(nameof(test.Description));
                if (action == "Delete")
                {
                    CountDependants<ToeicQuestion>(changes, test.Id, after, "Questions");
                    CountDependants<ToeicPassage>(changes, test.Id, after, "Passages");
                }
                break;

            case ToeicQuestion question:
                Include(nameof(question.Part), nameof(question.TestId), nameof(question.PassageId),
                    nameof(question.QuestionNumber), nameof(question.Version), nameof(question.PreferAiExplanation),
                    nameof(question.Section), nameof(question.DifficultyLevel), nameof(question.Status),
                    nameof(question.OrderIndex));
                Compare(nameof(question.QuestionText));
                Compare(nameof(question.Explanation));
                Compare(nameof(question.Topic));
                Compare(nameof(question.OptionA));
                Compare(nameof(question.OptionB));
                Compare(nameof(question.OptionC));
                Compare(nameof(question.OptionD));
                Compare(nameof(question.Transcript), TranslatedText.TranscriptTranslation, "TranscriptTranslation");
                Compare(nameof(question.Transcript), TranslatedText.TranscriptText);
                // Context is not itself a change. Keep a short prompt even for status-only edits.
                var preview = Preview(question.QuestionText, question.Transcript);
                after["QuestionPreview"] = preview;
                if (entry.State == EntityState.Modified && !after.ContainsKey(nameof(question.Topic)))
                    before[nameof(question.Topic)] = after[nameof(question.Topic)] = PlainText(question.Topic);
                if (action == "Delete")
                    after["RemovedPracticeSetLinks"] = changes.Count(item => item.State == EntityState.Deleted
                        && item.Entity is ToeicPracticeSetItem link && link.QuestionId == question.Id);
                break;

            case ToeicPassage passage:
                Include(nameof(passage.Part), nameof(passage.TestId), nameof(passage.Title), nameof(passage.OrderIndex));
                Compare(nameof(passage.Content), TranslatedText.PassageTranslation, "ContentTranslation");
                Compare(nameof(passage.Content), TranslatedText.PassageText);
                Compare(nameof(passage.Transcript));
                break;

            default:
                return action;
        }

        RedactLinks(before);
        RedactLinks(after);
        if (action == "Update" && before.GetValueOrDefault("TestId") is Guid &&
            after.TryGetValue("TestId", out var testId) && testId is null)
            return "DetachFromTest";
        return action;
    }

    private static void CountDependants<T>(IReadOnlyList<EntityEntry> changes, Guid testId,
        Dictionary<string, object?> after, string label)
    {
        var removed = 0;
        var retained = 0;
        foreach (var child in changes)
        {
            if (child.Entity is not T || child.State != EntityState.Modified ||
                child.Property("TestId").OriginalValue is not Guid owner || owner != testId) continue;
            if (child.Property("DeletedAt").CurrentValue != null) removed++;
            else if (child.Property("TestId").CurrentValue == null) retained++;
        }
        after[label + "Deleted"] = removed;
        after[label + "Retained"] = retained;
    }

    private static string? Preview(string? question, string? transcript)
    {
        var prompt = PlainText(question, 240);
        if (prompt is null or Hidden)
            prompt = PlainText(TranslatedText.TranscriptText(transcript), 240);
        return prompt == Hidden ? null : prompt;
    }

    private static string? PlainText(string? value, int limit = 4000)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = WebUtility.HtmlDecode(Tags().Replace(value, " ")).Trim();
        if (text.Length == 0 || text.Contains('<') || Sensitive().IsMatch(text)) return Hidden;
        if (text.Length <= limit) return text;
        var end = char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
        return text[..end] + "…";
    }

    [GeneratedRegex(@"</?[a-zA-Z][^>]*>", RegexOptions.NonBacktracking)]
    private static partial Regex Tags();

    [GeneratedRegex(@"(?i)://|www\.|//|\b(?:bearer\s+|data:|token=|signature=|x-amz-|x-goog-|password=|cookie:)|[?&]\w+=", RegexOptions.NonBacktracking)]
    private static partial Regex Sensitive();

    // Imported titles can contain HTML or embedded media links. Never copy those values.
    private static void RedactLinks(Dictionary<string, object?> snapshot)
    {
        foreach (var field in new[] { "Code", "Title", "Category", "PassageType" })
        {
            if (snapshot.GetValueOrDefault(field) is string value && IsUnsafeLabel(value))
                snapshot[field] = Hidden;
        }
    }

    private static bool IsUnsafeLabel(string value) =>
        value.Contains('<') || Sensitive().IsMatch(value);

    public override async Task<List<AdminAuditSummaryDto>> SummariesAsync(
        IQueryable<AdminAuditEntry> window, CancellationToken ct)
    {
        // Keep only the labels in memory while reading the page, not all its text snapshots.
        var rows = window.Select(x => new
        {
            x.Id, x.OccurredAt, x.ActorId, x.EntityType, x.EntityId, x.Action,
            Snapshot = x.EntityType == nameof(ToeicQuestion) || x.EntityType == nameof(ToeicTest) ||
                x.EntityType == nameof(ToeicPassage) ? x.NewValue : null
        });
        var summaries = new List<AdminAuditSummaryDto>();
        await foreach (var row in rows.AsAsyncEnumerable().WithCancellation(ct))
            summaries.Add(new AdminAuditSummaryDto(row.Id, row.OccurredAt, row.ActorId, row.EntityType,
                row.EntityId, row.Action, EntityName(row.EntityType, row.Snapshot)));
        return summaries;
    }

    // Old journals may contain nothing but a marker. Never use live data as either side of a diff.
    public override async Task<object?> CurrentContextAsync(DbContext db, AdminAuditEntry entry, CancellationToken ct)
    {
        if (entry.EntityType != nameof(ToeicQuestion) || !Guid.TryParse(entry.EntityId, out var id))
            return null;

        // An old explanation-only log cannot supply the original text. Offer a separately
        // labelled current explanation only for those legacy rows.
        var legacyExplanation = IsLegacyExplanation(entry.NewValue);
        var question = await db.Set<ToeicQuestion>().IgnoreQueryFilters().AsNoTracking()
            .Where(q => q.Id == id)
            .Select(q => new
            {
                q.Part, q.QuestionNumber, q.TestId, q.PassageId, q.QuestionText,
                Transcript = q.QuestionText == null || q.QuestionText == "" ? q.Transcript : null,
                Explanation = legacyExplanation ? q.Explanation : null,
                q.Version, q.DeletedAt,
                TestCode = q.Test == null ? null : q.Test.Code,
                TestTitle = q.Test == null ? null : q.Test.Title,
                PassageTitle = q.Passage == null ? null : q.Passage.Title
            }).SingleOrDefaultAsync(ct);
        if (question is null) return null;
        return new QuestionAuditContextDto(
            question.Part.ToString(), question.QuestionNumber, question.TestId, question.PassageId,
            question.Version, question.DeletedAt != null, Preview(question.QuestionText, question.Transcript),
            PlainText(question.Explanation), PlainText(question.TestCode), PlainText(question.TestTitle),
            PlainText(question.PassageTitle));
    }

    private static bool IsLegacyExplanation(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.Contains(Hidden, StringComparison.Ordinal)) return false;
        try
        {
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object && !root.TryGetProperty("QuestionPreview", out _) &&
                root.TryGetProperty("Explanation", out var field) &&
                field.ValueKind == JsonValueKind.String && field.GetString() == Hidden;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public string? EntityName(string entityType, string? newValue)
    {
        if (string.IsNullOrEmpty(newValue) ||
            entityType is not (nameof(ToeicTest) or nameof(ToeicQuestion) or nameof(ToeicPassage))) return null;

        try
        {
            using var document = JsonDocument.Parse(newValue);
            var snapshot = document.RootElement;
            if (snapshot.ValueKind != JsonValueKind.Object) return null;

            string? Read(string key)
            {
                if (!snapshot.TryGetProperty(key, out var field) ||
                    field.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)) return null;
                var value = field.ToString();
                return string.IsNullOrWhiteSpace(value) || value == Hidden || IsUnsafeLabel(value) ? null : value;
            }

            var part = Read("Part")?.Replace("Part", "Part ");
            var number = Read("QuestionNumber");
            string?[] parts = entityType switch
            {
                nameof(ToeicTest) => [Read("Code"), Read("Title")],
                nameof(ToeicQuestion) => [part, number == null ? null : "#" + number],
                _ => [part, Read("Title") ?? Read("PassageType")]
            };
            var label = string.Join(" · ", parts.Where(value => value != null));
            return label.Length == 0 ? null : label;
        }
        catch (JsonException)
        {
            // Old entries without a usable snapshot still have an entity ID.
            return null;
        }
    }
}
