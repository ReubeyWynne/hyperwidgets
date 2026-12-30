using Hyper.Generated;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class MotionVerbTests
{
    internal static readonly Motion Flicker = Motion.Frames(new Frame(ScaleY: 0.8), new Frame(ScaleY: 1.2), new Frame(ScaleY: 0.8));

    private static string Style(params Motion[] frames)
    {
        var services = new ServiceCollection().AddHyper(o => o.AddMotions(frames)).BuildServiceProvider();
        return services.GetRequiredService<HyperOptions>().Stylesheet;
    }

    [Fact]
    public void FramesAreWrittenOnceAndOnlyRunWithoutReducedMotion() =>
        Assert.Contains($"@media (prefers-reduced-motion:no-preference){{@keyframes {Flicker.Name}{{0%{{scale:1 0.8;}}50%{{scale:1 1.2;}}100%{{scale:1 0.8;}}}}@keyframes {Flicker.SvgName}{{", Style(Flicker, Motion.Frames(new Frame(ScaleY: 0.8), new Frame(ScaleY: 1.2), new Frame(ScaleY: 0.8))));

    [Fact]
    public void AnSvgPartMovesWithTransformSoThatTheBrowserCanCompositeIt()
    {
        var hop = Motion.Frames(new Frame(X: Length.Px(0), Scale: 1), new Frame(X: Length.Px(4), Scale: 2));
        Assert.Contains($"@keyframes {hop.SvgName}{{0%{{transform:translate(0px,0px)scale(1,1);}}100%{{transform:translate(4px,0px)scale(2,2);}}}}", Style(hop));

        var drawing = KitRendering.Html(Svg(10, 10, [
            SvgNode.Circle(1, 1, 1).Plays(hop, TimeSpan.FromSeconds(1)),
            SvgNode.Circle(2, 2, 1, ("transform", "rotate(5)")).Plays(hop, TimeSpan.FromSeconds(1)),
        ]));
        Assert.Contains($"--hw-loop:{hop.SvgName} ", drawing);
        Assert.Contains($"--hw-loop:{hop.Name} ", drawing);
        var whole = KitRendering.Html(Svg(10, 10, []).Class("reel").Plays(hop, TimeSpan.FromSeconds(1)));
        Assert.Contains($"--hw-loop:{hop.SvgName} ", whole);
    }

    [Fact]
    public void CubicBezierValidatesControlPointsAndEasesSvgRotation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CubicBezier(-0.1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CubicBezier(0, double.NaN, 1, 1));
        var html = KitRendering.Html(Svg(10, 10, [SvgNode.Circle(5, 5, 2).Eases(Eased.Rotate, TimeSpan.FromMilliseconds(85), new CubicBezier(0.2, 0.9, 0.2, 1.3))]));
        Assert.Contains("--hw-ease-rotate:85ms cubic-bezier(0.2,0.9,0.2,1.3)", html);
    }

    internal static readonly Motion Pop = Motion.WhileClass("popped", new Frame(Opacity: 0, Scale: 0.5), new Frame(Opacity: 1, Scale: 1));

    [Fact]
    public void AMotionThatWaitsOnAClassPlaysOnceAndHoldsItsLastPose()
    {
        var css = Style(Pop);
        Assert.Contains(".hw-w-popped.popped{animation:var(--hw-w-popped)}", css);
        Assert.Contains("prefers-reduced-motion:no-preference", css);

        var html = KitRendering.Html(Svg(10, 10, [
            SvgNode.Circle(5, 5, 2).PlaysWhile(Pop, TimeSpan.FromMilliseconds(580), Curve.EaseOut),
        ]));
        Assert.Contains("class=\"hw-w-popped\"", html);
        Assert.Contains($"--hw-w-popped:{Pop.SvgName} 580ms ease-out 0ms 1 forwards", html);

        var box = KitRendering.Html(Text("x").PlaysWhile(Pop, TimeSpan.FromSeconds(1), times: 3));
        Assert.Contains("--hw-w-popped:" + Pop.Name + " 1000ms linear 0ms 3 forwards", box);
        Assert.Contains("hw-w-popped", box);
    }

    [Fact]
    public void AClassMotionNeedsItsOwnDeclaration()
    {
        Assert.Throws<ArgumentException>(() => Text("x").PlaysWhile(Flicker, TimeSpan.FromSeconds(1)));
        Assert.Throws<ArgumentException>(() => Motion.WhileClass("not valid", new Frame(Opacity: 1)));
    }

    [Fact]
    public void TwoClassesOnOnePoseEachGetTheirRule()
    {
        var other = Motion.WhileClass("shown", new Frame(Opacity: 0, Scale: 0.5), new Frame(Opacity: 1, Scale: 1));
        var css = Style(Pop, other);
        Assert.Contains(".hw-w-popped.popped{", css);
        Assert.Contains(".hw-w-shown.shown{", css);
    }

    [Fact]
    public void TheGeneratorRegistersStaticDeclarations()
    {
        var services = new ServiceCollection().AddHyper(o => o.AddDeclaredMotions()).BuildServiceProvider();

        Assert.Contains("@keyframes " + Flicker.Name, services.GetRequiredService<HyperOptions>().Stylesheet);
    }

    [Fact]
    public void APlayOnAShapeKeepsItsClassAndStyle()
    {
        var html = KitRendering.Html(Svg(10, 10, [
            SvgNode.Circle(5, 5, 2, ("class", "flame"), ("style", "opacity:1")).Plays(Flicker, TimeSpan.FromMilliseconds(800), Curve.Hold),
        ]));
        Assert.Contains("class=\"flame hw-loop\"", html);
        Assert.Contains($"style=\"opacity:1;--hw-loop:{Flicker.SvgName} 800ms steps(1,end) 0ms infinite\"", html);
    }

    [Fact]
    public void ALineCanDrawItselfAndAPlayCanStopAfterSomeRepeats()
    {
        var march = Motion.Frames(new Frame(DashOffset: 0), new Frame(DashOffset: -18));
        Assert.Contains("0%{stroke-dashoffset:0;}100%{stroke-dashoffset:-18;}", Style(march));
        Assert.Contains(march.Name + " 100ms linear 0ms 14", KitRendering.Html(Text("x").Plays(march, TimeSpan.FromMilliseconds(100), times: 14)));
    }

    [Fact]
    public void AMotionThatShouldNotPlayAddsNothing() =>
        Assert.DoesNotContain("hw-loop", KitRendering.Html(Text("x").Plays(Flicker, TimeSpan.FromSeconds(1), when: false)));

    [Fact]
    public void EachEasedPropertyIsDeclaredOnTheElement()
    {
        var html = KitRendering.Html(Text("x").Eases(Eased.Filter, 280.Ms()).Eases(Eased.Position, 220.Ms(), Curve.Linear));
        Assert.Contains("--hw-ease-filter:280ms ease", html);
        Assert.Contains("--hw-ease-left:220ms linear", html);
        Assert.Contains("--hw-ease-top:220ms linear", html);
        Assert.Contains("hw-motion", html);

        var shape = KitRendering.Html(Svg(10, 10, [SvgNode.Circle(5, 5, 2).Eases(Eased.Opacity, 1.Ms()).Eases(Eased.Fill, 2.Ms())]));
        Assert.Contains("style=\"--hw-ease-opacity:1ms ease;--hw-ease-fill:2ms ease\"", shape);
    }

    [Fact]
    public void APoseIsDeclaredForEnteringAndLeaving()
    {
        var html = KitRendering.Html(Text("x")
            .Enters(new Frame(Opacity: 0, Y: Length.Px(8)), 200.Ms())
            .Leaves(new Frame(Scale: 0.9))
            .MovesAs("row-1"));
        Assert.Contains("--hw-from-opacity:0", html);
        Assert.Matches("--hw-from-translate:0(px)? 8px", html);
        Assert.Contains("--hw-enter:200ms ease", html);
        Assert.Contains("--hw-to-scale:0.9 0.9", html);
        Assert.Contains("--hw-exit:var(--hw-motion-exit,0ms)", html);
        Assert.Contains("view-transition-name:hw-row-1", html);
        Assert.Contains("@starting-style", Style(Flicker));
        Assert.Throws<ArgumentException>(() => Text("x").Enters(new Frame(Brightness: 2)));
    }

    [Fact]
    public void AMotionCanFollowTheScrollInPlaceOfAClock()
    {
        var html = KitRendering.Html(Text("x").Plays(Flicker, ScrollTimeline.Entering));
        Assert.Contains($"--hw-loop:{Flicker.Name} 1ms linear both", html);
        Assert.Contains("--hw-timeline:view()", html);
        Assert.Contains("--hw-range:entry", html);
        Assert.Contains("hw-scrolled", html);
        Assert.DoesNotContain("hw-scrolled", KitRendering.Html(Text("x").Plays(Flicker, ScrollTimeline.Scroller, when: false)));
        Assert.Contains("@supports (animation-timeline: view())", Style(Flicker));
    }

    [Fact]
    public void APoseAndATimeCanComeFromTheTheme()
    {
        var scale = new NumberToken("app-scale");
        var turn = new NumberToken("app-turn");
        var quick = new DurationToken("app-quick");
        var html = KitRendering.Html(Text("x")
            .Enters(new Frame(Scale: scale, Rotate: turn), quick)
            .Eases(Eased.Opacity, quick));

        Assert.Contains("--hw-from-scale:var(--app-scale) var(--app-scale)", html);
        Assert.Contains("--hw-from-rotate:calc(var(--app-turn) * 1deg)", html);
        Assert.Contains("--hw-enter:var(--app-quick) ease", html);
        Assert.Contains("--hw-ease-opacity:var(--app-quick) ease", html);

        var theme = Hosts.Services(o => o.Theme = ThemeData.Default.With(scale, 0.94).With(quick, 180.Ms())).Options().Stylesheet;
        Assert.Contains("--app-scale:0.94;", theme);
        Assert.Contains("--app-quick:180ms;", theme);
    }

    [Fact]
    public void EveryEasedPropertyIsInTheStylesheetRule()
    {
        var css = Style(Flicker);
        foreach (var property in Enum.GetValues<Eased>())
        {
            var element = KitRendering.Html(Text("x").Eases(property, 1.Ms()));
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(element, "--hw-ease-([a-z-]+):"))
                Assert.Contains($"var(--hw-ease-{match.Groups[1].Value}, 0s)", css);
        }
    }

    [Fact]
    public void PlacementTakesSizesInSceneUnits()
    {
        var space = new CoordinateSpace(200, 100);
        var html = KitRendering.Html(space.Scene([], [space.Place(50, 25, Text("x"), width: 100, height: 10)]));
        Assert.Contains("width:50%", html);
        Assert.Contains("height:10%", html);
        Assert.Equal("6cqi", space.Units(12).Css);
    }
}
