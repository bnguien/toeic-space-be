using MassTransit;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Notification.Application.Interfaces;

namespace ToeicSpace.Notification.Infrastructure.Consumers;

/// <summary>A signed-out device must not keep showing the account's notifications.</summary>
public sealed class UserSessionsRevokedConsumer(IDeviceTokenRepository devices)
    : IConsumer<UserSessionsRevokedIntegrationEvent>
{
    public Task Consume(ConsumeContext<UserSessionsRevokedIntegrationEvent> context) =>
        devices.RemoveForUserAsync(context.Message.UserId, context.Message.OccurredOn, context.CancellationToken);
}

public sealed class UserSessionsRevokedConsumerDefinition : ConsumerDefinition<UserSessionsRevokedConsumer>
{
    public UserSessionsRevokedConsumerDefinition() => EndpointName = "notification-user-sessions-revoked";

    protected override void ConfigureConsumer(IReceiveEndpointConfigurator endpoint,
        IConsumerConfigurator<UserSessionsRevokedConsumer> consumer, IRegistrationContext context) =>
        NotificationConsumerRetry.Configure(endpoint);
}
