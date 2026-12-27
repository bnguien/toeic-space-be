using Microsoft.EntityFrameworkCore.ChangeTracking;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.NotificationOutbox;
using ToeicSpace.BuildingBlocks.Persistence;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Interceptors;

public sealed class ClassroomAuditProfile : AdminAuditProfile
{
    public ClassroomAuditProfile()
    {
        Track<AssignmentStudentResult>([nameof(AssignmentStudentResult.AssignmentId),
            nameof(AssignmentStudentResult.StudentId)]);
        Track<AttendanceRecord>([nameof(AttendanceRecord.ClassSessionId), nameof(AttendanceRecord.Status),
            nameof(AttendanceRecord.StudentId)], nameof(AttendanceRecord.UpdatedAt));
        Track<Center>([nameof(Center.Name), nameof(Center.Status), nameof(Center.TimeZoneId)],
            nameof(Center.UpdatedAt));
        Track<Class>([nameof(Class.Code), nameof(Class.DefaultRoomId), nameof(Class.EndDate),
            nameof(Class.MaxStudents), nameof(Class.Name), nameof(Class.StartDate), nameof(Class.Status)],
            nameof(Class.UpdatedAt), nameof(Class.UpdatedBy), nameof(Class.Version));
        Track<ClassAssignment>([nameof(ClassAssignment.ClassId), nameof(ClassAssignment.DurationMinutes),
            nameof(ClassAssignment.Kind), nameof(ClassAssignment.PublishedAt), nameof(ClassAssignment.Status),
            nameof(ClassAssignment.Title)], nameof(ClassAssignment.UpdatedAt), nameof(ClassAssignment.UpdatedBy));
        Track<ClassEnrollment>([nameof(ClassEnrollment.ClassId), nameof(ClassEnrollment.Status),
            nameof(ClassEnrollment.StudentId), nameof(ClassEnrollment.WithdrawnAt)]);
        Track<ClassInstructor>([nameof(ClassInstructor.AssignedAt), nameof(ClassInstructor.ClassId),
            nameof(ClassInstructor.TeacherId), nameof(ClassInstructor.UnassignedAt)]);
        Track<ClassPost>([nameof(ClassPost.AllowReplies), nameof(ClassPost.ClassId), nameof(ClassPost.DeletedAt),
            nameof(ClassPost.IsPinned), nameof(ClassPost.Title)], nameof(ClassPost.UpdatedAt),
            nameof(ClassPost.Version));
        Track<ClassPostAttachment>([nameof(ClassPostAttachment.ClassId), nameof(ClassPostAttachment.PostId),
            nameof(ClassPostAttachment.Status)]);
        Track<ClassPostReaction>([nameof(ClassPostReaction.PostId)]);
        Track<ClassPostReply>([nameof(ClassPostReply.DeletedAt), nameof(ClassPostReply.PostId)],
            nameof(ClassPostReply.UpdatedAt));
        Track<ClassSchedule>([nameof(ClassSchedule.ClassId), nameof(ClassSchedule.DaysOfWeek),
            nameof(ClassSchedule.EffectiveFrom), nameof(ClassSchedule.EffectiveTo), nameof(ClassSchedule.EndTime),
            nameof(ClassSchedule.ExcludeDates), nameof(ClassSchedule.Mode), nameof(ClassSchedule.StartTime),
            nameof(ClassSchedule.TeacherId), nameof(ClassSchedule.TimeZoneId)], nameof(ClassSchedule.UpdatedAt),
            nameof(ClassSchedule.Version));
        Track<ClassSession>([nameof(ClassSession.ClassId), nameof(ClassSession.EndAt), nameof(ClassSession.Mode),
            nameof(ClassSession.RoomId), nameof(ClassSession.StartAt), nameof(ClassSession.Status),
            nameof(ClassSession.TeacherId), nameof(ClassSession.Title)], nameof(ClassSession.UpdatedAt),
            nameof(ClassSession.Version));
        Track<ClassroomMaterial>([nameof(ClassroomMaterial.ClassId), nameof(ClassroomMaterial.ClassSessionId),
            nameof(ClassroomMaterial.Kind), nameof(ClassroomMaterial.Status), nameof(ClassroomMaterial.Title)],
            nameof(ClassroomMaterial.UpdatedAt));
        Track<GradebookPublication>([nameof(GradebookPublication.ClassId),
            nameof(GradebookPublication.AssignmentId), nameof(GradebookPublication.PublishedAt)]);
        Track<GradebookReminder>([nameof(GradebookReminder.ClassId), nameof(GradebookReminder.AssignmentId),
            nameof(GradebookReminder.StudentId)]);
        Track<InstantMeeting>([nameof(InstantMeeting.ClassId), nameof(InstantMeeting.TeacherId)]);
        Track<Room>([nameof(Room.Capacity), nameof(Room.Name), nameof(Room.Status)], nameof(Room.UpdatedAt));
        Track<SessionMeetProvisioning>([nameof(SessionMeetProvisioning.ClassSessionId),
            nameof(SessionMeetProvisioning.Status), nameof(SessionMeetProvisioning.TeacherId)],
            nameof(SessionMeetProvisioning.UpdatedAt), nameof(SessionMeetProvisioning.Version));

        Exclude<PendingNotification>();
        Exclude<LmsOutboxMessage>();
        Exclude<AssignmentFile>();
        Exclude<AssignmentSubmission>();
        Exclude<AttendanceAudit>();
        Exclude<ClassRoomChange>();
        Exclude<ClassScheduleAudit>();
        Exclude<ClassSessionAudit>();
        Exclude<GoogleOAuthAttempt>();
        Exclude<SchedulingResource>();
        Exclude<StudentReadModel>();
        Exclude<TeacherGoogleConnection>();
        Exclude<TeacherReadModel>();
    }

    public override string Enrich(EntityEntry entry, string action, Dictionary<string, object?> before,
        Dictionary<string, object?> after, IReadOnlyList<EntityEntry> changes)
    {
        if (action != "Update") return action;
        if (after.TryGetValue(nameof(ClassPost.DeletedAt), out var time))
            return time is null ? "Restore" : "Delete";
        return after.ContainsKey(nameof(Class.Status)) ? "ChangeStatus" : action;
    }
}
