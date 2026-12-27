namespace ToeicSpace.BuildingBlocks.Messaging.Events;

/// <summary>Identity ended every session of the user, who must sign in again on each device.</summary>
public sealed record UserSessionsRevokedIntegrationEvent(Guid UserId) : IIntegrationEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
}
