namespace ToeicSpace.Notification.Application.Interfaces;

public interface IPushQueue
{
    /// <summary>
    /// Hands stored notifications, keyed by recipient, to the push consumer. Never throws and never waits for
    /// the push provider, so a slow provider cannot delay in-app notifications.
    /// </summary>
    Task EnqueueAsync(IReadOnlyDictionary<Guid, NotificationDto> notifications);
}
