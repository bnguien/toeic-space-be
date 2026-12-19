using Microsoft.EntityFrameworkCore;
using ToeicSpace.Payment.Infrastructure.Persistence;
using ToeicSpace.Payment.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace ToeicSpace.Payment.Tests.Auditing;

public sealed class PaymentAuditProfileTests
{
    [Fact]
    public void Profile_covers_the_complete_service_model()
    {
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseMySql("Server=localhost;Database=ModelOnly", new MySqlServerVersion(new Version(8, 4, 0)))
            .Options;
        using var db = new PaymentDbContext(options);
        new PaymentAuditProfile().Validate(db.Model);
    }
}
