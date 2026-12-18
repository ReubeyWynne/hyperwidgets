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
    public void ViewersShareTheClockAndOnlyOneCanHoldTheSameDeparture()
    {
        var clock = new Clock();
        var network = new RailNetwork(clock);
        var before = network.Read();
        var stop = before.Trains.First(t => t.CanHold).Stop;
        int accepted = 0;
        Parallel.For(0, 16, _ =>
        {
            if (network.Dispatch(stop, true)) Interlocked.Increment(ref accepted);
        });
        Assert.Equal(1, accepted);
        Assert.True(before.Trains.First(t => t.Stop == stop).CanHold);
        Assert.False(network.Read().Trains.First(t => t.Stop == stop).CanHold);
        clock.Tick = 10;
        var after = network.Read();
        Assert.Equal(before.Seconds + 2 * RailNetwork.DefaultSpeed, after.Seconds);
        Assert.Same(after, network.Read());
        Assert.True(network.Dispatch(stop, false));
    }

    [Fact]
    public void SpeedChangesApplyFromNowOnAndZeroPausesTheRailway()
    {
        var clock = new Clock();
        var network = new RailNetwork(clock);
        var start = network.Read().Seconds;

        clock.Tick = 5;
        Assert.True(network.SetSpeed(1));
        Assert.Equal(start + RailNetwork.DefaultSpeed, network.Read().Seconds);

        clock.Tick = 10;
        Assert.Equal(start + RailNetwork.DefaultSpeed + 1, network.Read().Seconds);

        Assert.True(network.SetSpeed(0));
        var paused = network.Read().Seconds;
        clock.Tick = 500;
        Assert.Equal(paused, network.Read().Seconds);

        Assert.False(network.SetSpeed(3));
        Assert.Equal(0, network.Speed);
    }
}
