using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed partial class IntersectTests
{
    private static string[] Names(Widget widget) =>
        Assert.IsType<Nodes.Attributes>(widget).Attrs.Select(a => a.Name).ToArray();

    [Fact]
    public void EntryIsTheDefaultAndNeedsNoModifier()
    {
        var widget = Text("x").OnIntersect(Js("load()"));
        var attribute = Assert.Single(Assert.IsType<Nodes.Attributes>(widget).Attrs);
        Assert.Equal("data-on-intersect", attribute.Name);
        Assert.Equal("load()", attribute.Value);
    }

    [Theory]
    [InlineData(IntersectEdge.Enter, 0, false, "data-on-intersect")]
    [InlineData(IntersectEdge.Enter, 0, true, "data-on-intersect__once")]
    [InlineData(IntersectEdge.Enter, 50, false, "data-on-intersect__threshold.50")]
    [InlineData(IntersectEdge.Enter, 100, true, "data-on-intersect__once__threshold.100")]
    [InlineData(IntersectEdge.Exit, 0, false, "data-on-intersect__exit")]
    [InlineData(IntersectEdge.Exit, 0, true, "data-on-intersect__exit__once")]
    public void OptionsBecomeDatastarModifiers(IntersectEdge edge, int percent, bool once, string expected) =>
        Assert.Equal(expected, Assert.Single(Names(Text("x").OnIntersect(Js("a()"), edge, percent, once))));

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void AThresholdOutsideZeroToOneHundredIsRejected(int percent) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Text("x").OnIntersect(Js("a()"), thresholdPercent: percent));

    [Fact]
    public void AnExitWithAThresholdIsRejected() =>
        Assert.Throws<ArgumentException>(() => Text("x").OnIntersect(Js("a()"), IntersectEdge.Exit, 50));

    [Fact]
    public void ATranslatedLambdaMatchesTheExprOverload()
    {
        var id = 7;
        var widget = Text("x").OnIntersect(() => Get($"/items/{id}"), once: true);
        var attribute = Assert.Single(Assert.IsType<Nodes.Attributes>(widget).Attrs);
        Assert.Equal("data-on-intersect__once", attribute.Name);
        Assert.Equal(Get("/items/7").Code, attribute.Value);
    }

    [Fact]
    public void TheAttributeChainsWithOtherModifiers()
    {
        var widget = Text("x").Class("sentinel").OnIntersect(Js("a()")).Init(Js("b()"));
        Assert.Equal(["data-on-intersect", "data-init"], Names(widget).Where(n => n.StartsWith("data-")));
    }
}
