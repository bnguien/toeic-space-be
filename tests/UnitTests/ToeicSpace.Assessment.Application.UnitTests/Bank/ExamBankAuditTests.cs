using System.Text.Json;
using ToeicSpace.Assessment.Application.Features.Tests.Commands.DeleteTest;
using ToeicSpace.Assessment.Infrastructure.Persistence.Interceptors;
using ToeicSpace.BuildingBlocks.Auditing;

namespace ToeicSpace.Assessment.Application.UnitTests.Bank;

public sealed class ExamBankAuditTests
{
    [Theory]
    [InlineData("Teacher", null)]
    [InlineData("User", null)]
    [InlineData("Admin", "scope")]
    [InlineData("Admin", "act")]
    public void NonDirectAdmins_CannotReadOrGenerateAdminHistory(string role, string? delegated)
    {
        var request = new AdminAuditRequest();
        using var db = new TestDatabase(request.Interceptor);
        request.Begin("Tests", "POST", role, delegated);
        db.AddTest();

        AdminAuditApi.Actor(request.HttpContext!.User).Should().BeNull();
        db.Context.Set<AdminAuditEntry>().Should().BeEmpty();
    }

    [Fact]
    public async Task TestLifecycle_PreservesHistoricalNamesAndIgnoresRepeatedStatus()
    {
        var request = new AdminAuditRequest();
        using var db = new TestDatabase(request.Interceptor);
        request.Begin("Tests", "POST");
        var test = db.AddTest();
        request.Begin("Tests", "PUT");
        test.Title = "New title";
        test.AudioUrl = "https://example.com/private.mp3";
        await db.Context.SaveChangesAsync();
        request.Begin("Tests", "PATCH");
        test.Status = ContentStatus.Archived;
        await db.Context.SaveChangesAsync();
        test.Status = ContentStatus.Archived;
        await db.Context.SaveChangesAsync();

        var rows = await db.Context.Set<AdminAuditEntry>().AsNoTracking().ToListAsync();
        rows.Should().HaveCount(3).And.OnlyContain(row => row.ActorId == request.ActorId);
        var profile = new ExamBankAuditProfile();
        profile.EntityName(nameof(ToeicTest), rows.Single(x => x.Action == "Create").NewValue)
            .Should().Contain(test.Code).And.NotContain("New title");
        var update = rows.Single(x => x.Action == "Update");
        update.NewValue.Should().Contain("[changed]").And.NotContain("private.mp3");
        var status = rows.Single(x => x.Action == "ChangeStatus");
        status.PreviousValue.Should().Contain("Draft");
        status.NewValue.Should().Contain("Archived");
        profile.EntityName(nameof(ToeicTest), status.NewValue).Should().Contain("New title");
    }

