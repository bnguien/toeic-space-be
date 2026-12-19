using NotificationEntity = ToeicSpace.Notification.Domain.Entities.Notification;
using ToeicSpace.BuildingBlocks.Auditing;

namespace ToeicSpace.Notification.Infrastructure.Persistence.Interceptors;

public sealed class NotificationAuditProfile : AdminAuditProfile
{
    public NotificationAuditProfile()
    {
        // Mark-read operations use ExecuteUpdate and RecordBulkAsync in NotificationRepository.
        Exclude<NotificationEntity>();
    }
}
