using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.NotificationOutbox;
using ToeicSpace.Content.Domain.Entities;
using ToeicSpace.Content.Domain.Enums;

namespace ToeicSpace.Content.Infrastructure.Persistence;

public sealed partial class ContentDbContext
{
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var added = ChangeTracker.Entries<LessonResource>().Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity.LessonId).ToHashSet();
        var published = ChangeTracker.Entries<Lesson>()
            .Where(e => e.State == EntityState.Modified && e.Property(x => x.Status).IsModified &&
                e.Entity.Status == LessonStatus.Published).Select(e => e.Entity.Id).ToHashSet();
        var courses = ChangeTracker.Entries<Course>()
            .Where(e => e.State == EntityState.Modified && e.Property(x => x.Status).IsModified &&
                e.Entity.Status == CourseStatus.Published).Select(e => e.Entity.Id).ToArray();
        if (courses.Length > 0)
            published.UnionWith(await Lessons.Where(l => courses.Contains(l.Module.CourseId) &&
                l.Status == LessonStatus.Published && l.Resources.Any()).Select(l => l.Id).ToListAsync(cancellationToken));

        foreach (var id in added.Union(published))
        {
            var lesson = await Lessons.FindAsync([id], cancellationToken);
            if (lesson?.Status != LessonStatus.Published) continue;
            if (!added.Contains(id) && !await LessonResources.AnyAsync(r => r.LessonId == id, cancellationToken)) continue;
            var module = await CourseModules.FindAsync([lesson.ModuleId], cancellationToken);
            if (module == null) continue;
            var course = await Courses.FindAsync([module.CourseId], cancellationToken);
            if (course?.Status != CourseStatus.Published) continue;
            var users = await CourseEnrollments.Where(e => e.CourseId == course.Id && e.Status == EnrollmentStatus.Active)
                .Select(e => e.UserId).ToListAsync(cancellationToken);
            PendingNotification.Queue(this, "MaterialPublished", id, users, lesson.Title);
        }
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
