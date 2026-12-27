using ToeicSpace.Notification.Domain.Entities;

namespace ToeicSpace.Notification.Application.Interfaces;

public interface IDeviceTokenRepository
{
    /// <summary>Assigns the token to this user, taking it over from the account that held it before.</summary>
    Task RegisterAsync(Guid userId, string token, DateTime updatedAt, CancellationToken ct);
    /// <summary>Removes the token only while this user still holds it.</summary>
    Task UnregisterAsync(Guid userId, string token, CancellationToken ct);
    Task<IReadOnlyList<DeviceToken>> ListAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);
    /// <summary>Removes tokens the push provider rejected, whoever holds them.</summary>
    Task RemoveAsync(IReadOnlyCollection<string> tokens, CancellationToken ct);
}
