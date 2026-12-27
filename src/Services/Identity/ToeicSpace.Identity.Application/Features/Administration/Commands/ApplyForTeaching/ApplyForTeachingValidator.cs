namespace ToeicSpace.Identity.Application.Features.Administration.Commands.ApplyForTeaching;

public sealed class ApplyForTeachingValidator : AbstractValidator<ApplyForTeachingCommand>
{
    public ApplyForTeachingValidator() => RuleFor(x => x.Statement).NotEmpty().MaximumLength(1500);
}
