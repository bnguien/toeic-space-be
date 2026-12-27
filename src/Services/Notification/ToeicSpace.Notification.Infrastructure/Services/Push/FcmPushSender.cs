using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;
using ToeicSpace.Notification.Application.Interfaces;
using ToeicSpace.Notification.Application.Models;
using FcmNotification = FirebaseAdmin.Messaging.Notification;

namespace ToeicSpace.Notification.Infrastructure.Services.Push;

/// <summary>Sends push notifications through Firebase Cloud Messaging.</summary>
public sealed class FcmPushSender : IPushSender, IDisposable
{
    // Limit of FirebaseMessaging.SendEachAsync.
    private const int MaxBatchSize = 500;
    private static readonly TimeSpan BatchTimeout = TimeSpan.FromSeconds(30);
    // A class reminder that arrives days later is only noise; it stays in the notification list.
    private static readonly TimeSpan TimeToLive = TimeSpan.FromDays(1);

    private readonly FirebaseApp _app;
    private readonly FirebaseMessaging _messaging;
    private readonly ILogger<FcmPushSender> _logger;

    public FcmPushSender(AppOptions options, ILogger<FcmPushSender> logger)
    {
        // Firebase apps are registered per process by name; hosts in one test process must not collide.
        _app = FirebaseApp.Create(options, $"notification-{Guid.NewGuid():N}");
        _messaging = FirebaseMessaging.GetMessaging(_app);
        _logger = logger;
    }

    public bool IsEnabled => true;

    public async Task<IReadOnlyCollection<string>> SendAsync(IReadOnlyCollection<PushMessage> messages, CancellationToken ct)
    {
        var rejected = new List<string>();
        foreach (var batch in messages.Chunk(MaxBatchSize))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(BatchTimeout);
            var result = await _messaging.SendEachAsync(batch.Select(ToFcmMessage), timeout.Token);

            // Responses keep the order of the messages.
            var failures = batch.Zip(result.Responses).Where(pair => !pair.Second.IsSuccess).ToArray();
            rejected.AddRange(failures.Where(pair => IsRejected(pair.Second)).Select(pair => pair.First.Token));
            foreach (var group in failures.GroupBy(pair => pair.Second.Exception?.MessagingErrorCode))
                _logger.Log(group.Key is MessagingErrorCode.SenderIdMismatch ? LogLevel.Error : LogLevel.Warning,
                    "FCM did not deliver {MessageCount} messages: {ErrorCode}", group.Count(), group.Key);
        }

        return rejected;
    }

    public void Dispose() => _app.Delete();

    // The app was uninstalled or its token was replaced. A sender mismatch does not count: it is also what every
    // valid token returns when the service account belongs to the wrong Firebase project.
    private static bool IsRejected(SendResponse response) => response.Exception?.MessagingErrorCode
        is MessagingErrorCode.Unregistered;

    private static Message ToFcmMessage(PushMessage message) => new()
    {
        Token = message.Token,
        Notification = new FcmNotification { Title = message.Title, Body = message.Body },
        Data = message.Data,
        Android = new AndroidConfig { Priority = Priority.High, TimeToLive = TimeToLive }
    };
}
