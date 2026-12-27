using Hyper.Testing;
using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>The core of the patch API: patches are immutable values, inserts keep their order and bad input is rejected.</summary>
public sealed class PatchApiTests
{
    private sealed record ListPage(Func<Widget> Body) : Page
    {
        public override string Title => "List";
        protected override Widget Scaffold() => Body();
    }

    private static ListPage Counting(int[] builds, string cssClass = "hot") => new(() =>
    {
        builds[0]++;
        return Column(key: "list", children: [
            Text("A", key: "a").Class(cssClass),
            Text("B", key: "b").Class(cssClass),
            Text("C", key: "c"),
        ]);
    });

    private static async Task<string> Run(Patch patch)
    {
        var http = Hosts.Context(Hosts.Templates);
        http.Request.Method = "POST";
        http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        await patch.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    private static string[] Children(TestDom dom, string id) =>
        [.. dom.Find(id)!.Children.OfType<TestDom.Element>().Select(e => e.Id!)];

    private static TestDom List(params string[] ids) =>
        new($"<div id=\"list\">{string.Concat(ids.Select(id => $"<span id=\"{id}\">{id}</span>"))}</div>");

    private static Widget Item(string key) => Text(key, key: key);

    [Fact]
    public async Task AHeldPatchDoesNotChangeWhenItIsCombinedOrCopied()
    {
        var page = Counting([0]);
        var held = Patch.PageElements(page, "a");
        var before = await Run(held);

        _ = held + Patch.Remove("old") + Patch.Script("go()");
        var withId = held.WithId("7");
        var animated = held.WithViewTransition();

        Assert.NotSame(held, withId);
        Assert.NotSame(held, animated);
        Assert.Equal(before, await Run(held));
        Assert.DoesNotContain("useViewTransition", before);
        Assert.Contains("useViewTransition true", await Run(animated));
    }

    [Fact]
    public void CombiningCreatesANewPatchAndLeavesBothOperands()
    {
        var left = Patch.Widgets(Item("a"));
        var right = Patch.Remove("b");

        var both = left + right;

        Assert.NotSame(left, both);
        Assert.NotSame(right, both);
        Assert.False(left.IsEmpty);
        Assert.False(right.IsEmpty);
    }

    [Fact]
    public async Task AppendKeepsTheOrderOfItsItems()
    {
        var dom = List("x");
        dom.Apply(await Run(Patch.Append("list", Item("a"), Item("b"), Item("c"))));

        Assert.Equal(["x", "a", "b", "c"], Children(dom, "list"));
    }

    [Fact]
    public async Task PrependKeepsTheOrderOfItsItems()
    {
        var dom = List("x");
        dom.Apply(await Run(Patch.Prepend("list", Item("a"), Item("b"), Item("c"))));

        Assert.Equal(["a", "b", "c", "x"], Children(dom, "list"));
    }

    [Fact]
    public async Task AfterKeepsTheOrderOfItsItems()
    {
        var dom = List("w", "x", "y");
        dom.Apply(await Run(Patch.After("x", Item("a"), Item("b"), Item("c"))));

        Assert.Equal(["w", "x", "a", "b", "c", "y"], Children(dom, "list"));
    }

    [Fact]
    public async Task InsertsSkipNullItems()
    {
        var dom = List("x");
        dom.Apply(await Run(Patch.Append("list", null, Item("a"), null, Item("b"))));

        Assert.Equal(["x", "a", "b"], Children(dom, "list"));
    }

    [Fact]
    public void NoWidgetsAndNoKeysGiveAnEmptyPatch()
    {
        Assert.True(Patch.Widgets().IsEmpty);
        Assert.True(Patch.Remove().IsEmpty);
        Assert.True(Patch.Widgets(null, null).IsEmpty);
        Assert.True(Patch.PageElements(Counting([0])).IsEmpty);
    }

    [Fact]
    public void TwoWidgetsWithOneKeyThrow()
    {
        var error = Assert.Throws<ArgumentException>(() => Patch.Widgets(Item("a"), Item("a")));
        Assert.Contains("'a'", error.Message);
        Assert.Throws<ArgumentException>(() => Patch.Append("list", Item("a"), Item("b"), Item("a")));
    }

    [Fact]
    public void AWidgetWithoutAKeyThrowsAndNamesTheWidget()
    {
        var widget = Container(child: Text("x"));

        var error = Assert.Throws<ArgumentException>(() => Patch.Widgets(Item("a"), widget));

        Assert.Contains(widget.DisplayName, error.Message);
        Assert.Contains("position 1", error.Message);
    }

    [Fact]
    public void TwoDifferentPagesInOnePatchThrow()
    {
        var one = Counting([0]);
        var other = new ListPage(() => Text("other", key: "a"));

        Assert.Throws<InvalidOperationException>(() => Patch.PageElements(one, "a") + Patch.PageElements(other, "a"));
    }

    [Fact]
    public async Task PageElementsOfOnePatchShareOnePageRender()
    {
        var builds = new int[1];
        var page = Counting(builds);
        var patch = Patch.PageElements(page, "list", "c");

        var dom = List("c");
        dom.Apply(await Run(patch));

        Assert.Equal(1, builds[0]);
        Assert.Equal(["a", "b", "c"], Children(dom, "list"));
    }

    [Fact]
    public async Task PageElementsCarryTheClassThatThePageGivesThem()
    {
        var page = Counting([0], "marked");

        var inserted = await Run(Patch.PageElements(page, "a"));
        var viaWidgets = await Run(Patch.PageElements(page, "b"));

        Assert.Contains("marked", inserted);
        Assert.Contains("marked", viaWidgets);
        Assert.Contains("id=\"a\"", inserted);
        Assert.Contains("id=\"b\"", viaWidgets);
    }

    [Fact]
    public async Task NumberSignalsMergeAsNumbersWithinOneGroup()
    {
        var patch = Patch.Signals("_state", new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 })
            + Patch.Signals("_state", new Dictionary<string, int> { ["b"] = 0, ["c"] = 3 });
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        using var body = new MemoryStream();
        http.Response.Body = body;
        await patch.ExecuteAsync(http);

        Assert.Contains("\"_state\":{\"a\":1,\"b\":0,\"c\":3}", System.Text.Encoding.UTF8.GetString(body.ToArray()));
    }
}
