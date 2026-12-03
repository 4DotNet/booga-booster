namespace FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;

/// <summary>
/// Published by the Queue module whenever an individual guest joins a ride's
/// single-riders line. Mirrors <see cref="GroupQueuedIntegrationEvent"/> for the
/// second arrival stream; carries the person's number rather than a group id
/// because a single rider has no group.
/// </summary>
[TopicName("single-rider-queued")]
public sealed record SingleRiderQueuedIntegrationEvent(
    Guid RideId,
    long PersonNumber,
    DateTimeOffset QueuedAt) : IIntegrationEvent;
