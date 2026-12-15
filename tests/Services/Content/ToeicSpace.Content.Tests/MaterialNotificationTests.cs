using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Content.Domain.Entities;
using ToeicSpace.Content.Domain.Enums;
using ToeicSpace.Content.Infrastructure.Persistence;
using Xunit;

namespace ToeicSpace.Content.Tests;

public class MaterialNotificationTests
{
    [Fact]
    public async Task DraftResourcesNotifyOnlyEnrolledUsersUponPublication()
    {
        await using var db = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var course = new Course { Status = CourseStatus.Published };
        var module = new CourseModule { Course = course };
        var lesson = new Lesson { Module = module, Title = "Listening" };
        var user = Guid.NewGuid();
        db.CourseEnrollments.AddRange(new CourseEnrollment { CourseId = course.Id, UserId = user },
            new CourseEnrollment { CourseId = Guid.NewGuid(), UserId = Guid.NewGuid() });
        db.LessonResources.Add(new LessonResource { Lesson = lesson });
        await db.SaveChangesAsync();
        Assert.DoesNotContain(db.ChangeTracker.Entries(), e => e.Metadata.GetTableName() == "NotificationOutbox");
        lesson.Status = LessonStatus.Published;
        await db.SaveChangesAsync();
        lesson.Title = "Part 1";
        await db.SaveChangesAsync();
        var row = Assert.Single(db.ChangeTracker.Entries(), e => e.Metadata.GetTableName() == "NotificationOutbox");
        var message = JsonSerializer.Deserialize<LearningActivityIntegrationEvent>((string)row.Property("Payload").CurrentValue!)!;
        Assert.Equal("MaterialPublished", message.Activity);
        Assert.Equal(lesson.Id, message.ResourceId);
        Assert.Equal(user, Assert.Single(message.RecipientIds));
    }
}
