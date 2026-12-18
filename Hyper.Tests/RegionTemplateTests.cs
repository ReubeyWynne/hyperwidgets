using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>A widget method of a region, and a method with <c>[Template]</c> elsewhere, compile into templates whose output equals normal rendering.</summary>
public sealed class RegionTemplateTests
{
    private static readonly IServiceProvider Services = Hosts.Services();

    [Fact]
    public void ACallToATemplateMethodReturnsATemplatedWidget()
    {
        var region = new TemplatedTestRegion();

        Assert.IsAssignableFrom<ITemplated>(region.Build("A", true));
        Assert.IsNotAssignableFrom<ITemplated>(TestCards.PlainCard("A", true));
    }

    [Theory]
    [InlineData("Plain", false)]
    [InlineData("<b>Markup & more</b>", true)]
    [InlineData("", false)]
    public async Task TheTemplateRendersTheSameHtmlAsNormalRendering(string title, bool done)
    {
        var region = new TemplatedTestRegion();

        for (var i = 0; i < 3; i++)
        {
            var templated = await Html(region.Build(title, done));
            var plain = await Html(TestCards.PlainCard(title, done));
            Assert.Equal(plain, templated);
        }
    }

    [Fact]
    public async Task AStaticMethodWithTheAttributeCompilesOutsideARegion()
    {
        Assert.IsAssignableFrom<ITemplated>(TestCards.Badge("A", true));
        Assert.IsNotAssignableFrom<ITemplated>(TestCards.PlainBadge("A", true));

        for (var i = 0; i < 3; i++)
            Assert.Equal(await Html(TestCards.PlainBadge("<i>Hi</i>", i % 2 == 0)), await Html(TestCards.Badge("<i>Hi</i>", i % 2 == 0)));
    }

    [Fact]
    public void AMethodWithoutTheAttributeOutsideARegionStaysPlain() =>
        Assert.IsNotAssignableFrom<ITemplated>(TestCards.NotMarked("A"));

    [Fact]
    public async Task AHelperThatChangesItsArgumentIsNotBakedIntoTheTemplate()
    {
        Assert.IsAssignableFrom<ITemplated>(TestCards.Greeting("ada"));
        for (var i = 0; i < 3; i++)
            Assert.Equal(await Html(TestCards.PlainGreeting(i % 2 == 0 ? $"user {i} <&>" : $"guest {i}")), await Html(TestCards.Greeting(i % 2 == 0 ? $"user {i} <&>" : $"guest {i}")));
    }

    private static async Task<string> Html(Widget widget)
    {
        var fragments = await Patch.Widgets(Container(key: "box", child: widget)).RenderAsync(Services);
        return string.Concat(fragments.Select(f => f.Html));
    }
}

[Region("/regions/template-test")]
public sealed partial record TemplatedTestRegion : Region
{
    protected override Widget Placeholder() => Text("Loading");

    [Load]
    public Widget Load() => Build("Title", false);

    public Widget Build(string title, bool done) => Card(title, done);

    private Widget Card(string title, bool done) =>
        Column(spacing: 8, children: [
            Text(title, key: "title"),
            done ? Text("Done", key: "state") : Text("Open", key: "state"),
            Text("Static text"),
        ]);
}

public static partial class TestCards
{
    [Template]
    public static Widget Badge(string text, bool on) =>
        Row(spacing: 4, children: [Text(text, key: "badge-text"), on ? Text("On") : Text("Off")]);

    // The same body as the region's Card, without a compiler to mark it, so that it renders normally.
    public static Widget PlainCard(string title, bool done) =>
        Column(spacing: 8, children: [
            Text(title, key: "title"),
            done ? Text("Done", key: "state") : Text("Open", key: "state"),
            Text("Static text"),
        ]);

    public static Widget PlainBadge(string text, bool on) =>
        Row(spacing: 4, children: [Text(text, key: "badge-text"), on ? Text("On") : Text("Off")]);

    public static Widget NotMarked(string text) => Text(text);

    // Label reads its argument. A template that passed it through as a hole would pick a branch for the marker text instead.
    private static Widget Label(string name) => name.StartsWith("user", StringComparison.Ordinal) ? Text("User: " + name) : Text(name);

    [Template]
    public static Widget Greeting(string name) => Column(children: [Text("Hello"), Label(name)]);

    public static Widget PlainGreeting(string name) => Column(children: [Text("Hello"), Label(name)]);
}
