using System.Diagnostics;
using FourDotnet.BoogaBooster.Core;
using FourDotnet.BoogaBooster.Core.Observability;
using FourDotnet.BoogaBooster.Queue.Abstractions;
using FourDotnet.BoogaBooster.Queue.Infrastructure;
using FourDotnet.BoogaBooster.Queue.Observability;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FourDotnet.BoogaBooster.Queue.Filling;

/// <summary>
/// Hosted background service that continuously fills each configured ride's queue
/// with arriving guests — a mix of lone guests and groups — four to eight at a time
/// (configurable), and each ride's single-riders line with one to three individuals
/// willing to sit beside a stranger, as an additional stream. The wait between cycles is re-drawn after every cycle from a
/// weather-dependent band: ten to thirty seconds in fair weather, thirty to sixty
/// once the weather turns bad. Timing runs off an injected
/// <see cref="TimeProvider"/> so the loop is deterministic under test, and arrivals
/// stop while a queue is at capacity.
/// </summary>
internal sealed class RideQueueFillerService : BackgroundService
{
    private const string FillOperationName = "FillRideQueue";

    /// <summary>
    /// Offsets <see cref="QueueModuleOptions.RandomSeed"/> for the single-riders
    /// generator, so a seeded run stays reproducible without the two streams
    /// mirroring each other's draws.
    /// </summary>
    private const int SinglesSeedOffset = 7919;

    private readonly IRideQueueService _queueService;
    private readonly IRideQueueStore _store;
    private readonly IWeatherInfluence _weatherInfluence;
    private readonly QueueModuleOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RideQueueFillerService> _logger;
    private readonly Random _rng;

    // The single-riders stream draws from its own generator so that adding it does
    // not shift a draw of the group-size or pacing streams: group sizes and intervals
    // are exactly what they would be without single riders, cycle after cycle. (Who
    // arrives still comes from the shared person generator, so names and weights do
    // differ once single riders are drawn from it too.)
    private readonly Random _singlesRng;

