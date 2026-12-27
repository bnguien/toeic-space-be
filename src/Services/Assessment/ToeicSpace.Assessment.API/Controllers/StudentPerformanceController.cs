using Microsoft.AspNetCore.Authorization;
using ToeicSpace.Assessment.Application.Features.Students.Queries.GetStudentPerformance;
using ToeicSpace.BuildingBlocks.Auditing;

namespace ToeicSpace.Assessment.API.Controllers;

[ApiController]
[Authorize(Policy = AdminAuditApi.Policy)]
[Route("api/v1/admin/student-performance")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StudentPerformanceController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] Guid[] ids, CancellationToken ct, int days = 30) =>
        Ok(await sender.Send(new GetStudentPerformanceQuery(ids, days), ct));
}
