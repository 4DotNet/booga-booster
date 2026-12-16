using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;

namespace FourDotnet.BoogaBooster.Queue.Abstractions;

/// <summary>
/// Public contract of the Queue module. Every ride has two independent lines: the
/// regular queue of groups that board together, and a single-riders line of
/// individuals who accept being seated next to a stranger. The service adds
/// arrivals to both, reports their state, and lets a boarding caller take from
/// them. Enqueuing publishes a <c>GroupQueuedIntegrationEvent</c> or a
/// <c>SingleRiderQueuedIntegrationEvent</c> as a side effect.
/// </summary>
public interface IRideQueueService
{
    /// <summary>
    /// Adds a group of <paramref name="groupSize"/> guests to the back of the
    /// given ride's queue, publishes a group-queued integration event for each group
    /// that joins the line, and returns the groups as enqueued.
    /// </summary>
    /// <remarks>
    /// An arrival larger than the ride's total seat capacity could never be seated in
    /// one boarding pass, so it is split into the smallest number of equally sized
    /// boardable groups, enqueued adjacently. Every other arrival joins the line as a
    /// single group, so the result usually holds exactly one entry.
    /// </remarks>
    /// <returns>The enqueued groups, in the order they now sit in the line.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">
    /// <paramref name="groupSize"/> is less than one.
    /// </exception>
    Task<IReadOnlyList<QueuedGroupDto>> EnqueueGroupAsync(Guid rideId, int groupSize, CancellationToken cancellationToken);

    /// <summary>
    /// Returns a snapshot of both of the given ride's lines: the groups and the
    /// single riders. A ride nobody has joined yet reports two empty lines.
    /// </summary>
    GetQueueStatusResponse GetStatus(Guid rideId);

    /// <summary>
    /// Removes the group identified by <paramref name="groupId"/> from the given
    /// ride's queue — wherever it currently sits in the line — and returns it, so a
    /// boarding caller can take a specific group it chose from a
    /// <see cref="GetStatus"/> snapshot (including a group behind the front when the
    /// front group is too large to board). The order of the remaining groups is
    /// preserved.
    /// </summary>
    /// <returns>
    /// The removed group, or <c>null</c> when no such group is in the ride's queue
    /// — for example it was already taken or the ride has no queue. A caller should
    /// treat <c>null</c> as "already gone" and move on rather than retry.
    /// </returns>
    Task<QueuedGroupDto?> TakeGroupAsync(Guid rideId, Guid groupId, CancellationToken cancellationToken);

    /// <summary>
    /// Generates one individual guest and appends them to the back of the given
    /// ride's single-riders line, publishing a single-rider-queued integration event.
    /// </summary>
    /// <returns>The person as enqueued.</returns>
    /// <remarks>
    /// Throws the module's domain validation exception when the ride's single-riders
    /// line is already at its maximum length; a caller filling the line should check
    /// capacity first.
    /// </remarks>
    Task<PersonDto> EnqueueSingleRiderAsync(Guid rideId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes up to <paramref name="count"/> individuals from the front of the given
    /// ride's single-riders line, in arrival order, and returns them. Single riders
    /// are interchangeable, so they are taken in bulk rather than by identity.
    /// </summary>
    /// <returns>
    /// Up to <paramref name="count"/> people — fewer when fewer are waiting, and an
    /// empty list when nobody is waiting, the ride has no single-riders line yet or
    /// <paramref name="count"/> is zero or less. This never throws for an empty line.
    /// </returns>
    Task<IReadOnlyList<PersonDto>> TakeSingleRidersAsync(Guid rideId, int count, CancellationToken cancellationToken);

    /// <summary>
    /// Returns individuals that were taken with <see cref="TakeSingleRidersAsync"/>
    /// but could not be seated to the <em>front</em> of the given ride's single-riders
    /// line, in their original relative order, so a failed boarding neither loses a
    /// guest nor costs them their place. The line's maximum length is not applied:
    /// these people were already admitted.
    /// </summary>
    Task RequeueSingleRidersAsync(Guid rideId, IReadOnlyList<PersonDto> people, CancellationToken cancellationToken);
}
