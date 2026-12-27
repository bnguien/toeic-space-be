using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.Domain.Entities;

public sealed class TeacherApplication
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public required string Statement { get; init; }
    public DateTime SubmittedAt { get; init; }
    public string Status { get; private set; } = "Pending";
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public string? ReviewNote { get; private set; }

    public static void EnsureEligible(User user)
    {
        if (user.Role != UserRole.User || user.Status != UserStatus.Active ||
            user.DeletedAt != null || user.EmailVerifiedAt == null)
            throw AppException.Conflict("Only active verified learners are eligible.", "teacher_ineligible");
    }

    public void Review(User user, Guid adminId, bool approve, string? note, DateTime now)
    {
        if (Status != "Pending" || user.Id != UserId)
            throw AppException.Conflict("Application already reviewed.", "already_reviewed");
        if (approve)
        {
            EnsureEligible(user);
            user.Role = UserRole.Teacher;
        }
        else if (string.IsNullOrWhiteSpace(note))
            throw AppException.Validation("A rejection reason is required.", "reason_required");

        Status = approve ? "Approved" : "Rejected";
        ReviewedBy = adminId;
        ReviewedAt = now;
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
