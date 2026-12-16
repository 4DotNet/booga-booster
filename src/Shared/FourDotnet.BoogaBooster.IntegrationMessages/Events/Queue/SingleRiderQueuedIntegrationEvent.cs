namespace FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;

/// <summary>
/// Published by the Queue module whenever an individual guest joins a ride's
/// single-riders line. Mirrors <see cref="GroupQueuedIntegrationEvent"/> for the
/// lone-guest arrival stream so downstream modules can react to it the same way.
/// </summary>
[TopicName("single-rider-queued")]
public sealed record SingleRiderQueuedIntegrationEvent(
    Guid RideId,
    long PersonNumber,
    DateTimeOffset QueuedAt) : IIntegrationEvent;