    [Fact]
    public async Task QuestionEdit_RecordsPlainTextAndTranslation_WithoutAnswerKeyOrMedia()
    {
        var request = new AdminAuditRequest();
        using var db = new TestDatabase(request.Interceptor);
        var question = db.AddQuestion(null, ToeicPart.Part2, null);
        request.Begin("Questions", "PUT");
        question.IncreaseVersion();
        await db.Context.SaveChangesAsync();
        db.Context.Set<AdminAuditEntry>().Should().BeEmpty();

        question.IncreaseVersion();
        question.PreferAiExplanation = true;
        question.CorrectAnswer = AnswerOption.A;
        question.QuestionText = "<p>Where is the station?</p>";
        question.OptionB = "Near the bank";
        question.Transcript += "<hr>Nhà ga ở đâu?";
        question.AudioUrl = "https://example.com/private.mp3";
        await db.Context.SaveChangesAsync();

        var update = await db.Context.Set<AdminAuditEntry>().SingleAsync();
        update.Action.Should().Be("Update");
        (update.PreviousValue + update.NewValue).Should().NotContain("private");
        using var after = JsonDocument.Parse(update.NewValue!);
        var fields = after.RootElement;
        fields.GetProperty("Version").GetInt32().Should().Be(question.Version);
        fields.GetProperty("PreferAiExplanation").GetBoolean().Should().BeTrue();
        fields.GetProperty("CorrectAnswer").GetString().Should().Be("[changed]");
        fields.GetProperty("QuestionText").GetString().Should().Be("Where is the station?");
        fields.GetProperty("OptionB").GetString().Should().Be("Near the bank");
        fields.GetProperty("TranscriptTranslation").GetString().Should().Be("Nhà ga ở đâu?");
        fields.TryGetProperty("Transcript", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ExplanationOnly_PreservesPromptAndPlacement_AfterLaterEdits()
    {
        var request = new AdminAuditRequest();
        using var db = new TestDatabase(request.Interceptor);
        var test = db.AddTest();
        var question = db.AddQuestion(test.Id, ToeicPart.Part5, 101, questionText: "Is it open?");
        request.Begin("Questions", "PUT");
        question.Explanation = "<p>Mở cửa lúc 9 giờ.</p>";
        question.IncreaseVersion();
        await db.Context.SaveChangesAsync();

        var log = await db.Context.Set<AdminAuditEntry>().AsNoTracking().SingleAsync();
        using var before = JsonDocument.Parse(log.PreviousValue!);
        using var after = JsonDocument.Parse(log.NewValue!);
        before.RootElement.GetProperty("Explanation").GetString().Should().Be("Because B.");
        after.RootElement.GetProperty("Explanation").GetString().Should().Be("Mở cửa lúc 9 giờ.");
        after.RootElement.GetProperty("QuestionPreview").GetString().Should().Be("Is it open?");
        after.RootElement.GetProperty("TestId").GetGuid().Should().Be(test.Id);
        after.RootElement.GetProperty("Part").GetString().Should().Be("Part5");
        after.RootElement.GetProperty("QuestionNumber").GetInt32().Should().Be(101);

        question.QuestionText = "New prompt";
        question.Explanation = "See https://example.com/private";
        await db.Context.SaveChangesAsync();
        var latest = await db.Context.Set<AdminAuditEntry>().SingleAsync(x => x.Id != log.Id);
        latest.NewValue.Should().NotContain("example.com");
        var profile = new ExamBankAuditProfile();
        var context = await profile.CurrentContextAsync(db.Context, log, default);
        JsonSerializer.Serialize(context).Should().Contain("New prompt");
        var list = await profile.SummariesAsync(db.Context.Set<AdminAuditEntry>().AsNoTracking(), default);
        list.Single(x => x.Id == log.Id).EntityName.Should().Be("Part 5 · #101");
    }

    [Fact]
    public async Task LegacyExplanation_UsesCurrentQuestionWithoutChangingTheLog()
    {
        using var db = new TestDatabase();
        var question = db.AddQuestion(null, ToeicPart.Part2, null);
        question.QuestionText = null;
        question.MarkAsDeleted(db.Time.GetUtcNow().UtcDateTime);
        await db.Context.SaveChangesAsync();
        var log = new AdminAuditEntry
        {
            ActorId = Guid.NewGuid(), EntityId = question.Id.ToString(), EntityType = nameof(ToeicQuestion),
            Action = "Update", NewValue = """{"Explanation":"[changed]"}"""
        };
        var profile = new ExamBankAuditProfile();
        var current = JsonSerializer.SerializeToElement(await profile.CurrentContextAsync(db.Context, log, default), JsonSerializerOptions.Web);
        current.GetProperty("part").GetString().Should().Be("Part2");
        current.GetProperty("questionPreview").GetString().Should().Be("Transcript");
        current.GetProperty("explanation").GetString().Should().Be("Because B.");
        current.GetProperty("deleted").GetBoolean().Should().BeTrue();
        log.PreviousValue.Should().BeNull();
        log.NewValue.Should().Be("""{"Explanation":"[changed]"}""");
    }

    [Fact]
    public async Task PassageHistory_RedactsLinksAndDistinguishesTranslationOnlyChanges()
    {
        var request = new AdminAuditRequest();
        using var db = new TestDatabase(request.Interceptor);
        request.Begin("Passages", "POST");
        const string original = "Station timetable";
        var passage = db.AddPassage(null, ToeicPart.Part7, original + "<translation_split>First");
        request.Begin("Passages", "PUT");
        passage.Title = "<a href='https://example.com/private'>Imported</a>";
        passage.Content = original + "<translation_split>Second";
        await db.Context.SaveChangesAsync();
        request.Begin("Passages", "DELETE");
        passage.MarkAsDeleted(db.Time.GetUtcNow().UtcDateTime);
        await db.Context.SaveChangesAsync();

        var rows = await db.Context.Set<AdminAuditEntry>().AsNoTracking().ToListAsync();
        rows.Should().HaveCount(3);
        foreach (var row in rows)
            (row.PreviousValue + row.NewValue).Should().NotContain("example.com");

        // Creation captures both halves. Later snapshots omit unchanged passage text.
        var create = rows.Single(row => row.Action == "Create");
        create.PreviousValue.Should().BeNull();
        using var created = JsonDocument.Parse(create.NewValue!);
        created.RootElement.GetProperty("Content").GetString().Should().Be(original);
        created.RootElement.GetProperty("ContentTranslation").GetString().Should().Be("First");

        var update = rows.Single(row => row.Action == "Update");
        using var before = JsonDocument.Parse(update.PreviousValue!);
        using var after = JsonDocument.Parse(update.NewValue!);
        before.RootElement.TryGetProperty("Content", out _).Should().BeFalse();
        after.RootElement.TryGetProperty("Content", out _).Should().BeFalse();
        before.RootElement.GetProperty("ContentTranslation").GetString().Should().Be("First");
        after.RootElement.GetProperty("ContentTranslation").GetString().Should().Be("Second");
        after.RootElement.GetProperty("Title").GetString().Should().Be("[changed]");

        var delete = rows.Single(row => row.Action == "Delete");
        (delete.PreviousValue + delete.NewValue).Should().NotContain(original);
        var profile = new ExamBankAuditProfile();
        profile.EntityName(nameof(ToeicPassage), delete.NewValue).Should().Be("Part 7");
        profile.EntityName(nameof(ToeicPassage), "legacy text").Should().BeNull();
    }

    [Fact]
    public async Task DeleteTest_SeparatesDeletedAndRetainedRows_AndKeepsTheirIds()
    {
        var request = new AdminAuditRequest();
        using var db = new TestDatabase(request.Interceptor);
        var test = db.AddTest();
        var passage = db.AddPassage(test.Id, ToeicPart.Part3);
        var kept = db.AddQuestion(test.Id, ToeicPart.Part3, 32, passage.Id);
        var deleted = db.AddQuestion(test.Id, ToeicPart.Part5, 101);
        var set = db.AddPracticeSet(ToeicPart.Part3, ContentStatus.Draft);
        db.AddPracticeSetItems(set.Id, kept.Id);
        request.Begin("Tests", "DELETE");
        var handler = new DeleteTestHandler(db.Context, db.Events, db.CacheInvalidator,
            db.Time, TestDatabase.Logger<DeleteTestHandler>());
        await handler.Handle(new DeleteTestCommand(test.Id), default);

        var rows = await db.Context.Set<AdminAuditEntry>().AsNoTracking().ToListAsync();
        rows.Should().HaveCount(4);
        rows.Single(x => x.EntityId == deleted.Id.ToString()).Action.Should().Be("Delete");
        rows.Single(x => x.EntityId == kept.Id.ToString()).Action.Should().Be("DetachFromTest");
        rows.Single(x => x.EntityId == passage.Id.ToString()).Action.Should().Be("DetachFromTest");
        var summary = rows.Single(x => x.EntityId == test.Id.ToString());
        summary.Action.Should().Be("Delete");
        using var after = JsonDocument.Parse(summary.NewValue!);
        after.RootElement.GetProperty("QuestionsDeleted").GetInt32().Should().Be(1);
        after.RootElement.GetProperty("QuestionsRetained").GetInt32().Should().Be(1);
        after.RootElement.GetProperty("PassagesRetained").GetInt32().Should().Be(1);
    }
}
