namespace ToeicSpace.Notification.Application.Features.Devices.Commands.UnregisterDevice;

public sealed class UnregisterDeviceValidator : AbstractValidator<UnregisterDeviceCommand>
{
    public UnregisterDeviceValidator() => RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
}
