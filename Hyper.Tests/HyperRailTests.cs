using Site.Pages;

namespace Hyper.Tests;

public sealed class HyperRailTests
{
    private sealed class Clock : TimeProvider
    {
        public long Tick { get; set; }
        public override long TimestampFrequency => 5;
        public override long GetTimestamp() => Tick;
    }

    [Fact]
    public void InvalidPresentationValuesAreRejected()
    {
        Assert.Equal("#001020", Color.Rgb(0x1020).Css);
        Assert.Throws<ArgumentOutOfRangeException>(() => Color.Rgb(0x1000000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoxShadow(Color.Current, blur: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Stroke(Color.Current, dashes: [1, -1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Stroke(Color.Current, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle { LineHeight = -1 });
    }

    [Fact]
    public void HoldingTheSignalsLetsTheCurrentTrainClearBeforeTheNextGrant()
    {
        var clock = new Clock();
        var network = new RailNetwork(clock);
        network.Change(RailAction.Hold);
        clock.Tick = 40;
        var held = network.Read();
        Assert.Equal(-1, held.Occupant);
        Assert.True(held.Trains[1].Waiting);
        Assert.True(held.Trains[2].Waiting);
        Assert.Equal(2, held.Next);
        network.Prioritise(1);
        var reserved = network.Read();
        Assert.True(reserved.Slots[1] < reserved.Slots[2]);
        clock.Tick++;
        Assert.Equal(1, network.Read().Occupant);
        network.Prioritise(2);
        clock.Tick++;
        Assert.Equal(1, network.Read().Occupant);
        clock.Tick = 90;
        Assert.Equal(2, network.Read().Occupant);
    }

    [Fact]
    public void AutomaticDispatchRecoversAndNeverGrantsConflictingRoutes()
    {
        var clock = new Clock();
        var network = new RailNetwork(clock);
        network.Change(RailAction.Hold);
        network.Change(RailAction.Fast);
        var served = new HashSet<int>();
        for (clock.Tick = 1; clock.Tick < 1000; clock.Tick++)
        {
            var frame = network.Read();
            Assert.InRange(frame.Trains.Count(t => t.Inside), 0, 1);
            if (clock.Tick > 75 && frame.Occupant >= 0) served.Add(frame.Occupant);
        }
        Assert.Equal(4, served.Count);
        Assert.Equal(1, network.Read().Speed);
        Assert.Equal(0, network.Read().HoldSeconds);
    }
}
