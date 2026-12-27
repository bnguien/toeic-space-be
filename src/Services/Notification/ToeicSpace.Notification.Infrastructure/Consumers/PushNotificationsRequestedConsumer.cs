using MassTransit;
using ToeicSpace.Notification.Application.Services;
using ToeicSpace.Notification.Infrastructure.Services.Push;

namespace ToeicSpace.Notification.Infrastructure.Consumers;

/// <summary>Pushes on a queue of its own, so that waiting for FCM never holds up the event consumers.</summary>
public sealed class PushNotificationsRequestedConsumer(PushNotificationDelivery delivery)
    : IConsumer<PushNotificationsRequested>
{
    public Task Consume(ConsumeContext<PushNotificationsRequested> context) =>
        delivery.DeliverAsync(context.Message.Recipients.ToDictionary(x => x.UserId, x => x.Notification),
            context.CancellationToken);
}

// No retry: delivery is best effort, and a second attempt could push the same notification twice.
public sealed class PushNotificationsRequestedConsumerDefinition : ConsumerDefinition<PushNotificationsRequestedConsumer>
{
    public PushNotificationsRequestedConsumerDefinition() => EndpointName = "notification-push";
}
