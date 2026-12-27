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
        var html = KitRendering.Html(Widgets.Text("x").Eases(Eased.Position, MotionRole.Reposition));
        Assert.Contains("--hw-ease-left:var(--hw-motion-reposition,0ms)", html);
    }

    [Fact]
    public void MotionPreservesThePatchTarget()
    {
        var marker = new CoordinateSpace(100, 100).Place(10, 20, Widgets.Text("A"), key: "a");
        Assert.Equal("a", marker.Transform(rotation: 90).Opacity(.5).Eases(Eased.Transform, 150.Ms()).ElementId);
        Assert.Throws<ArgumentOutOfRangeException>(() => marker.Eases(Eased.Position, (-1).Ms()));
        Assert.Throws<ArgumentOutOfRangeException>(() => marker.Opacity(double.NaN));
    }
}
