namespace ToeicSpace.Identity.Application.Features.Administration.Commands.ReviewTeacher;

public sealed class ReviewTeacherValidator : AbstractValidator<ReviewTeacherCommand>
{
    public ReviewTeacherValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve);
    }
}
