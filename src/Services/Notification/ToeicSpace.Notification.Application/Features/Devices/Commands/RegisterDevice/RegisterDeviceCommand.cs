namespace ToeicSpace.Notification.Application.Features.Devices.Commands.RegisterDevice;

public sealed record RegisterDeviceCommand(Guid UserId, string Token) : IRequest;
