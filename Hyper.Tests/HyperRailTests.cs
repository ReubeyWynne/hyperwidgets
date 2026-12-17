using Site.Pages;

namespace Hyper.Tests;

public sealed class HyperRailTests
{
    private sealed class Clock : TimeProvider
    {
        public long Tick { get; set; }
        public override long TimestampFrequency => 2;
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
    public void ClosureQueuesEveryLineAndExpiresWithoutAnotherRequest()
    {
        var clock = new Clock();
        var network = new RailNetwork(clock);
        network.Change(RailAction.Fast);
        network.Change(RailAction.Close);
        clock.Tick = 30;
        var frame = network.Read();
        Assert.True(frame.Closed);
        Assert.Equal(4, frame.Speed);
        Assert.Equal(12, frame.Trains.Length);
        Assert.All(frame.Trains, train => Assert.True(train.Held));
        foreach (var line in frame.Trains.GroupBy(train => train.Line))
            Assert.Equal(new[] { 23, 29, 35 }, line.Select(train => train.Position).Order().ToArray());

        clock.Tick = 100;
        frame = network.Read();
        Assert.False(frame.Closed);
        Assert.Equal(1, frame.Speed);
        Assert.All(frame.Trains, train => Assert.False(train.Held));
    }
}
