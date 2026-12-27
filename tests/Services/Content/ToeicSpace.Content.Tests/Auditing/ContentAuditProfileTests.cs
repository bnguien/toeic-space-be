using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Content.API.Controllers;
using ToeicSpace.Content.Domain.Entities;
using ToeicSpace.Content.Infrastructure.Persistence;
using ToeicSpace.Content.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace ToeicSpace.Content.Tests.Auditing;

public sealed class ContentAuditProfileTests
{
    [Fact]
    public async Task Imports_record_counts_and_reordering_uses_the_unshifted_position()
    {
        var profile = new ContentAuditProfile();
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("sub", Guid.NewGuid().ToString()), new Claim(ClaimTypes.Role, "Admin")], "Test"))
        };
        var accessor = new HttpContextAccessor { HttpContext = http };
        await using var db = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AdminAuditInterceptor(accessor, profile)).Options);
        profile.Validate(db.Model);
        var module = new CourseModule { CourseId = Guid.NewGuid(), SortOrder = 101 };
        db.CourseModules.Add(module);
        await db.SaveChangesAsync();

        http.Request.Method = "POST";
        http.Request.RouteValues["controller"] = "AdminVocabulary";
        http.SetEndpoint(new Endpoint(null,
            new EndpointMetadataCollection(typeof(AdminVocabularyController).GetCustomAttributes(true)), "import"));
        db.VocabularyStages.AddRange(new VocabularyStage { Title = "Private" }, new VocabularyStage());
        await db.SaveChangesAsync();
        var batch = await db.Set<AdminAuditEntry>().SingleAsync();
        Assert.Equal("Import", batch.Action);
        Assert.Equal("Vocabulary", batch.EntityType);
        Assert.Equal("""{"VocabularyStage":2}""", batch.NewValue);

        http.Request.Method = "PUT";
        http.Request.RouteValues["controller"] = "Courses";
        http.SetEndpoint(null);
        profile.NoteOrderShift<CourseModule>(db, module.CourseId, 100);
        module.SortOrder = 2;
        await db.SaveChangesAsync();
        var changed = await db.Set<AdminAuditEntry>().SingleAsync(x => x.Action == "Update");
        Assert.Equal("""{"SortOrder":1}""", changed.PreviousValue);
        Assert.Equal("""{"SortOrder":2}""", changed.NewValue);
    }
}
