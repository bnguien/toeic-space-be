using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.NotificationOutbox;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Infrastructure.Persistence;

public sealed partial class ClassroomDbContext
{
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var enrollments = ChangeTracker.Entries<ClassEnrollment>()
            .Where(e => e.State == EntityState.Added && e.Entity.Status == EnrollmentStatus.Active &&
                e.Entity.WithdrawnAt == null).Select(e => e.Entity).ToList();
        var changed = ChangeTracker.Entries<ClassSchedule>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Entity.ClassId).ToHashSet();
        foreach (var entry in ChangeTracker.Entries<ClassSession>())
        {
            var session = entry.Entity;
            if (entry.State == EntityState.Added ||
                entry.State == EntityState.Deleted ||
                (entry.State == EntityState.Modified &&
                    (entry.Property(x => x.StartAt).IsModified || entry.Property(x => x.EndAt).IsModified ||
                     entry.Property(x => x.RoomId).IsModified || entry.Property(x => x.Mode).IsModified ||
                     entry.Property(x => x.TeacherId).IsModified ||
                     (entry.Property(x => x.Status).IsModified && session.Status == SessionStatus.Cancelled))))
                changed.Add(session.ClassId);
        }

        foreach (var id in changed.Union(enrollments.Select(e => e.ClassId)))
        {
            var name = (await Classes.FindAsync([id], cancellationToken))?.Name ?? "của bạn";
            var students = enrollments.Where(e => e.ClassId == id).Select(e => e.StudentId);
            PendingNotification.Queue(this, "ClassEnrolled", id, students, name);
            if (!changed.Contains(id)) continue;
            var recipients = await ClassEnrollments.Where(e => e.ClassId == id &&
                e.Status == EnrollmentStatus.Active && e.WithdrawnAt == null)
                .Select(e => e.StudentId).ToListAsync(cancellationToken);
            PendingNotification.Queue(this, "ScheduleChanged", id, recipients, name);
        }
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
