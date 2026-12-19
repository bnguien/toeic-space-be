using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ToeicSpace.BuildingBlocks.Auditing;

// Add the journal entries to the same SaveChanges as the mutations. Never capture
// HTTP bodies, credentials, raw lesson content, answer keys, media links or outbox rows.
// Only a service profile may substitute approved plain text for a change marker.
public sealed class AdminAuditInterceptor(IHttpContextAccessor accessor, IAdminAuditProfile? profile = null)
    : SaveChangesInterceptor
{
    // Reordering puts rows outside the unique index range, then reloads them before SaveChanges.
    private readonly Dictionary<(DbContext, string, Guid), int> shifts = new();

    public void NoteOrderShift(DbContext db, string entity, Guid parent, int offset) =>
        shifts[(db, entity, parent)] = offset;

    private object? Original(DbContext db, EntityEntry entry, PropertyEntry property)
    {
        var type = entry.Metadata.ClrType.Name;
        if (property.Metadata.Name == "SortOrder" && entry.State == EntityState.Modified &&
            (type is "CourseModule" or "Lesson") && property.OriginalValue is int order &&
            entry.Property(type == "Lesson" ? "ModuleId" : "CourseId").CurrentValue is Guid parent &&
            shifts.TryGetValue((db, type, parent), out var offset))
            return order - offset;
        return property.OriginalValue;
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        shifts.Clear();
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        shifts.Clear();
        return ValueTask.FromResult(result);
    }

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };
    private static readonly HashSet<string> Entities =
    [
        "TeacherApplication", "SystemSettings",
        "User", "ToeicTest", "ToeicQuestion", "ToeicPassage", "ToeicPracticeSet", "ToeicPracticeSetItem",
        "Class", "ClassInstructor", "ClassEnrollment", "Center", "Room", "ClassSchedule", "ClassSession",
        "AttendanceRecord", "ClassAssignment", "ClassroomMaterial", "GradebookPublication", "GradebookReminder",
        "ClassPost", "ClassPostReply", "ClassPostReaction", "ClassPostAttachment", "AssignmentStudentResult",
        "InstantMeeting", "SessionMeetProvisioning",
        "Course", "CourseModule", "Lesson", "LessonResource", "LessonVideo", "CoursePromotion", "Coupon"
    ];
    private static readonly HashSet<string> Fields =
    [
        "AllowEmailRegistration", "AllowTeacherApplications", "ReviewedBy", "ReviewedAt",
        "FullName", "Role", "Status", "DeletedAt", "Code", "Name", "Title", "Category", "Level", "Year",
        "IsActive", "IsDeleted", "IsFreePreview", "PublishedAt", "Price", "OriginalPrice", "Capacity",
        "StartDate", "EndDate", "MaxStudents", "StartAt", "EndAt", "RoomId", "DefaultRoomId", "Mode",
        "TeacherId", "ClassId", "ClassSessionId", "StudentId", "AssignmentId", "AssignedAt", "UnassignedAt", "WithdrawnAt",
        "DaysOfWeek", "StartTime", "EndTime", "TimeZoneId", "EffectiveFrom", "EffectiveTo", "ExcludeDates",
        "PostId", "IsPinned", "AllowReplies", "Kind", "Section", "TotalQuestions",
        "CourseId", "ModuleId", "LessonId", "SortOrder", "OrderIndex", "DurationMinutes", "Part", "TestId",
        "PassageId", "PassageType", "QuestionId", "PracticeSetId", "QuestionNumber", "DifficultyLevel",
        "DiscountType", "DiscountValue", "MinimumOrderAmount", "MaximumDiscountAmount", "ExpiresAt",
        "UsageLimit", "PerUserLimit", "ApplicableCourseIds", "CourseIds"
    ];

    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Capture(data.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(data.Context);
        return ValueTask.FromResult(result);
    }

    private void Capture(DbContext? db)
    {
        var http = accessor.HttpContext;
        if (db is null || http is null || AdminAuditApi.Actor(http.User) is not Guid actor ||
            http.Request.Method is not ("POST" or "PUT" or "PATCH" or "DELETE")) return;

        var controller = http.Request.RouteValues["controller"]?.ToString();
        if (controller is null) return;
        // A failed/cancelled save leaves its Added rows tracked. Regenerate only the
        // automatic rows on retry, preserving explicit bulk entries.
        var changes = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        foreach (var pending in changes)
            if (pending.State == EntityState.Added && pending.Entity is AdminAuditEntry { FromTracker: true })
                pending.State = EntityState.Detached;

        // A single import can touch thousands of auto-increment rows. Audit the batch,
        // not each vocabulary word or subtitle (and never store temporary EF keys).
        if (controller is "AdminVocabulary" or "AdminGrammar" or "AdminNews" or "AdminVideos" or "AdminDictation")
        {
            var rows = changes.Where(e => e.Metadata.ClrType.Namespace?.Contains(".Content.Domain.") == true)
                .GroupBy(e => e.Metadata.ClrType.Name).ToDictionary(g => g.Key, g => g.Count());
            if (rows.Count > 0)
                db.Add(new AdminAuditEntry
                {
                    FromTracker = true, ActorId = actor, EntityType = controller[5..], EntityId = http.TraceIdentifier,
                    Action = "Import", NewValue = JsonSerializer.Serialize(rows)
                });
            return;
        }

        foreach (var entry in changes)
        {
            var type = entry.Metadata.ClrType.Name;
            if (!Entities.Contains(type) ||
                (type == "User" && controller is not ("AdminUsers" or "AdminManagement"))) continue;
            var key = entry.Metadata.FindPrimaryKey();
            if (key is null) continue;
            var id = string.Join("/", key.Properties.Select(p => entry.Property(p.Name).CurrentValue));
            var before = new Dictionary<string, object?>();
            var after = new Dictionary<string, object?>();
            foreach (var property in entry.Properties)
            {
                var name = property.Metadata.Name;
                var original = Original(db, entry, property);
                if (entry.State == EntityState.Modified && (!property.IsModified ||
                    property.Metadata.GetValueComparer().Equals(original, property.CurrentValue))) continue;
                if (Fields.Contains(name) || (type == "TeacherApplication" && name == "UserId") ||
                    (type == "SystemSettings" && name == "TeacherInstructions"))
                {
                    if (entry.State != EntityState.Added) before[name] = original;
                    if (entry.State != EntityState.Deleted) after[name] = property.CurrentValue;
                }
                else if (entry.State == EntityState.Modified &&
                    name is not ("Version" or "UpdatedAt" or "UpdatedBy" or "ModifiedAt" or "ModifiedBy"))
                {
                    // Record that a field changed without copying its sensitive contents.
                    after[name] = "[changed]";
                }
            }
            if (entry.State == EntityState.Modified && after.Count == 0) continue;
            var action = ActionFor(entry, after);
            if (profile is not null)
                action = profile.Enrich(entry, action, before, after, changes);
            db.Add(new AdminAuditEntry
            {
                FromTracker = true, ActorId = actor, EntityType = type, EntityId = id, Action = action,
                Reason = action == "Suspend" ? http.Items[AdminAuditApi.ReasonKey] as string : null,
                PreviousValue = before.Count == 0 ? null : JsonSerializer.Serialize(before, Json),
                NewValue = after.Count == 0 ? null : JsonSerializer.Serialize(after, Json)
            });
        }
    }

    private static string ActionFor(EntityEntry entry, Dictionary<string, object?> after)
    {
        if (entry.State == EntityState.Added) return "Create";
        if (entry.State == EntityState.Deleted) return "Delete";
        if (after.TryGetValue("DeletedAt", out var time)) return time is null ? "Restore" : "Delete";
        if (after.TryGetValue("IsDeleted", out var deleted)) return deleted is true ? "Delete" : "Restore";
        if (after.ContainsKey("Role")) return "ChangeRole";
        if (after.TryGetValue("Status", out var status))
            return entry.Metadata.ClrType.Name == "User"
                ? (status?.ToString() == "Suspended" ? "Suspend" : "Activate")
                : "ChangeStatus";
        return "Update";
    }
}
