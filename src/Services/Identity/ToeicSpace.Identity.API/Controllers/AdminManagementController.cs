using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Identity.Application.Features.Administration;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.API.Controllers;

[ApiController]
[Authorize(Policy = AdminAuditApi.Policy)]
[Route("api/v1/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminManagementController(ISender sender) : ControllerBase
{
    public sealed record Decision(bool? Approve, string? Note);
    public sealed record SettingsInput([property: JsonRequired] bool AllowEmailRegistration,
        [property: JsonRequired] bool AllowTeacherApplications, [property: JsonRequired] string TeacherInstructions,
        [property: JsonRequired] int Version);

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct) =>
        Ok(await sender.Send(new GetSystemSettingsQuery(), ct));

    [HttpPut("settings")]
    public async Task<IActionResult> Update(SettingsInput input, CancellationToken ct) =>
        Ok(await sender.Send(new UpdateSystemSettingsCommand(AdminAuditApi.Actor(User)!.Value,
            input.AllowEmailRegistration, input.AllowTeacherApplications, input.TeacherInstructions, input.Version), ct));

    [HttpGet("teacher-applications")]
    public async Task<IActionResult> Applications([FromQuery] string? search, CancellationToken ct,
        string status = "Pending", int page = 1, int pageSize = 20) =>
        Ok(await sender.Send(new TeacherApplicationsQuery(status, search, page, pageSize), ct));

    [HttpPut("teacher-applications/{id:guid}/decision")]
    public async Task<IActionResult> Review(Guid id, Decision input, CancellationToken ct) =>
        Ok(await sender.Send(new ReviewTeacherCommand(id, AdminAuditApi.Actor(User)!.Value,
            input.Approve ?? throw AppException.Validation("A decision is required."), input.Note), ct));

    [HttpGet("teachers/directory")]
    public async Task<IActionResult> Directory([FromQuery] Guid[] ids, CancellationToken ct) =>
        Ok(await sender.Send(new TeacherDirectoryQuery(ids), ct));

    [HttpGet("teachers/eligibility")]
    public async Task<IActionResult> Eligibility([FromQuery] Guid? teacherId, CancellationToken ct) =>
        Ok(await sender.Send(new CanAssignTeacherQuery(AdminAuditApi.Actor(User)!.Value, teacherId), ct));
}

[ApiController]
[Authorize(Roles = "User,Teacher")]
[Route("api/v1/me/teacher-application")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyTeacherApplicationController(ISender sender) : ControllerBase
{
    public sealed record ApplicationInput(string Statement);

    private Guid UserId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw AppException.Unauthenticated();

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await sender.Send(new MyApplicationQuery(UserId), ct));

    [HttpPost]
    [Authorize(Roles = "User")]
    public async Task<IActionResult> Submit(ApplicationInput input, CancellationToken ct) =>
        Ok(await sender.Send(new ApplyForTeachingCommand(UserId, input.Statement), ct));
}
