namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherDirectory;

public sealed class GetTeacherDirectoryValidator : AbstractValidator<GetTeacherDirectoryQuery>
{
    public GetTeacherDirectoryValidator()
    {
        RuleFor(query => query.Ids)
            .Must(ids => ids is { Length: >= 1 and <= 50 })
            .WithMessage("Provide between 1 and 50 IDs.");
    }
}
