using Microsoft.AspNetCore.Authorization;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Classroom.API.Controllers;
using ToeicSpace.Classroom.API.Security;
using Xunit;

namespace ToeicSpace.Classroom.Tests.Auditing;

public sealed class AuditHistoryAuthorizationTests
{
    [Theory]
    [InlineData(typeof(AttendanceController), "Audit", AuthorizationPolicies.AttendanceAudit)]
    [InlineData(typeof(ClassSessionsController), "Audit", AuthorizationPolicies.SessionAudit)]
    [InlineData(typeof(ClassesController), "DefaultRoomHistory", AuthorizationPolicies.ClassAdmin)]
    [InlineData(typeof(ClassSchedulesController), "Audit", AuthorizationPolicies.ScheduleManage)]
    public void History_requires_a_direct_admin_and_the_existing_policy(Type controller, string action, string policy)
    {
        // Every policy on the controller and the action must pass.
        var policies = controller.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Concat(controller.GetMethod(action)!.GetCustomAttributes(typeof(AuthorizeAttribute), true))
            .Cast<AuthorizeAttribute>().Select(x => x.Policy).ToArray();
        Assert.Contains(AdminAuditApi.Policy, policies);
        Assert.Contains(policy, policies);
    }
}
