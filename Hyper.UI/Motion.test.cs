using Hyper.UI;

namespace Hyper.Tests;

public sealed class MotionTests
{
    [Fact]
    public void ScopedProfilesReplaceOnlyMotionAndExplicitTimingsStayFixed()
    {
        var original = Drafting.Theme.Named("test").With(Colors.Accent, "#123456");
        var scoped = original.With(MotionStyles.Fluid);
        Assert.Equal(original.Name, scoped.Name);
        Assert.Equal(original.Colors[Colors.Accent], scoped.Colors[Colors.Accent]);
        Assert.Equal("110ms ease", original.Values[MotionRole.Release.Timing]);
        Assert.StartsWith("380ms linear(", scoped.Values[MotionRole.Release.Timing]);
        Assert.Equal("0ms", scoped.With(MotionStyles.Instant).Values[MotionRole.Release.Timing]);
        Assert.Contains("left var(--hw-motion-reposition,0ms)", Motion.Position(MotionRole.Reposition).Transition);
        Assert.Equal("left 500ms linear,top 500ms linear", Motion.Position(500).Transition);
    }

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
