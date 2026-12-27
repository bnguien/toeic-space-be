using MassTransit;
using Microsoft.Extensions.Logging;
using ToeicSpace.Notification.Application.DTOs;
using ToeicSpace.Notification.Application.Interfaces;

namespace ToeicSpace.Notification.Infrastructure.Services.Push;

/// <summary>Stored notifications waiting to be pushed. Published and consumed by this service only.</summary>
public sealed record PushNotificationsRequested(IReadOnlyList<PushRecipient> Recipients);

public sealed record PushRecipient(Guid UserId, NotificationDto Notification);

public sealed class MassTransitPushQueue(IPublishEndpoint publisher, IPushSender sender,
    ILogger<MassTransitPushQueue> logger) : IPushQueue
{
    // Keeps each message small when an event reaches thousands of users.
    private const int MaxRecipientsPerMessage = 500;
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(10);

    public async Task EnqueueAsync(IReadOnlyDictionary<Guid, NotificationDto> notifications)
    {
        if (!sender.IsEnabled || notifications.Count == 0)
            return;

        try
        {
            using var timeout = new CancellationTokenSource(PublishTimeout);
            foreach (var batch in notifications.Chunk(MaxRecipientsPerMessage))
                await publisher.Publish(new PushNotificationsRequested(
                    batch.Select(x => new PushRecipient(x.Key, x.Value)).ToArray()), timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not queue push notifications for {RecipientCount} recipients", notifications.Count);
        }
    }
}
