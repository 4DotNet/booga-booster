using System.Diagnostics;
using FourDotnet.BoogaBooster.Core.Observability;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using FourDotnet.BoogaBooster.DigitalTwin.Observability;
using FourDotnet.BoogaBooster.Queue.Abstractions;
using FourDotnet.BoogaBooster.Queue.Abstractions.DataTransferObjects;
using Microsoft.Extensions.Logging;

namespace FourDotnet.BoogaBooster.DigitalTwin.Application;

/// <summary>
/// Drains a ride's waiting lines into its free seats while the ride is
/// <see cref="RideState.Loading"/>, in two phases. The group phase repeatedly boards
/// the first waiting group that fits the remaining empty gondolas — looking ahead
/// past a too-large front group to the next two groups to backfill smaller ones —
/// and stops when no group in that window fits or the queue empties. Only then does
/// the top-up phase seat individuals from the single-riders line into every seat
/// still free, including the seat beside a stranger. Because a pass is idempotent
/// and re-runs every simulation tick, a group or single rider that joins while the
/// ride is still loading boards on a later tick.
/// </summary>
/// <remarks>
/// The Queue contract (<see cref="IRideQueueService"/>) is an optional dependency so
/// the DigitalTwin module still resolves on its own: when the Queue module is not
/// present, every loading pass is a no-op.
/// </remarks>
public sealed class RideLoadingCoordinator
{
    /// <summary>How far past the front of the line a pass looks to backfill a fitting group.</summary>
    private const int LookAheadWindow = 3;

    private const string LoadingPassOperationName = "RideLoadingPass";

    private readonly IRideStore _store;
    private readonly ILogger<RideLoadingCoordinator> _logger;
    private readonly IRideQueueService? _queueService;

    public RideLoadingCoordinator(
        IRideStore store,
        ILogger<RideLoadingCoordinator> logger,
        IRideQueueService? queueService = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _queueService = queueService;
    }

    /// <summary>
    /// Runs a single loading pass for <paramref name="rideId"/>. Does nothing unless
    /// the ride is <see cref="RideState.Loading"/> and the Queue module is wired up.
    /// </summary>
    /// <remarks>
    /// The pass instruments itself, so the 120 Hz caller needs neither a return value
    /// to inspect nor any knowledge of what a pass did (design D5). It spans only the
    /// passes worth a span — one that boarded somebody, or one that threw — because a
    /// pass runs every simulation tick and almost all of them do nothing (design D4).
    /// The activity is therefore started lazily and covers the rest of the pass.
    /// </remarks>
    public async Task RunLoadingPassAsync(Guid rideId, CancellationToken cancellationToken)
    {
        if (_queueService is null || _store.CurrentState != RideState.Loading)
        {
            return;
        }

        Activity? activity = null;
        var groupsBoarded = 0;
        var passengersBoarded = 0;
        var singleRidersSeated = 0;

        try
        {
            // Phase 1 — groups, exactly as before. Every exit is a `break` so that the
            // top-up starts precisely where group loading can place no further group.
            while (!cancellationToken.IsCancellationRequested)
            {
                var emptyGondolas = _store.EmptyGondolaCount;
                if (emptyGondolas <= 0)
                {
                    break; // No empty gondola left to seat a fresh group.
                }

                var status = _queueService.GetStatus(rideId);
                if (status.Groups.Count == 0)
                {
                    break; // No group waiting.
                }

                var chosen = FirstFittingGroup(status.Groups, emptyGondolas);
                if (chosen is null)
                {
                    break; // None of the first three waiting groups fit.
                }

                var taken = await _queueService
                    .TakeGroupAsync(rideId, chosen.GroupId, cancellationToken)
                    .ConfigureAwait(false);
                if (taken is null)
                {
                    continue; // The group was already gone; re-read the line and retry.
                }

                var members = taken.People
                    .Select(person => new PassengerWeight(person.WeightInKilograms))
                    .ToArray();
                _store.BoardGroup(members);

                activity ??= StartPassActivity(rideId);
                groupsBoarded++;
                passengersBoarded += members.Length;

                BoogaBoosterTelemetry.PassengersBoarded.Add(members.Length);

                _logger.LogInformation(
                    "Boarded group {GroupId} of {Size} onto ride {RideId}; {EmptyGondolas} gondola(s) still free.",
                    taken.GroupId,
                    taken.Size,
                    rideId,
                    _store.EmptyGondolaCount);
            }

            // Phase 2 — top up every remaining free seat with single riders.
            var seated = await TopUpWithSingleRidersAsync(rideId, cancellationToken).ConfigureAwait(false);
            if (seated > 0)
            {
                activity ??= StartPassActivity(rideId);
                singleRidersSeated = seated;
                passengersBoarded += seated;
            }
        }
        catch (Exception exception)
        {
            // A pass that threw is worth a span even if it boarded nobody: the caller
            // logs and continues, so without this the broken pass leaves no trace.
            activity ??= StartPassActivity(rideId);
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
            throw;
        }
        finally
        {
            if (activity is not null)
            {
                activity.SetTag(RideTelemetryAttributes.GroupsBoarded, groupsBoarded);
                activity.SetTag(RideTelemetryAttributes.PassengersBoarded, passengersBoarded);
                activity.SetTag(RideTelemetryAttributes.SingleRidersSeated, singleRidersSeated);
                activity.Dispose();
            }
        }
    }

