using FourDotnet.BoogaBooster.DigitalTwin.Abstractions;
using FourDotnet.BoogaBooster.DigitalTwin.Domain;
using Xunit;

namespace FourDotnet.BoogaBooster.DigitalTwin.Tests;

public sealed class SeatMoodTests
{
    private static readonly TimeSpan RestraintDelay = TimeSpan.FromSeconds(10);

    [Fact]
    public void ExperienceIntensity_ReachesTheOccupant()
    {
        var seat = new Seat(SeatPosition.Left);
        var passenger = Passenger.OfWeight(80d);
        seat.Board(passenger, RestraintDelay);

        seat.ExperienceIntensity(RideParameters.NeutralPreferredIntensity, 1d);

        Assert.True(passenger.Happiness > RideParameters.NeutralHappiness || passenger.Happiness == RideParameters.MaxMoodScore);
        Assert.Same(passenger, seat.Occupant);
    }

    [Fact]
    public void SufferOverGShock_ReachesTheOccupant()
    {
        var seat = new Seat(SeatPosition.Left);
        var passenger = Passenger.OfWeight(80d);
        seat.Board(passenger, RestraintDelay);

        seat.SufferOverGShock();

        Assert.Equal(RideParameters.OverGShock, passenger.Nausea);
    }

    [Fact]
    public void EmptySeat_IgnoresMoodCalls()
    {
        var seat = new Seat(SeatPosition.Right);

        var exception = Record.Exception(() =>
        {
            seat.ExperienceIntensity(50d, 1d);
            seat.SufferOverGShock();
        });

        Assert.Null(exception);
        Assert.Null(seat.Occupant);
    }
}
