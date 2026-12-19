using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.Auditing.DTOs;
using ToeicSpace.Identity.Domain.Entities;
using ToeicSpace.Identity.Domain.Enums;
using ToeicSpace.Identity.Infrastructure.Messaging.Outbox;

namespace ToeicSpace.Identity.Infrastructure.Persistence.Interceptors;

public sealed class IdentityAuditProfile : AdminAuditProfile
{
    public IdentityAuditProfile()
    {
        Track<SystemSettings>([nameof(SystemSettings.AllowEmailRegistration),
            nameof(SystemSettings.AllowTeacherApplications), nameof(SystemSettings.TeacherInstructions)],
            nameof(SystemSettings.UpdatedAt), nameof(SystemSettings.Version));
        Track<TeacherApplication>([nameof(TeacherApplication.ReviewedAt), nameof(TeacherApplication.ReviewedBy),
            nameof(TeacherApplication.Status), nameof(TeacherApplication.UserId)]);
        Track<User>([nameof(User.DeletedAt), nameof(User.FullName), nameof(User.Role), nameof(User.Status)],
            nameof(User.Version));

        Exclude<UserOAuth>();
        Exclude<UserToken>();
        Exclude<OutboxMessage>();
    }

    private static readonly object ReasonKey = new();

    public static void SetReason(HttpContext context, string? reason) =>
        context.Items[ReasonKey] = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

    public override string? Reason(HttpContext request, string action) =>
        action == "Suspend" ? request.Items[ReasonKey] as string : null;

    public override bool ShouldCapture(HttpContext request, EntityEntry entry) =>
        entry.Entity is not User || request.GetEndpoint()?.Metadata.GetMetadata<AuditUserChangesAttribute>() != null;

    public override IEnumerable<Guid> NameIds(AdminAuditSummaryDto row)
    {
        yield return row.ActorId;
        if (row.EntityType == nameof(User) && Guid.TryParse(row.EntityId, out var target))
            yield return target;
    }

    public override string Enrich(EntityEntry entry, string action, Dictionary<string, object?> before,
        Dictionary<string, object?> after, IReadOnlyList<EntityEntry> changes)
    {
        if (action != "Update") return action;
        if (after.TryGetValue(nameof(User.DeletedAt), out var time))
            return time is null ? "Restore" : "Delete";
        if (after.ContainsKey(nameof(User.Role))) return "ChangeRole";
        if (!after.TryGetValue(nameof(User.Status), out var status)) return action;
        if (entry.Entity is User) return status is UserStatus.Suspended ? "Suspend" : "Activate";
        return "ChangeStatus";
    }
}