    /// <summary>
    /// The top-up phase: seats as many single riders as there are free seats, taken
    /// from the front of the single-riders line in arrival order. Does nothing when
    /// the ride has left <see cref="RideState.Loading"/>, has no free seat, or nobody
    /// is waiting. Riders that were taken but cannot be seated go back to the front
    /// of the line in their original order, so no guest is lost.
    /// </summary>
    /// <returns>How many single riders were seated.</returns>
    private async Task<int> TopUpWithSingleRidersAsync(Guid rideId, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested || _store.CurrentState != RideState.Loading)
        {
            return 0;
        }

        var freeSeats = _store.FreeSeatCount;
        if (freeSeats <= 0)
        {
            return 0; // The ride is full.
        }

        var taken = await _queueService!
            .TakeSingleRidersAsync(rideId, freeSeats, cancellationToken)
            .ConfigureAwait(false);
        if (taken.Count == 0)
        {
            return 0; // Nobody in the single-riders line.
        }

        // The store lock is the arbiter: re-read capacity right before seating so a
        // concurrent writer can at worst leave riders un-seated, never lose them.
        var seatable = Math.Min(taken.Count, _store.FreeSeatCount);
        var toSeat = taken.Take(seatable).ToArray();
        var unseated = taken.Skip(seatable).ToArray();

        if (toSeat.Length > 0)
        {
            try
            {
                _store.SeatSingleRiders([.. toSeat.Select(person => new PassengerWeight(person.WeightInKilograms))]);
            }
            catch
            {
                // Seating is all-or-nothing, so everyone taken goes back. Not cancellable:
                // abandoning the requeue would make these guests vanish.
                await _queueService.RequeueSingleRidersAsync(rideId, taken, CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }

        if (unseated.Length > 0)
        {
            await _queueService.RequeueSingleRidersAsync(rideId, unseated, CancellationToken.None).ConfigureAwait(false);
        }

        if (toSeat.Length > 0)
        {
            BoogaBoosterTelemetry.PassengersBoarded.Add(toSeat.Length);

            _logger.LogInformation(
                "Seated {Count} single rider(s) onto ride {RideId}; {FreeSeats} seat(s) still free.",
                toSeat.Length,
                rideId,
                _store.FreeSeatCount);
        }

        return toSeat.Length;
    }

    private static Activity? StartPassActivity(Guid rideId)
    {
        var activity = BoogaBoosterTelemetry.ActivitySource.StartActivity(LoadingPassOperationName);
        activity?.SetTag(RideTelemetryAttributes.RideId, rideId);
        return activity;
    }

    /// <summary>
    /// The first group within the look-ahead window (the front three) whose members
    /// all fit the remaining <paramref name="emptyGondolas"/>, or <c>null</c> when
    /// none of them fit. A group of <c>N</c> needs <c>ceil(N / 2)</c> empty gondolas.
    /// </summary>
    private static QueuedGroupDto? FirstFittingGroup(IReadOnlyList<QueuedGroupDto> groups, int emptyGondolas)
    {
        var window = Math.Min(groups.Count, LookAheadWindow);
        for (var i = 0; i < window; i++)
        {
            var group = groups[i];
            var requiredGondolas = (group.Size + 1) / 2;
            if (requiredGondolas <= emptyGondolas)
            {
                return group;
            }
        }

        return null;
    }
}
