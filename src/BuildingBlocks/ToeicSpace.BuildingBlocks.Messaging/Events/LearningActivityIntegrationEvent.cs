namespace ToeicSpace.BuildingBlocks.Messaging.Events;

public sealed record LearningActivityIntegrationEvent(
    Guid Id, DateTime OccurredOn, string Activity, Guid ResourceId,
    Guid[] RecipientIds, string DisplayName) : IIntegrationEvent;
