using Microsoft.EntityFrameworkCore;
using ToeicSpace.Classroom.Infrastructure.Persistence;
using ToeicSpace.Classroom.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace ToeicSpace.Classroom.Tests.Auditing;

public sealed class ClassroomAuditProfileTests
{
    [Fact]
    public void Profile_covers_the_complete_service_model()
    {
        var options = new DbContextOptionsBuilder<ClassroomDbContext>()
            .UseMySql("Server=localhost;Database=ModelOnly", new MySqlServerVersion(new Version(8, 4, 0)))
            .Options;
        using var db = new ClassroomDbContext(options);
        new ClassroomAuditProfile().Validate(db.Model);
    }
}
