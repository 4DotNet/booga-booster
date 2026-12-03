using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects.GetQueueStatus;

namespace FourDotnet.BoogaBooster.Queue.Abstractions;

/// <summary>
/// Public contract of the Queue module. Adds arriving groups to a ride's waiting
/// line and reports the current line state. Enqueuing a group publishes a
/// <c>GroupQueuedIntegrationEvent</c> as a side effect.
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

    /// <summary>Returns a snapshot of the given ride's waiting line.</summary>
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
    /// Generates one individual guest, appends them to the back of the given ride's
    /// single-riders line and publishes a single-rider-queued integration event.
    /// </summary>
    /// <returns>The person as enqueued.</returns>
    /// <exception cref="System.Exception">
    /// A <c>DomainValidationException</c> when the single-riders line is at its maximum length.
    /// </exception>
    Task<PersonDto> EnqueueSingleRiderAsync(Guid rideId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes up to <paramref name="count"/> single riders from the front of the
    /// given ride's single-riders line, in arrival order, and returns them.
    /// </summary>
    /// <returns>
    /// Up to <paramref name="count"/> people — fewer when the line is shorter, and an
    /// empty list when the line is empty, the ride has no single-riders line yet, or
    /// <paramref name="count"/> is zero or negative. Never throws for an empty line.
    /// </returns>
    /// <remarks>
    /// The places of the riders taken stay reserved in the line until the boarding is
    /// settled with either <see cref="ConfirmSingleRidersBoardedAsync"/> (seated) or
    /// <see cref="RequeueSingleRidersAsync"/> (not seated). Every take MUST be settled.
    /// </remarks>
    Task<IReadOnlyList<PersonDto>> TakeSingleRidersAsync(Guid rideId, int count, CancellationToken cancellationToken);

    /// <summary>
    /// Settles a successful boarding: releases the line places reserved for
    /// <paramref name="count"/> single riders taken with
    /// <see cref="TakeSingleRidersAsync"/> who are now seated.
    /// </summary>
    Task ConfirmSingleRidersBoardedAsync(Guid rideId, int count, CancellationToken cancellationToken);

    /// <summary>
    /// Returns single riders that were taken but could not be seated to the
    /// <b>front</b> of the given ride's single-riders line, preserving their relative
    /// order, so they are the next to be taken. A compensation for a failed boarding;
    /// the riders return into the places reserved for them when they were taken, so
    /// the line never exceeds its capacity and new arrivals cannot have taken them.
    /// </summary>
    Task RequeueSingleRidersAsync(Guid rideId, IReadOnlyList<PersonDto> people, CancellationToken cancellationToken);
}
