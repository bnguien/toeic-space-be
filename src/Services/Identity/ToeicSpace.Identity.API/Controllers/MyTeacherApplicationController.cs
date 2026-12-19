using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Security.Jwt;
using ToeicSpace.Identity.API.Contracts;
using ToeicSpace.Identity.Application.Features.Administration.Commands.ApplyForTeaching;
using ToeicSpace.Identity.Application.Features.Administration.Queries.GetMyTeacherApplication;
using ToeicSpace.Identity.Domain.Exceptions;

namespace ToeicSpace.Identity.API.Controllers;

[ApiController]
[Authorize(Roles = "User,Teacher")]
[Route("api/v1/me/teacher-application")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyTeacherApplicationController(ISender sender) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirst(AccessTokenDefaults.SubjectClaim)?.Value, out var id)
        ? id : throw AppException.Unauthenticated();

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await sender.Send(new GetMyTeacherApplicationQuery(UserId), ct));

    [HttpPost]
    [Authorize(Roles = "User")]
    public async Task<IActionResult> Submit(ApplyForTeachingRequest input, CancellationToken ct) =>
        Ok(await sender.Send(new ApplyForTeachingCommand(UserId, input.Statement), ct));
}
