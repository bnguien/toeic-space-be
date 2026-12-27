using ToeicSpace.Notification.Application.Features.Devices.Commands.RegisterDevice;
using ToeicSpace.Notification.Application.Features.Devices.Commands.UnregisterDevice;
using Xunit;

namespace ToeicSpace.Notification.Tests;

public sealed class DeviceTokenValidationTests
{
    [Fact]
    public void Accepts_the_characters_of_an_fcm_token()
    {
        const string token = "cXy_9-Ab:APA91bE-token_VALUE";
        Assert.True(new RegisterDeviceValidator().Validate(new RegisterDeviceCommand(Guid.NewGuid(), token)).IsValid);
        Assert.True(new UnregisterDeviceValidator().Validate(new UnregisterDeviceCommand(Guid.NewGuid(), token)).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("line\nbreak")]
    [InlineData("mã-thiết-bị")]
    public void Rejects_a_token_the_column_cannot_store(string? token) =>
        Assert.False(new RegisterDeviceValidator().Validate(new RegisterDeviceCommand(Guid.NewGuid(), token!)).IsValid);

    [Fact]
    public void Rejects_a_token_longer_than_the_column()
    {
        var token = new string('a', 513);
        Assert.False(new RegisterDeviceValidator().Validate(new RegisterDeviceCommand(Guid.NewGuid(), token)).IsValid);
        Assert.False(new UnregisterDeviceValidator().Validate(new UnregisterDeviceCommand(Guid.NewGuid(), token)).IsValid);
    }
}
