using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>The chainable attribute methods, and patches that insert and remove the items of a keyed list.</summary>
public sealed class KeyedListTests
{
    private sealed record ListPage(IReadOnlyList<(string Id, string Text)> Items) : Page
    {
        public override string Title => "List";

        protected override Widget Build(BuildContext context) =>
            Column(key: "list", children: [.. Items.Select(i => Text(i.Text, key: i.Id))]);
    }

    private sealed record WidgetPage(Widget Body) : Page
    {
        public override string Title => "Widget";
        protected override Widget Build(BuildContext context) => Body;
    }

    private static ListPage Page(params string[] ids) => new([.. ids.Select(id => (id, $"Item {id}"))]);

    private static async Task<string> Run(IResult result, bool datastar = true)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = datastar ? "POST" : "GET";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        await result.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    /// <summary>The SSE events, each as its data lines without the "data: " prefix.</summary>
    private static List<string> Events(string sse) =>
        [.. sse.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(e => string.Join("\n", e.Split('\n').Where(l => l.StartsWith("data: ")).Select(l => l["data: ".Length..])))];

    [Fact]
    public void AChainOfModifiersIsOneWrapper()
    {
        var widget = Text("x").Class("a").Attr("title", "t").On("click", Js("go()")).Show(Js("$open"));

        var node = Assert.IsType<Nodes.Attributes>(widget);
        Assert.IsType<Nodes.Text>(node.Child);
        Assert.Equal(["title", "data-on:click", "data-show"], node.Attrs.Select(a => a.Name));
    }

    [Fact]
    public async Task ModifiersWriteTheSameAttributesAsNestedDecorators()
    {
        var nested =
            Attribute("data-signals__ifmissing", "{_x: 0}",
            Attribute("data-on:pointerup__window", "$_x = 0",
            Attribute("data-on-interval__duration.250ms", "tick()",
            Attribute("data-style:transform", "$_t",
            Class("map", Container(key: "map", child: Text("Map")))))));
        var chained = Container(key: "map", child: Text("Map"))
            .Class("map")
            .Signals("{_x: 0}", ifMissing: true)
            .On("pointerup", Js("$_x = 0"), EventModifiers.Window)
            .Every(TimeSpan.FromMilliseconds(250), Js("tick()"))
            .StyleFrom("transform", Js("$_t"));

        Assert.Equal(await Run(new WidgetPage(nested), datastar: false), await Run(new WidgetPage(chained), datastar: false));
    }

    [Fact]
    public async Task EventModifiersBecomeSuffixes()
    {
        var html = await Run(new WidgetPage(Text("x").On("wheel", Js("zoom()"), EventModifiers.Prevent | EventModifiers.Window)), datastar: false);
        Assert.Contains("data-on:wheel__window__prevent=\"zoom()\"", html);
    }

    [Fact]
    public void AttrRejectsClassAndStyle()
    {
        Assert.Throws<InvalidOperationException>(() => Text("x").Attr("class", "a"));
        Assert.Throws<InvalidOperationException>(() => Text("x").Attr("STYLE", "color: red"));
    }

    [Fact]
    public async Task APatchAppendsAndRemovesItems()
    {
        var page = Page("a", "b", "c");
        var events = Events(await Run(Patch.PageElements(page) + Patch.Append("list", page.Element("c")) + Patch.Remove("old")));

        Assert.Equal(2, events.Count);
        Assert.StartsWith("selector #list\nmode append\nelements <span id=\"c\"", events[0]);
        Assert.Equal("selector #old\nmode remove", events[1]);
    }

    [Fact]
    public async Task APatchInsertsAfterASibling()
    {
        var page = Page("a", "b", "c");
        var events = Events(await Run(Patch.PageElements(page, "list") + Patch.After("a", page.Element("b"))));

        Assert.Equal(2, events.Count);
        Assert.StartsWith("elements <div id=\"list\"", events[0]);
        Assert.StartsWith("selector #a\nmode after\nelements <span id=\"b\"", events[1]);
    }

    [Fact]
    public void IdsThatArentIdentifiersUseAnAttributeSelector()
    {
        Assert.Equal("#town-5", SseWriter.IdSelector("town-5"));
        Assert.Equal("[id=\"5\"]", SseWriter.IdSelector("5"));
        Assert.Equal("[id=\"a b\\\"c\"]", SseWriter.IdSelector("a b\"c"));
    }

}
