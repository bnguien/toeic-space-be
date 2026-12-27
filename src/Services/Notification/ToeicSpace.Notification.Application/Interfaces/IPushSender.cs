using ToeicSpace.Notification.Application.Models;

namespace ToeicSpace.Notification.Application.Interfaces;

public interface IPushSender
{
    /// <summary>False when no push provider is configured.</summary>
    bool IsEnabled { get; }

    /// <summary>Returns the tokens the provider no longer accepts, so they can be forgotten.</summary>
    Task<IReadOnlyCollection<string>> SendAsync(IReadOnlyCollection<PushMessage> messages, CancellationToken ct);
}
