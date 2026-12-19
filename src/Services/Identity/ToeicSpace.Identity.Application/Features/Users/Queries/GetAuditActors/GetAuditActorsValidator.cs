namespace ToeicSpace.Identity.Application.Features.Users.Queries.GetAuditActors;

public sealed class GetAuditActorsValidator : AbstractValidator<GetAuditActorsQuery>
{
    public GetAuditActorsValidator()
    {
        RuleFor(query => query.Ids)
            .Must(ids => ids is { Length: >= 1 and <= 100 })
            .WithMessage("Provide between 1 and 100 account IDs.");
    }
}
