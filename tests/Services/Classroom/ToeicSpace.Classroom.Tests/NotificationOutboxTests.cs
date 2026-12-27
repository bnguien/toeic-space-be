using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using Xunit;

namespace ToeicSpace.Classroom.Tests;

public class NotificationOutboxTests
{
    [Fact]
    public async Task OnlyActiveStudentsReceiveGroupedScheduleChanges()
    {
        await using var db = new ClassroomDbContext(new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var group = new Class { Name = "TOEIC 600" };
        var student = Guid.NewGuid();
        db.Classes.Add(group);
        db.ClassEnrollments.AddRange(new ClassEnrollment { ClassId = group.Id, StudentId = student },
            new ClassEnrollment { ClassId = group.Id, StudentId = Guid.NewGuid(), Status = EnrollmentStatus.Withdrawn });
        await db.SaveChangesAsync();
        db.ClassSessions.AddRange(new ClassSession { ClassId = group.Id }, new ClassSession { ClassId = group.Id });
        await db.SaveChangesAsync();
        await db.SaveChangesAsync();
        var messages = db.ChangeTracker.Entries().Where(e => e.Metadata.GetTableName() == "NotificationOutbox")
            .Select(e => JsonSerializer.Deserialize<LearningActivityIntegrationEvent>((string)e.Property("Payload").CurrentValue!)!)
            .ToList();
        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, m => m.Activity == "ClassEnrolled");
        Assert.Contains(messages, m => m.Activity == "ScheduleChanged");
        Assert.All(messages, m => Assert.Equal(student, Assert.Single(m.RecipientIds)));
    }
}
