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
/// Drains a ride's waiting line into its free seats while the ride is
/// <see cref="RideState.Loading"/>. Each pass repeatedly boards the first waiting
/// group that fits the remaining capacity — looking ahead past a too-large front
/// group to the next two groups to backfill smaller ones — and stops when no group
/// in that window fits (the ride is full) or the queue empties. Only then, in the
/// same pass, does it top up every remaining free seat — including the seat beside
/// a lone rider — with guests from the single-riders line, so groups always keep
/// priority and are never split. Because a pass is idempotent and re-runs every
/// simulation tick, a group or single rider that joins while the ride is still
/// loading boards on a later tick.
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
            // Phase 1 — groups, exactly as before single riders existed. Each exit
            // below means "no further group can be placed in this pass".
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

            // Phase 2 — only now that no group fits, top up every remaining free seat
            // (including the seat beside a lone rider) with single riders.
            singleRidersSeated = await TopUpWithSingleRidersAsync(_queueService, rideId, cancellationToken)
                .ConfigureAwait(false);
            if (singleRidersSeated > 0)
            {
                activity ??= StartPassActivity(rideId);
                passengersBoarded += singleRidersSeated;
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
    /// The second phase of a loading pass: seats single riders into every free seat
    /// the group phase left, longest-waiting first, and returns how many were
    /// seated. A no-op (returning zero) when the ride has left
    /// <see cref="RideState.Loading"/>, has no free seat, or nobody is waiting.
    /// </summary>
    /// <remarks>
    /// Riders are taken in one bulk operation, then clamped to the free seats as they
    /// stand right before seating; the store lock is the final arbiter. Any rider
    /// taken but not seated — the excess of a clamp, or everyone when seating throws —
    /// is returned to the front of the single-riders line so no guest is lost.
    /// </remarks>
    private async Task<int> TopUpWithSingleRidersAsync(
        IRideQueueService queueService,
        Guid rideId,
        CancellationToken cancellationToken)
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

        var taken = await queueService
            .TakeSingleRidersAsync(rideId, freeSeats, cancellationToken)
            .ConfigureAwait(false);
        if (taken.Count == 0)
        {
            return 0; // Nobody in the single-riders line.
        }

        var seatable = Math.Min(taken.Count, _store.FreeSeatCount);
        var riders = taken.Take(seatable).ToArray();
        var leftOver = taken.Skip(seatable).ToArray();

        try
        {
            if (riders.Length > 0)
            {
                _store.SeatSingleRiders([.. riders.Select(rider => new PassengerWeight(rider.WeightInKilograms))]);
            }
        }
        catch (Exception seatingFailure)
        {
            // Nobody was seated (the domain seats all or none): everyone goes back.
            try
            {
                await RequeueAsync(queueService, rideId, taken).ConfigureAwait(false);
            }
            catch (Exception requeueFailure)
            {
                // Surface both: the seating failure is the cause, the requeue failure
                // is why guests went missing.
                throw new AggregateException(seatingFailure, requeueFailure);
            }

            throw;
        }

        if (leftOver.Length > 0)
        {
            await RequeueAsync(queueService, rideId, leftOver).ConfigureAwait(false);
        }

        if (riders.Length > 0)
        {
            BoogaBoosterTelemetry.PassengersBoarded.Add(riders.Length);

            _logger.LogInformation(
                "Seated {Count} single rider(s) on ride {RideId}; {FreeSeats} seat(s) still free.",
                riders.Length,
                rideId,
                _store.FreeSeatCount);
        }

        return riders.Length;
    }

    /// <summary>
    /// Returns single riders who were taken but not seated to the front of the line.
    /// Not cancellable: dropping guests is worse than finishing the compensation.
    /// If even that fails, the person numbers are logged so the loss is traceable.
    /// </summary>
    private async Task RequeueAsync(IRideQueueService queueService, Guid rideId, IReadOnlyList<PersonDto> people)
    {
        try
        {
            await queueService
                .RequeueSingleRidersAsync(rideId, people, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Could not return {Count} single rider(s) {PersonNumbers} to ride {RideId}'s single-riders line.",
                people.Count,
                people.Select(person => person.Number).ToArray(),
                rideId);
            throw;
        }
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
