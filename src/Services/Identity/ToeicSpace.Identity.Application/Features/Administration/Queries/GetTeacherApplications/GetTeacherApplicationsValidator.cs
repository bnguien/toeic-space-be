namespace ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherApplications;

public sealed class GetTeacherApplicationsValidator : AbstractValidator<GetTeacherApplicationsQuery>
{
    public GetTeacherApplicationsValidator()
    {
        RuleFor(x => x.Status).Must(s => s is "Pending" or "Approved" or "Rejected");
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).InclusiveBetween(1, 1000000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}
