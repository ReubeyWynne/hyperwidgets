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
        var events = Events(await Run(Patch.Keys(Page("a", "b", "c")).Append("list", "c").Remove("old")));

        Assert.Equal(2, events.Count);
        Assert.StartsWith("selector #list\nmode append\nelements <span id=\"c\"", events[0]);
        Assert.Equal("selector #old\nmode remove", events[1]);
    }

    [Fact]
    public async Task APatchInsertsAfterASibling()
    {
        var events = Events(await Run(Patch.Keys(Page("a", "b", "c"), "list").InsertAfter("a", "b")));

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

    [Fact]
    public async Task AStreamKeepsAKeyedListInStep()
    {
        var counts = new List<int>();
        var sse = await Run(Patch.Stream(async (stream, ct) =>
        {
            counts.Add(await stream.List(Page("a", "b"), "list", ["a", "b"]));
            counts.Add(await stream.List(Page("a", "b"), "list", ["a", "b"]));
            counts.Add(await stream.List(Page("z", "a", "c", "b"), "list", ["z", "a", "c", "b"]));
            counts.Add(await stream.List(new ListPage([("z", "Item z"), ("c", "Item c, changed"), ("b", "Item b")]), "list", ["z", "c", "b"]));
            counts.Add(await stream.List(Page("b", "z", "c"), "list", ["b", "z", "c"]));
        }));
        var events = Events(sse);

        Assert.Equal([1, 0, 2, 2, 3], counts);
        Assert.Equal(8, events.Count);
        // The first call sends the whole list.
        Assert.StartsWith("elements <div id=\"list\"", events[0]);
        // New items go in after the item before them, or at the start.
        Assert.StartsWith("selector #list\nmode prepend\nelements <span id=\"z\"", events[1]);
        Assert.StartsWith("selector #a\nmode after\nelements <span id=\"c\"", events[2]);
        // A removed item goes, and a changed item is morphed by its id.
        Assert.Equal("selector #a\nmode remove", events[3]);
        Assert.StartsWith("elements <span id=\"c\"", events[4]);
        Assert.Contains("Item c, changed", events[4]);
        // A new order moves only the items that changed place: b goes to the start, and z and c stay.
        Assert.Equal("selector #b\nmode remove", events[5]);
        Assert.StartsWith("selector #list\nmode prepend\nelements <span id=\"b\"", events[6]);
        Assert.StartsWith("elements <span id=\"c\"", events[7]);
    }

    [Fact]
    public async Task AStreamRejectsDuplicateItemKeys()
    {
        Exception? error = null;
        await Run(Patch.Stream(async (stream, ct) =>
        {
            error = await Record.ExceptionAsync(() => stream.List(Page("a"), "list", ["a", "a"]));
        }));
        Assert.IsType<ArgumentException>(error);
    }

    [Fact]
    public async Task AnUpdateRendersOnceAndSendsOnlyTheNamedRows()
    {
        var counts = new List<int>();
        var renders = new List<int>();
        var sse = await Run(Patch.Stream(async (stream, ct) =>
        {
            async Task Step(ListPage page, Changes changes, string[] items)
            {
                counts.Add(await stream.Update(page, changes, [], new LiveList("list", items)));
                renders.Add(stream.Stats.Renders);
            }

            await Step(Page("a", "b", "c"), Changes.All, ["a", "b", "c"]);
            // Rows a and c changed, but only c is named, so a stays as it was in the browser.
            await Step(new ListPage([("a", "Item a, changed"), ("b", "Item b"), ("c", "Item c, changed")]), Changes.Only("c"), ["a", "b", "c"]);
            // Nothing named and nothing inserted or removed: no render at all.
            await Step(Page("a", "b", "c"), Changes.Only(), ["a", "b", "c"]);
            // A new row is rendered even though no change names it, and a removed row needs no render.
            await Step(Page("a", "c", "d"), Changes.Only(), ["a", "c", "d"]);
        }));
        var events = Events(sse);

        Assert.Equal([1, 1, 0, 2], counts);
        Assert.Equal([1, 2, 2, 3], renders);
        Assert.StartsWith("elements <div id=\"list\"", events[0]);
        Assert.StartsWith("elements <span id=\"c\"", events[1]);
        Assert.Contains("Item c, changed", events[1]);
        Assert.Equal("selector #b\nmode remove", events[2]);
        Assert.StartsWith("selector #c\nmode after\nelements <span id=\"d\"", events[3]);
    }

    [Fact]
    public async Task AFeedMergesTheKeysThatAWatcherMissed()
    {
        var feed = new ChangeFeed();
        var ct = TestContext.Current.CancellationToken;
        await using var watch = feed.Watch(ct).GetAsyncEnumerator(ct);

        Assert.True(await watch.MoveNextAsync());
        Assert.True(watch.Current.IsAll);

        feed.Publish(["town-1"]);
        feed.Publish(["town-2", "town-1"]);
        Assert.True(await watch.MoveNextAsync());
        Assert.False(watch.Current.IsAll);
        Assert.Equal(["town-1", "town-2"], watch.Current.Keys.Order());
        Assert.True(watch.Current.Includes("town-2"));
        Assert.False(watch.Current.Includes("town-3"));

        feed.Publish(["town-3"]);
        feed.Publish();
        Assert.True(await watch.MoveNextAsync());
        Assert.True(watch.Current.IsAll);
    }
}
