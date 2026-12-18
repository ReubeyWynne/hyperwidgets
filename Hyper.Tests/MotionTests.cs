namespace Hyper.Tests;

public sealed class MotionTests
{
    [Fact]
    public void MotionIsOptionalAndPreservesThePatchTarget()
    {
        var marker = new CoordinateSpace(100, 100).Place(10, 20, Widgets.Text("A"), key: "a");
        Assert.Same(marker, marker.Animate());
        Assert.Equal("a", marker.Transform(rotation: 90).Opacity(.5).Animate(Motion.Position(250), Motion.Transform(150)).ElementId);
        Assert.Throws<ArgumentOutOfRangeException>(() => Motion.Position(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => marker.Opacity(double.NaN));
    }
}
