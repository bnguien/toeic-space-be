namespace ToeicSpace.Notification.Application.Features.Devices.Commands.RegisterDevice;

public sealed class RegisterDeviceValidator : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceValidator() =>
        // The column is ASCII, and FCM tokens never contain spaces or control characters.
        RuleFor(x => x.Token).NotEmpty().MaximumLength(512)
            .Must(token => token is null || token.All(character => character is > ' ' and < '\u007f'))
            .WithMessage("Device token contains invalid characters.");
}
