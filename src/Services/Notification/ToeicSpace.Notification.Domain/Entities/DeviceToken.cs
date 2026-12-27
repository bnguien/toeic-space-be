namespace ToeicSpace.Notification.Domain.Entities;

/// <summary>An app installation that receives push notifications for the user signed in on it.</summary>
public sealed class DeviceToken
{
    private DeviceToken() { }

    public DeviceToken(Guid userId, string token, DateTime updatedAt)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Token = token;
        UpdatedAt = updatedAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Token { get; private set; } = null!;
    public DateTime UpdatedAt { get; private set; }
}
