using ToeicSpace.Assessment.Infrastructure.Persistence.Interceptors;

namespace ToeicSpace.Assessment.Application.UnitTests.Bank;

public sealed class AuditProfileTests
{
    [Fact]
    public void Every_mapped_type_requires_an_explicit_audit_decision()
    {
        using var db = new TestDatabase();
        var profile = new ExamBankAuditProfile();
        profile.Validate(db.Context.Model);

        var model = new ModelBuilder();
        model.Entity<NewEntity>().HasKey(x => x.Id);
        var error = Assert.Throws<InvalidOperationException>(() => profile.Validate(model.FinalizeModel()));
        error.Message.Should().Contain(nameof(NewEntity)).And.Contain(nameof(ExamBankAuditProfile));
    }

    private sealed class NewEntity
    {
        public Guid Id { get; set; }
    }
}
