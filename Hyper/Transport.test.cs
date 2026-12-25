using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class TransportTests
{
    private static readonly DateTimeOffset Zero = DateTimeOffset.FromUnixTimeSeconds(100);
    private static readonly Transport Running = new(TimeSpan.FromMilliseconds(350), 8, Zero);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(349, 0)]
    [InlineData(350, 1)]
    [InlineData(2800, 0)]
    [InlineData(-1, 7)]
    public void TheStepFollowsFromTheAnchor(int milliseconds, int step) =>
        Assert.Equal(step, Running.StepAt(Zero.AddMilliseconds(milliseconds)));

    [Fact]
    public void APausedClockResumesOnTheSameStep()
    {
        var paused = Running.Pause(Zero.AddMilliseconds(1100));
        Assert.Equal(3, paused.StepAt(Zero.AddHours(1)));
        Assert.Equal(3, paused.Resume(Zero.AddHours(1)).StepAt(Zero.AddHours(1)));
    }

    [Fact]
    public void TheElementCarriesTheClock() =>
        Assert.Contains("data-hw-transport=\"350,8,100000,\"", KitRendering.Html(Text("x", key: "deck").Clocked(Running)));
}
