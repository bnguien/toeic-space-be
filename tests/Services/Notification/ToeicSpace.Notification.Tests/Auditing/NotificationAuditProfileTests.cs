using Microsoft.EntityFrameworkCore;
using ToeicSpace.Notification.Infrastructure.Persistence;
using ToeicSpace.Notification.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace ToeicSpace.Notification.Tests.Auditing;

public sealed class NotificationAuditProfileTests
{
    [Fact]
    public void Profile_covers_the_complete_service_model()
    {
        var options = new DbContextOptionsBuilder<NotificationDbContext>()
            .UseMySql("Server=localhost;Database=ModelOnly", new MySqlServerVersion(new Version(8, 4, 0)))
            .Options;
        using var db = new NotificationDbContext(options);
        new NotificationAuditProfile().Validate(db.Model);
    }
}
