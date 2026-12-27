using Microsoft.Extensions.Logging;
using ToeicSpace.Notification.Application.Models;

namespace ToeicSpace.Notification.Application.Services;

/// <summary>
/// Best-effort push to the recipients' devices. The stored notification is the source of truth, so a
/// failure here is logged and never fails the event that created it.
/// </summary>
public sealed class PushNotificationDelivery(IDeviceTokenRepository devices, IPushSender sender,
    ILogger<PushNotificationDelivery> logger)
{
    // Vietnamese text takes up to three bytes per character and FCM accepts 4096 bytes per message.
    private const int MaxBodyLength = 240;

    public async Task DeliverAsync(IReadOnlyDictionary<Guid, NotificationDto> notifications, CancellationToken ct)
    {
        if (!sender.IsEnabled || notifications.Count == 0)
            return;

        try
        {
            var targets = await devices.ListAsync(notifications.Keys.ToArray(), ct);
            if (targets.Count == 0)
                return;

            var messages = targets.Select(device => ToMessage(device.Token, notifications[device.UserId])).ToArray();
            var rejected = await sender.SendAsync(messages, ct);
            if (rejected.Count > 0)
                await devices.RemoveAsync(rejected, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Push notification failed for {RecipientCount} recipients", notifications.Count);
        }
    }

    private static PushMessage ToMessage(string token, NotificationDto notification)
    {
        var data = new Dictionary<string, string>
        {
            ["notificationId"] = notification.Id.ToString("D"),
            ["type"] = notification.Type
        };
        if (notification.RelatedEntityId is { } relatedEntityId)
            data["relatedEntityId"] = relatedEntityId.ToString("D");
        if (notification.NavigationPath is { } navigationPath)
            data["navigationPath"] = navigationPath;

        return new(token, notification.Title, Shorten(notification.Body), data);
    }

    private static string Shorten(string body)
    {
        if (body.Length <= MaxBodyLength)
            return body;

        // Do not cut an emoji in half.
        var length = char.IsHighSurrogate(body[MaxBodyLength - 2]) ? MaxBodyLength - 2 : MaxBodyLength - 1;
        return body[..length] + "…";
    }
}
