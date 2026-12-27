using Hyper.Generated;
using Microsoft.Extensions.DependencyInjection;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class LoopTests
{
    internal static readonly Keyframes Flicker = Keyframes.Of("flicker", new Frame(ScaleY: 0.8), new Frame(ScaleY: 1.2), new Frame(ScaleY: 0.8));

    private static string Style(params Keyframes[] frames)
    {
        var services = new ServiceCollection().AddHyper(o => o.AddKeyframes(frames)).BuildServiceProvider();
        return services.GetRequiredService<HyperOptions>().Stylesheet;
    }

    [Fact]
    public void KeyframesAreWrittenOnceAndOnlyRunWithoutReducedMotion() =>
        Assert.Contains("@media (prefers-reduced-motion:no-preference){@keyframes hw-k-flicker{0%{scale:1 0.8;}50%{scale:1 1.2;}100%{scale:1 0.8;}}}", Style(Flicker));

    [Fact]
    public void TheGeneratorRegistersStaticDeclarations()
    {
        var services = new ServiceCollection().AddHyper(o => o.AddDeclaredStyles()).BuildServiceProvider();

        Assert.Contains("@keyframes hw-k-flicker", services.GetRequiredService<HyperOptions>().Stylesheet);
    }

    [Fact]
    public void ALoopOnAShapeKeepsItsClassAndStyle()
    {
        var html = KitRendering.Html(Svg(10, 10, [
            SvgNode.Circle(5, 5, 2, ("class", "flame"), ("style", "opacity:1")).Loop(Flicker, TimeSpan.FromMilliseconds(800), Curve.Hold),
        ]));
        Assert.Contains("class=\"flame hw-loop\"", html);
        Assert.Contains("style=\"opacity:1;--hw-loop:hw-k-flicker 800ms steps(1,end) 0ms infinite\"", html);
    }

    [Fact]
    public void ALineCanDrawItselfAndALoopCanStopAfterSomePlays()
    {
        var march = Keyframes.Of("march", new Frame(DashOffset: 0), new Frame(DashOffset: -18));
        Assert.Contains("0%{stroke-dashoffset:0;}100%{stroke-dashoffset:-18;}", Style(march));
        Assert.Contains("hw-k-march 100ms linear 0ms 14", KitRendering.Html(Text("x").Loop(march, TimeSpan.FromMilliseconds(100), times: 14)));
    }

    [Fact]
    public void ALoopThatIsNotRunningAddsNothing() =>
        Assert.DoesNotContain("hw-loop", KitRendering.Html(Text("x").Loop(Flicker, TimeSpan.FromSeconds(1), running: false)));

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
