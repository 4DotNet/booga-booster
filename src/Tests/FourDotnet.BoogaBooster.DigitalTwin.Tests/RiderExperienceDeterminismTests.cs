using Bogus;
using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Application;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

/// <summary>
/// Mood evolution is a pure function of the moods and the felt G-force on each fixed
/// tick (rider-experience spec, "Mood evolution is deterministic";
/// <c>docs/06-rider-experience.md</c> §6.6): replaying a seeded ride with the same
/// operator inputs must reproduce every passenger's mood at every tick, bit for bit.
/// </summary>
public class RiderExperienceDeterminismTests
{
    private const int Seed = 20261209;
    private const int SecondsToSecureRestraints = 12;
    private const int SecondsOfRiding = 20;
    private const int TicksPerSecond = 120;

    [Fact]
    public void ReplayingASeededRide_ReproducesEveryMoodAtEveryTick()
    {
        var first = RunSeededRide();
        var second = RunSeededRide();

        Assert.Equal(first.Length, second.Length);
        for (var tick = 0; tick < first.Length; tick++)
        {
            // Exact equality — determinism means identical bits, not "close enough".
            Assert.Equal(first[tick], second[tick]);
        }
    }

    [Fact]
    public void TheSeededRide_ActuallyMovesTheMoods()
    {
        // Guards the replay test against passing vacuously on a ride that never
        // changes anybody's mood.
        var moods = RunSeededRide();

        Assert.NotEqual(moods[0], moods[^1]);
    }

    /// <summary>
    /// Boards a full, balanced ride of guests with seeded moods, starts it at full
    /// power and records every seat's (happiness, nausea) after every riding tick.
    /// </summary>
    private static double[][] RunSeededRide()
    {
        var faker = new Faker { Random = new Randomizer(Seed) };
        var sampler = new RandomRideEventSampler(Seed);
        var ride = Ride.Create();
        ride.RequestTransition(RideState.Loading);

        const int GroupSize = 4;
        var seats = RideParameters.HubCount * RideParameters.GondolasPerHub * RideParameters.SeatsPerGondola;
        for (var boarded = 0; boarded < seats; boarded += GroupSize)
        {
            // Equal weights keep the load balanced whichever gondolas the sampler picks;
            // the moods vary, including low preferences that the ride will overwhelm.
            var group = Enumerable.Range(0, GroupSize)
                .Select(_ => new Passenger(
                    new PassengerWeight(RideParameters.DefaultPassengerKg),
                    new Rating(faker.Random.Double(40, 90)),
                    new Rating(faker.Random.Double(0, 100)),
                    new Rating(faker.Random.Double(0, 20))))
                .ToArray();
            ride.BoardGroup(group, sampler.NextRestraintCloseDelay, sampler.NextGondolaSelection);
        }

        Step(ride, SecondsToSecureRestraints * TicksPerSecond);
        ride.RequestTransition(RideState.Safe);
        ride.RequestTransition(RideState.Started);
        ride.SetMainEnginePower(new EnginePower(100));
        ride.SetHubEnginePower(new EnginePower(100));

        var occupants = ride.Mill.Hubs
            .SelectMany(hub => hub.Gondolas)
            .SelectMany(gondola => new[] { gondola.GetSeat(SeatPosition.Left), gondola.GetSeat(SeatPosition.Right) })
            .Select(seat => seat.Occupant)
            .OfType<Passenger>()
            .ToArray();
        Assert.Equal(seats, occupants.Length);

        var moods = new double[SecondsOfRiding * TicksPerSecond][];
        for (var tick = 0; tick < moods.Length; tick++)
        {
            ride.Advance(RideParameters.TimeStep);

            var snapshot = new double[occupants.Length * 2];
            for (var i = 0; i < occupants.Length; i++)
            {
                snapshot[2 * i] = occupants[i].Happiness.Value;
                snapshot[(2 * i) + 1] = occupants[i].Nausea.Value;
            }

            moods[tick] = snapshot;
        }

        return moods;
    }

    private static void Step(Ride ride, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            ride.Advance(RideParameters.TimeStep);
        }
    }
}
