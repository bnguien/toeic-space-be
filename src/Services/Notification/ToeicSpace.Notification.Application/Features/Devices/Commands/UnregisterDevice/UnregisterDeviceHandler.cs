namespace ToeicSpace.Notification.Application.Features.Devices.Commands.UnregisterDevice;

public sealed class UnregisterDeviceHandler(IDeviceTokenRepository repository) : IRequestHandler<UnregisterDeviceCommand>
{
    public Task Handle(UnregisterDeviceCommand request, CancellationToken cancellationToken) =>
        repository.UnregisterAsync(request.UserId, request.Token, cancellationToken);
}