    public RideQueueFillerService(
        IRideQueueService queueService,
        IRideQueueStore store,
        IWeatherInfluence weatherInfluence,
        IOptions<QueueModuleOptions> options,
        TimeProvider timeProvider,
        ILogger<RideQueueFillerService> logger)
    {
        _queueService = queueService;
        _store = store;
        _weatherInfluence = weatherInfluence;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
        _rng = _options.RandomSeed is { } seed ? new Random(seed) : new Random();
        _singlesRng = _options.RandomSeed is { } singlesSeed
            ? new Random(unchecked(singlesSeed + SinglesSeedOffset))
            : new Random();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = PlanNextInterval();

        _logger.LogInformation(
            "Ride queue filler started for {RideCount} ride(s); first cycle in {Interval}.",
            _options.RideIds.Count,
            interval);

        using var timer = new PeriodicTimer(interval, _timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await RunFillCycleAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // A transient failure (an unreachable event bus, say) costs this
                    // cycle's arrivals, not every arrival for the rest of the host's
                    // life. The fill span already carries the error.
                    _logger.LogError(exception, "Ride queue fill cycle failed; retrying next cycle.");
                }

                // Re-draw against the weather as it stands right now: a downturn
                // stretches the wait before the next batch of guests turns up.
                timer.Period = PlanNextInterval();
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    /// <summary>
    /// Draws the wait before the next fill cycle from the interval band matching the
    /// current weather. Exposed for deterministic testing of the pacing without
    /// driving the timer.
    /// </summary>
    internal TimeSpan PlanNextInterval() =>
        IntervalPlanner.PlanFillInterval(_weatherInfluence.Current, _options, _rng);

    /// <summary>
    /// Runs a single fill cycle across every configured ride. Exposed for
    /// deterministic testing of the fill behaviour without driving the timer.
    /// </summary>
    internal async Task RunFillCycleAsync(CancellationToken cancellationToken)
    {
        foreach (var rideId in _options.RideIds)
        {
            await FillRideAsync(rideId, cancellationToken);
        }
    }

    /// <summary>
    /// Fills one ride's line. The pass acts every ten seconds at most, so it is worth
    /// a span of its own (ADR-0009) — including the passes that add nobody, which is
    /// the answer to "why is the line not growing".
    /// </summary>
    private async Task FillRideAsync(Guid rideId, CancellationToken cancellationToken)
    {
        using var activity = BoogaBoosterTelemetry.ActivitySource.StartActivity(FillOperationName);
        activity?.SetTag(QueueTelemetryAttributes.RideId, rideId);

        var groupsAdded = 0;
        var peopleAdded = 0;
        var singleRidersAdded = 0;

        try
        {
            // One weather read drives both arrival streams, so they always agree on
            // how inviting the ride looks this cycle.
            var niceWeather = _weatherInfluence.Current;

            var baseCount = ArrivalPlanner.PlanArrivalCount(
                _options.MinArrivalsPerCycle,
                _options.MaxArrivalsPerCycle,
                _rng);

            // Track the crowd to the weather: scale the planned headcount by the latest
            // NiceWeather indicator before partitioning into groups. In the worst
            // weather this floors to zero and nobody arrives this cycle.
            var totalPeople = ArrivalPlanner.ScaleForWeather(baseCount, niceWeather, _options);

            if (totalPeople > 0)
            {
                var groupSizes = ArrivalPlanner.PlanGroupSizes(
                    totalPeople,
                    _options.MinGroupSize,
                    _options.MaxGroupSize,
                    _rng);

                var queue = _store.GetOrCreate(rideId);

                foreach (var size in groupSizes)
                {
                    if (!queue.CanAccept(size))
                    {
                        _logger.LogDebug(
                            "Ride {RideId} queue is full ({PeopleWaiting}/{Max}); skipping remaining arrivals.",
                            rideId,
                            queue.PeopleWaiting,
                            queue.MaxPeople);
                        break;
                    }

                    var enqueued = await _queueService.EnqueueGroupAsync(rideId, size, cancellationToken);

                    // A party too large to board in one pass joins as several groups, so
                    // count what actually went into the line rather than what was planned.
                    groupsAdded += enqueued.Count;
                    peopleAdded += enqueued.Sum(group => group.Size);
                }
            }

            // The single-riders stream is additional: planned after the groups, from
            // its own bounds and its own generator, so it never eats into the group
            // headcount. Bad weather suppresses lone guests exactly as it does parties.
            singleRidersAdded = await FillSingleRidersAsync(rideId, niceWeather, cancellationToken);
        }
        catch (Exception exception)
        {
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
            throw;
        }
        finally
        {
            if (activity is not null)
            {
                activity.SetTag(QueueTelemetryAttributes.GroupsAdded, groupsAdded);
                activity.SetTag(QueueTelemetryAttributes.PeopleAdded, peopleAdded);
                activity.SetTag(QueueTelemetryAttributes.SingleRidersAdded, singleRidersAdded);
            }
        }
    }

    /// <summary>
    /// Adds this cycle's single riders to the ride's single-riders line, one at a
    /// time, stopping early once the line is at its own capacity. Returns how many
    /// joined.
    /// </summary>
    private async Task<int> FillSingleRidersAsync(Guid rideId, double niceWeather, CancellationToken cancellationToken)
    {
        var baseCount = ArrivalPlanner.PlanArrivalCount(
            _options.MinSingleArrivalsPerCycle,
            _options.MaxSingleArrivalsPerCycle,
            _singlesRng);

        var count = ArrivalPlanner.ScaleForWeather(baseCount, niceWeather, _options);
        if (count == 0)
        {
            return 0;
        }

        var line = _store.GetOrCreateSingles(rideId);
        var added = 0;

        for (; added < count; added++)
        {
            if (!line.CanAccept(1))
            {
                _logger.LogDebug(
                    "Ride {RideId} single-riders line is full ({SingleRidersWaiting}/{Max}); skipping remaining single riders.",
                    rideId,
                    line.PeopleWaiting,
                    line.MaxPeople);
                break;
            }

            try
            {
                await _queueService.EnqueueSingleRiderAsync(rideId, cancellationToken);
            }
            catch (DomainValidationException) when (!line.CanAccept(1))
            {
                // A loading pass returned riders to the front between the check and the
                // add and filled the line: normal contention, not a failed cycle.
                _logger.LogDebug(
                    "Ride {RideId} single-riders line filled up while adding; skipping remaining single riders.",
                    rideId);
                break;
            }
        }

        return added;
    }
}
