using Microsoft.EntityFrameworkCore;
using ToeicSpace.Notification.Application.Interfaces;
using ToeicSpace.Notification.Domain.Entities;

namespace ToeicSpace.Notification.Infrastructure.Persistence.Repositories;

public sealed class DeviceTokenRepository(NotificationDbContext db) : IDeviceTokenRepository
{
    // Every push goes to all devices of the user, so an account must not collect tokens without limit.
    private const int MaxDevicesPerUser = 10;

    public async Task RegisterAsync(Guid userId, string token, DateTime updatedAt, CancellationToken ct)
    {
        await StoreAsync(userId, token, updatedAt, ct);

        var excess = await db.DeviceTokens.Where(x => x.UserId == userId)
            .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.Id)
            .Skip(MaxDevicesPerUser).Select(x => x.Id).ToListAsync(ct);
        if (excess.Count > 0)
            await db.DeviceTokens.Where(x => x.UserId == userId && excess.Contains(x.Id)).ExecuteDeleteAsync(ct);
    }

    public Task RemoveForUserAsync(Guid userId, DateTime registeredUntil, CancellationToken ct) =>
        db.DeviceTokens.Where(x => x.UserId == userId && x.UpdatedAt <= registeredUntil).ExecuteDeleteAsync(ct);

    private async Task StoreAsync(Guid userId, string token, DateTime updatedAt, CancellationToken ct)
    {
        if (await AssignAsync(userId, token, updatedAt, ct))
            return;

        var entry = db.DeviceTokens.Add(new DeviceToken(userId, token, updatedAt));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (PersistenceExceptionTranslator.IsDuplicateKey(exception))
        {
            // The same device registered concurrently. The row exists now, so assign it.
            await AssignAsync(userId, token, updatedAt, ct);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    public Task UnregisterAsync(Guid userId, string token, CancellationToken ct) =>
        db.DeviceTokens.Where(x => x.Token == token && x.UserId == userId).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<DeviceToken>> ListAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct) =>
        await db.DeviceTokens.AsNoTracking().Where(x => userIds.Contains(x.UserId)).ToListAsync(ct);

    public Task RemoveAsync(IReadOnlyCollection<string> tokens, CancellationToken ct) =>
        db.DeviceTokens.Where(x => tokens.Contains(x.Token)).ExecuteDeleteAsync(ct);

    private async Task<bool> AssignAsync(Guid userId, string token, DateTime updatedAt, CancellationToken ct) =>
        await db.DeviceTokens.Where(x => x.Token == token).ExecuteUpdateAsync(updates => updates
            .SetProperty(x => x.UserId, userId)
            .SetProperty(x => x.UpdatedAt, updatedAt), ct) > 0;
}
