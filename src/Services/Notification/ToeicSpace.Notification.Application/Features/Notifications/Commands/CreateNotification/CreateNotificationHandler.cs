namespace ToeicSpace.Notification.Application.Features.Notifications.Commands.CreateNotification;

public sealed class CreateNotificationHandler(INotificationRepository repository,
    Services.NotificationDelivery delivery, IPushQueue push, TimeProvider clock)
    : IRequestHandler<CreateNotificationCommand>
{
    public async Task Handle(CreateNotificationCommand request, CancellationToken cancellationToken)
    {
        var createdAt = clock.GetUtcNow().UtcDateTime;
        var created = new Dictionary<Guid, NotificationDto>();
        try
        {
            foreach (var recipient in request.RecipientIds.Distinct())
            {
                var notification = new NotificationEntity(recipient, request.Title, request.Body, request.Type,
                    request.Source, request.SourceEventId, request.RelatedEntityId, request.NavigationPath, createdAt);
                if (!await repository.TryInsertEventNotificationAsync(notification, cancellationToken))
                    continue;

                var dto = NotificationDto.From(notification);
                created.Add(recipient, dto);
                await delivery.CreatedAsync(recipient, dto, cancellationToken);
                await delivery.RefreshUnreadCountAsync(recipient, cancellationToken);
            }
        }
        finally
        {
            // A retry skips the recipients stored so far, so they are queued even when a later one fails
            // or the request is cancelled. The queue therefore does not take the request's token.
            await push.EnqueueAsync(created);
        }
    }
}
