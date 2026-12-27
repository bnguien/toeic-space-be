using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Notification.Infrastructure.Consumers;
using Xunit;

namespace ToeicSpace.Notification.Tests;

public class LearningActivityTests
{
    [Theory]
    [InlineData("PaymentSucceeded", "Payment")]
    [InlineData("ClassEnrolled", "Classroom")]
    [InlineData("ScheduleChanged", "Classroom")]
    [InlineData("CourseEnrolled", "Content")]
    [InlineData("MaterialPublished", "Content")]
    public void PreservesDeliveryKeys(string activity, string source)
    {
        var message = new LearningActivityIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow,
            activity, Guid.NewGuid(), [Guid.NewGuid()], "ABC");
        var command = LearningActivityConsumer.ToCommand(message);
        Assert.Equal(source, command.Source);
        Assert.Equal(activity, command.Type);
        Assert.Equal(message.Id, command.SourceEventId);
        Assert.Equal(message.ResourceId, command.RelatedEntityId);
        Assert.Equal(message.RecipientIds, command.RecipientIds);
        Assert.Contains("ABC", command.Body);
    }
}
