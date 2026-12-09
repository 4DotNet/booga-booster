namespace FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;

/// <summary>
/// The response for the GetQueueStatus feature: one snapshot of both of a ride's
/// lines — the groups in arrival order with their group and people counts, and the
/// single-riders line in arrival order with its own count.
/// </summary>
/// <param name="RideId">The ride whose lines these are.</param>
/// <param name="GroupCount">How many groups are waiting in the regular queue.</param>
/// <param name="PeopleWaiting">
/// How many people are waiting <em>in groups</em>. Single riders are never counted
/// here, so the figure keeps the meaning the group-loading path relies on.
/// </param>
/// <param name="Groups">The waiting groups, in arrival order.</param>
/// <param name="SingleRidersWaiting">How many single riders are waiting.</param>
/// <param name="SingleRiders">The waiting single riders, in arrival order.</param>
public sealed record GetQueueStatusResponse(
    Guid RideId,
    int GroupCount,
    int PeopleWaiting,
    IReadOnlyList<QueuedGroupDto> Groups,
    int SingleRidersWaiting,
    IReadOnlyList<PersonDto> SingleRiders)
{
    /// <summary>Everyone waiting for the ride: people in groups plus single riders.</summary>
    public int TotalPeopleWaiting => PeopleWaiting + SingleRidersWaiting;
}
