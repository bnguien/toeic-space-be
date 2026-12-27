using ToeicSpace.Notification.Application.Interfaces;
using ToeicSpace.Notification.Application.Models;

namespace ToeicSpace.Notification.Infrastructure.Services.Push;

/// <summary>Used when no Firebase service account is configured, as in local development and CI.</summary>
public sealed class DisabledPushSender : IPushSender
{
    public bool IsEnabled => false;

    public Task<IReadOnlyCollection<string>> SendAsync(IReadOnlyCollection<PushMessage> messages, CancellationToken ct) =>
        Task.FromResult<IReadOnlyCollection<string>>([]);
}
