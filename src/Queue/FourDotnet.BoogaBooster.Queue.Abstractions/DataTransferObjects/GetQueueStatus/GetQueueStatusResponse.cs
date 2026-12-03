namespace FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;

/// <summary>
/// The response for the GetQueueStatus feature: a snapshot of a ride's waiting
/// line — the groups in arrival order plus the aggregate group and people counts,
/// and the separate line of single riders. <paramref name="AverageHappiness"/> is the
/// mean current happiness of everyone waiting (groups and single riders), or
/// <c>null</c> when nobody is.
/// </summary>
/// <remarks>
/// <see cref="PeopleWaiting"/> counts people waiting in groups only; single riders
/// are reported in <see cref="SingleRidersWaiting"/> so the meaning of the group
/// figures is unchanged. <see cref="TotalPeopleWaiting"/> is the headline sum.
/// </remarks>
public sealed record GetQueueStatusResponse(
    Guid RideId,
    int GroupCount,
    int PeopleWaiting,
    IReadOnlyList<QueuedGroupDto> Groups,
    int SingleRidersWaiting,
    IReadOnlyList<PersonDto> SingleRiders,
    double? AverageHappiness)
{
    /// <summary>Everyone waiting for the ride: people in groups plus single riders.</summary>
    public int TotalPeopleWaiting => PeopleWaiting + SingleRidersWaiting;
}
