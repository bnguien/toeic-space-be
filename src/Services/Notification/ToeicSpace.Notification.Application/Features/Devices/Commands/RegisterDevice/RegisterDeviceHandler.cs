namespace ToeicSpace.Notification.Application.Features.Devices.Commands.RegisterDevice;

public sealed class RegisterDeviceHandler(IDeviceTokenRepository repository, TimeProvider clock)
    : IRequestHandler<RegisterDeviceCommand>
{
    public Task Handle(RegisterDeviceCommand request, CancellationToken cancellationToken) =>
        repository.RegisterAsync(request.UserId, request.Token, clock.GetUtcNow().UtcDateTime, cancellationToken);
}
