using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.BuildingBlocks.Auditing;
using ToeicSpace.Content.API.Contracts;
using ToeicSpace.Content.Application.Features.Courses.Commands.AssignCourseTeacher;
using ToeicSpace.Content.Application.Features.Courses.Queries.GetTeacherCourses;

namespace ToeicSpace.Content.API.Controllers;

[ApiController]
[Authorize(Policy = AdminAuditApi.Policy)]
[Route("api/v1/admin/teacher-courses")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TeacherCoursesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] Guid? teacherId,
        CancellationToken ct, bool unassigned = false, int page = 1, int pageSize = 20) =>
        Ok(await sender.Send(new GetTeacherCoursesQuery(search, teacherId, unassigned, page, pageSize), ct));

    [HttpPut("{courseId:guid}")]
    public async Task<IActionResult> Assign(Guid courseId, AssignCourseTeacherRequest input, CancellationToken ct) =>
        Ok(await sender.Send(new AssignCourseTeacherCommand(courseId, input.TeacherId, input.ExpectedVersion), ct));
}
