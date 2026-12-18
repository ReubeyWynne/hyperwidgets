using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>A region method with <c>[Template]</c> compiles into a template, and its output equals normal rendering.</summary>
public sealed class RegionTemplateTests
{
    private static readonly IServiceProvider Services = Hosts.Services();

    [Fact]
    public void ACallToATemplateMethodReturnsATemplatedWidget()
    {
        var region = new TemplatedTestRegion();

        Assert.IsAssignableFrom<ITemplated>(region.Build("A", true));
        Assert.IsNotAssignableFrom<ITemplated>(region.Plain("A", true));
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
            var plain = await Html(region.Plain(title, done));
            Assert.Equal(plain, templated);
        }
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

    public Widget Plain(string title, bool done) => PlainCard(title, done);

    [Template]
    private Widget Card(string title, bool done) =>
        Column(spacing: 8, children: [
            Text(title, key: "title"),
            done ? Text("Done", key: "state") : Text("Open", key: "state"),
            Text("Static text"),
        ]);

    // The same body without the attribute, which renders normally.
    private Widget PlainCard(string title, bool done) =>
        Column(spacing: 8, children: [
            Text(title, key: "title"),
            done ? Text("Done", key: "state") : Text("Open", key: "state"),
            Text("Static text"),
        ]);
}
