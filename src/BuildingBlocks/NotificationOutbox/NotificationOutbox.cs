using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ToeicSpace.BuildingBlocks.Messaging;
using ToeicSpace.BuildingBlocks.Messaging.Events;

namespace ToeicSpace.BuildingBlocks.NotificationOutbox;

internal sealed class PendingNotification
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Payload { get; set; } = "";

    public static void Configure(ModelBuilder model)
    {
        var entity = model.Entity<PendingNotification>();
        entity.ToTable("NotificationOutbox");
        entity.HasIndex(x => x.CreatedAt);
    }

    public static void Queue(DbContext db, string activity, Guid resource, IEnumerable<Guid> users,
        string name, Guid? eventId = null)
    {
        var recipients = users.Where(x => x != Guid.Empty).Distinct().ToArray();
        if (recipients.Length == 0) return;
        var message = new LearningActivityIntegrationEvent(eventId ?? Guid.NewGuid(), DateTime.UtcNow,
            activity, resource, recipients, name);
        db.Add(new PendingNotification
        {
            Id = message.Id, CreatedAt = message.OccurredOn, Payload = JsonSerializer.Serialize(message)
        });
    }
}

internal sealed class NotificationDispatcher<T>(IServiceScopeFactory scopes,
    ILogger<NotificationDispatcher<T>> logger) : BackgroundService where T : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<T>();
                var publisher = scope.ServiceProvider.GetRequiredService<IIntegrationEventPublisher>();
                var batch = await db.Set<PendingNotification>().OrderBy(x => x.CreatedAt)
                    .Take(50).ToListAsync(token);
                foreach (var row in batch)
                {
                    await publisher.PublishAsync(JsonSerializer.Deserialize<LearningActivityIntegrationEvent>(row.Payload)!, token);
                    db.Remove(row);
                }
                if (batch.Count > 0) await db.SaveChangesAsync(token);
                if (batch.Count == 50) continue;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to dispatch notification outbox for {Context}", typeof(T).Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(3), token);
        }
    }
}
