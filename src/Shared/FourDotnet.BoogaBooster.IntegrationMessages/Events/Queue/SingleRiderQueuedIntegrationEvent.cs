namespace FourDotnet.BoogaBooster.IntegrationMessages.Events.Queue;

/// <summary>
/// Published by the Queue module whenever an individual guest joins a ride's
/// single-riders line — a guest who has agreed to be seated beside a stranger to
/// fill a seat a group left free. Mirrors <see cref="GroupQueuedIntegrationEvent"/>
/// so downstream modules can react to lone arrivals as they can to group arrivals.
/// </summary>
[TopicName("single-rider-queued")]
public sealed record SingleRiderQueuedIntegrationEvent(
    Guid RideId,
    long PersonNumber,
    DateTimeOffset QueuedAt) : IIntegrationEvent;
