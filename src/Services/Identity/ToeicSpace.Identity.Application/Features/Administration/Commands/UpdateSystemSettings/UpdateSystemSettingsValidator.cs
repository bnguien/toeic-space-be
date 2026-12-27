namespace ToeicSpace.Identity.Application.Features.Administration.Commands.UpdateSystemSettings;

public sealed class UpdateSystemSettingsValidator : AbstractValidator<UpdateSystemSettingsCommand>
{
    public UpdateSystemSettingsValidator()
    {
        RuleFor(x => x.TeacherInstructions).MaximumLength(500);
        RuleFor(x => x.Version).GreaterThanOrEqualTo(0);
    }
}
