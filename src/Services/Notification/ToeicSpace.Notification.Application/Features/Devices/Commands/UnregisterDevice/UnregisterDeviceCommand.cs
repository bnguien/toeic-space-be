namespace ToeicSpace.Notification.Application.Features.Devices.Commands.UnregisterDevice;

public sealed record UnregisterDeviceCommand(Guid UserId, string Token) : IRequest;
