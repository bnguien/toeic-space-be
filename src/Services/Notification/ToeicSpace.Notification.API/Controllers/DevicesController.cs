using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ToeicSpace.Notification.API.Contracts;
using ToeicSpace.Notification.API.Security;
using ToeicSpace.Notification.Application.Features.Devices.Commands.RegisterDevice;
using ToeicSpace.Notification.Application.Features.Devices.Commands.UnregisterDevice;

namespace ToeicSpace.Notification.API.Controllers;

/// <summary>App installations that receive push notifications for the signed-in user.</summary>
[ApiController]
[Route("api/v1/devices")]
[Authorize(Policy = NotificationIdentity.Policy)]
public sealed class DevicesController(ISender sender) : ControllerBase
{
    private Guid UserId => NotificationIdentity.UserId(User)!.Value;

    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] DeviceTokenRequest request, CancellationToken ct)
    {
        await sender.Send(new RegisterDeviceCommand(UserId, request.Token), ct);
        return NoContent();
    }

    // The token travels in the body so that it never appears in access logs.
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Unregister([FromBody] DeviceTokenRequest request, CancellationToken ct)
    {
        await sender.Send(new UnregisterDeviceCommand(UserId, request.Token), ct);
        return NoContent();
    }
}
