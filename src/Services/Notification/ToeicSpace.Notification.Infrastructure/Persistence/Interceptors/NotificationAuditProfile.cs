using ToeicSpace.Notification.Domain.Entities;
using NotificationEntity = ToeicSpace.Notification.Domain.Entities.Notification;
using ToeicSpace.BuildingBlocks.Auditing;

namespace ToeicSpace.Notification.Infrastructure.Persistence.Interceptors;

public sealed class NotificationAuditProfile : AdminAuditProfile
{
    public NotificationAuditProfile()
    {
        // Mark-read operations use ExecuteUpdate and RecordBulkAsync in NotificationRepository.
        Exclude<NotificationEntity>();
        // Device tokens are push credentials and must never reach the audit log.
        Exclude<DeviceToken>();
    }
}
