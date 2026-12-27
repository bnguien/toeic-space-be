using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Identity.API.Contracts;
using ToeicSpace.Identity.Application.Features.Administration.Commands.ReviewTeacher;
using ToeicSpace.Identity.Application.Features.Administration.Commands.UpdateSystemSettings;
using ToeicSpace.Identity.Application.Features.Administration.Queries.CanAssignTeacher;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetSystemSettings;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherApplications;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetTeacherDirectory;
using ToeicSpace.Identity.Domain.Exceptions;
using ToeicSpace.Identity.Infrastructure.Persistence.Interceptors;

namespace ToeicSpace.Identity.API.Controllers;

[ApiController]
[AuditUserChanges]
[Authorize(Policy = AdminAuditApi.Policy)]
[Route("api/v1/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminManagementController(ISender sender) : ControllerBase
{
    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct) =>
        Ok(await sender.Send(new GetSystemSettingsQuery(), ct));

    [HttpPut("settings")]
    public async Task<IActionResult> Update(UpdateSystemSettingsRequest input, CancellationToken ct) =>
        Ok(await sender.Send(new UpdateSystemSettingsCommand(AdminAuditApi.Actor(User)!.Value,
            input.AllowEmailRegistration, input.AllowTeacherApplications, input.TeacherInstructions, input.Version), ct));

    [HttpGet("teacher-applications")]
    public async Task<IActionResult> Applications([FromQuery] string? search, CancellationToken ct,
        string status = "Pending", int page = 1, int pageSize = 20) =>
        Ok(await sender.Send(new GetTeacherApplicationsQuery(status, search, page, pageSize), ct));

    [HttpPut("teacher-applications/{id:guid}/decision")]
    public async Task<IActionResult> Review(Guid id, ReviewTeacherRequest input, CancellationToken ct) =>
        Ok(await sender.Send(new ReviewTeacherCommand(id, AdminAuditApi.Actor(User)!.Value,
            input.Approve ?? throw AppException.Validation("A decision is required."), input.Note), ct));

    [HttpGet("teachers/directory")]
    public async Task<IActionResult> Directory([FromQuery] Guid[] ids, CancellationToken ct) =>
        Ok(await sender.Send(new GetTeacherDirectoryQuery(ids), ct));

    [HttpGet("teachers/eligibility")]
    public async Task<IActionResult> Eligibility([FromQuery] Guid? teacherId, CancellationToken ct) =>
        Ok(await sender.Send(new CanAssignTeacherQuery(AdminAuditApi.Actor(User)!.Value, teacherId), ct));
}
