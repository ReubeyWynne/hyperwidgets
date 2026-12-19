using System.Text;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class GridLayoutTests
{
    [Fact]
    public void GridTracksAndSpansRenderOnTheirOwnElements()
    {
        var track = GridTrack.MinMax(GridTrack.Fixed(Length.Px(24)), GridTrack.Fraction());
        var grid = Column(children: [Text("Total").GridColumnSpan(2)])
            .GridColumns(GridTrack.Repeat(2, track))
            .At(Breakpoint.Md, ResponsiveLength.Gap, Length.Px(12));
        var result = PageRenderer.Render(grid, Hosts.Context(Hosts.Templates));
        try
        {
            var html = Encoding.UTF8.GetString(result.Out.Written);
            Assert.Contains("repeat(2,minmax(24px,1fr))", html);
            Assert.Contains("--hw-grid-span:2", html);
            Assert.Contains($"--hw-at-{Breakpoint.Md.Name}-gap:12px", html);
        }
        finally
        {
            result.Out.Dispose();
        }
    }

    [Fact]
    public void RegisteredBreakpointsOverrideSmallerWidthsRegardlessOfRegistrationOrder()
    {
        var css = Hosts.Services(options => options
            .AddBreakpoint(Breakpoint.Custom("wide", 1300))
            .AddBreakpoint(Breakpoint.Custom("narrow", 350))).Options().Stylesheet;
        Assert.Contains(".hw-at-wide-padding{padding:var(--hw-at-wide-padding)}", css);
        Assert.Contains(".hw-at-narrow-gap{gap:var(--hw-at-narrow-gap)}", css);
        Assert.True(css.IndexOf(".hw-at-narrow-gap", StringComparison.Ordinal) <
                    css.IndexOf(".hw-at-wide-gap", StringComparison.Ordinal));
    }

    [Fact]
    public void InvalidTracksAreRejectedBeforeRendering()
    {
        Assert.Throws<ArgumentException>(() => GridTrack.Variable("--x);color:red"));
        Assert.Throws<ArgumentException>(() => GridTrack.MinMax(GridTrack.Fraction(), GridTrack.Auto));
        Assert.Throws<ArgumentException>(() => GridTrack.Repeat(2, GridTrack.Repeat(2, GridTrack.Auto)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Text("Total").GridColumnSpan(0));
    }
}
