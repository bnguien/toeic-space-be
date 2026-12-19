using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Text.Json;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.NotificationOutbox;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Content.Domain.Entities;

namespace ToeicSpace.Content.Infrastructure.Persistence.Interceptors;

public sealed class ContentAuditProfile : AdminAuditProfile
{
    public ContentAuditProfile()
    {
        Track<Course>([nameof(Course.Capacity), nameof(Course.Code), nameof(Course.Level), nameof(Course.Price),
            nameof(Course.PublishedAt), nameof(Course.Status), nameof(Course.TeacherId), nameof(Course.Title)],
            nameof(Course.UpdatedAt), nameof(Course.Version));
        Track<CourseModule>([nameof(CourseModule.CourseId), nameof(CourseModule.SortOrder),
            nameof(CourseModule.Title)], nameof(CourseModule.UpdatedAt));
        Track<CoursePromotion>([nameof(CoursePromotion.CourseIds), nameof(CoursePromotion.DiscountType),
            nameof(CoursePromotion.DiscountValue), nameof(CoursePromotion.ExpiresAt),
            nameof(CoursePromotion.IsActive), nameof(CoursePromotion.MaximumDiscountAmount),
            nameof(CoursePromotion.Name), nameof(CoursePromotion.StartAt), nameof(CoursePromotion.UsageLimit)]);
        Track<Lesson>([nameof(Lesson.IsFreePreview), nameof(Lesson.ModuleId), nameof(Lesson.SortOrder),
            nameof(Lesson.Status), nameof(Lesson.Title)], nameof(Lesson.UpdatedAt));
        Track<LessonResource>([nameof(LessonResource.LessonId)]);
        Track<LessonVideo>([nameof(LessonVideo.LessonId), nameof(LessonVideo.SortOrder)]);

        Exclude<PendingNotification>();
        Exclude<LmsOutboxMessage>();
        Exclude<CourseEnrollment>();
        Exclude<CourseSlotReservation>();
        Exclude<DictationCourse>();
        Exclude<DictationItem>();
        Exclude<DictationLearnerState>();
        Exclude<DictationProgress>();
        Exclude<GrammarAttempt>();
        Exclude<GrammarComment>();
        Exclude<GrammarCommentLike>();
        Exclude<GrammarDocument>();
        Exclude<GrammarLearnerState>();
        Exclude<GrammarLessonProgress>();
        Exclude<GrammarQuestionResult>();
        Exclude<LearnerVocabularyPreferences>();
        Exclude<LearnerWordProgress>();
        Exclude<LessonUpload>();
        Exclude<NewsArticle>();
        Exclude<NewsReading>();
        Exclude<PromotionReservation>();
        Exclude<ReelBackground>();
        Exclude<SavedWord>();
        Exclude<StudySession>();
        Exclude<ThumbnailUpload>();
        Exclude<VideoCatalogItem>();
        Exclude<VideoLearnerState>();
        Exclude<VideoSubtitle>();
        Exclude<VideoWatch>();
        Exclude<VocabularyFolder>();
        Exclude<VocabularySet>();
        Exclude<VocabularySetWord>();
        Exclude<VocabularyStage>();
        Exclude<VocabularyWord>();
        Exclude<WordGlossCacheEntry>();
        Exclude<WordReviewLog>();
    }

    // The reorder repositories temporarily shift sort keys outside the unique index range.
    private readonly Dictionary<(DbContext, Type, Guid), int> shifts = new();

    public void NoteOrderShift<T>(ContentDbContext db, Guid parent, int offset) =>
        shifts[(db, typeof(T), parent)] = offset;

    public override object? OriginalValue(PropertyEntry property)
    {
        var entry = property.EntityEntry;
        if (entry.State != EntityState.Modified || property.Metadata.Name != nameof(Lesson.SortOrder) ||
            property.OriginalValue is not int order) return property.OriginalValue;

        Guid? parent = entry.Entity switch
        {
            CourseModule module => module.CourseId,
            Lesson lesson => lesson.ModuleId,
            _ => null
        };
        return parent.HasValue && shifts.TryGetValue((entry.Context, entry.Metadata.ClrType, parent.Value), out var offset)
            ? order - offset : order;
    }

    public override void Saved() => shifts.Clear();

    public override string Enrich(EntityEntry entry, string action, Dictionary<string, object?> before,
        Dictionary<string, object?> after, IReadOnlyList<EntityEntry> changes) =>
        action == "Update" && after.ContainsKey(nameof(Course.Status)) ? "ChangeStatus" : action;

    public override AdminAuditEntry? Batch(HttpContext request, Guid actor, IReadOnlyList<EntityEntry> changes)
    {
        var import = request.GetEndpoint()?.Metadata.GetMetadata<AuditImportAttribute>();
        if (import is null) return null;

        // Import keys can be temporary. Only record counts for the domain rows in this save.
        var rows = changes.Where(e => e.Metadata.ClrType.Assembly == typeof(Course).Assembly)
            .GroupBy(e => e.Metadata.ClrType.Name).ToDictionary(g => g.Key, g => g.Count());
        return rows.Count == 0 ? null : new AdminAuditEntry
        {
            ActorId = actor, EntityType = import.Category, EntityId = request.TraceIdentifier,
            Action = "Import", NewValue = JsonSerializer.Serialize(rows)
        };
    }
}
