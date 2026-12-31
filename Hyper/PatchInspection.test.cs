using Hyper.Testing;
using System.Text;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>A patch can be inspected without a socket: <see cref="Patch.Ops"/> lists its steps and <see cref="Patch.RenderAsync"/> its HTML.</summary>
public sealed class PatchInspectionTests
{
    private sealed record ItemsPage(string Label) : Hyper.Page
    {
        public override string Title => "Items";

        protected override Widget Scaffold() =>
            Column(key: "list", children: [Text($"{Label} one", key: "one"), Text($"{Label} two", key: "two")]);
    }

    private static readonly IServiceProvider Services = Hosts.Services();

    private static Widget Keyed(string key, string text = "x") => Text(text, key: key);

    private static async Task<string> Sse(Patch patch)
    {
        var http = Hosts.Context(Services);
        var body = new MemoryStream();
        http.Response.Body = body;
        await patch.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [Fact]
    public void AnEmptyPatchHasNoOps()
    {
        Assert.Empty(Patch.None.Ops);
        Assert.Empty(Patch.Widgets([]).Ops);
        Assert.Empty(Patch.Remove([]).Ops);
        Assert.Empty(Patch.PageElements(new ItemsPage("a")).Ops);
    }

    [Fact]
    public void WidgetsGiveOneOpForEachWidgetWithItsKey()
    {
        var patch = Patch.Widgets(Keyed("a"), null, Keyed("b"));

        Assert.Equal([new PatchOp(PatchOpKind.Widget, "a"), new PatchOp(PatchOpKind.Widget, "b")], patch.Ops);
    }

    [Fact]
    public void PageElementsGiveOneOpForEachKey()
    {
        var patch = Patch.PageElements(new ItemsPage("a"), "two", "one");

        Assert.Equal([new PatchOp(PatchOpKind.PageElement, "two"), new PatchOp(PatchOpKind.PageElement, "one")], patch.Ops);
    }

    [Fact]
    public void WholePageGivesOneOpOnTheAppElement()
    {
        Assert.Equal([new PatchOp(PatchOpKind.WholePage, "app")], Patch.WholePage(new ItemsPage("a")).Ops);
    }

    [Fact]
    public void ARemoveGivesOneOpForEachKey()
    {
        Assert.Equal([new PatchOp(PatchOpKind.Remove, "a"), new PatchOp(PatchOpKind.Remove, "b")], Patch.Remove("a", "b").Ops);
    }

    [Fact]
    public void SignalsTargetTheirGroupAndScriptsHaveNoTarget()
    {
        var patch = Patch.Signals("cart", new Dictionary<string, string?> { ["n"] = "1" }) + Patch.Script("go()");

        Assert.Equal([new PatchOp(PatchOpKind.Signals, "cart"), new PatchOp(PatchOpKind.Script, null)], patch.Ops);
    }

    [Fact]
    public void ACommandTargetsItsDialog()
    {
        var patch = Patch.Run(Command.Close("add-order")) + Patch.Run(Command.ShowPopover("menu"));

        Assert.Equal([new PatchOp(PatchOpKind.Command, "add-order"), new PatchOp(PatchOpKind.Command, "menu")], patch.Ops);
        Assert.Throws<ArgumentException>(() => Patch.Run(default));
    }

    [Fact]
    public async Task AFormResetRunsAfterWidgetPatches()
    {
        var html = await Sse(Patch.ResetForm("edit-form") + Patch.Widgets(Keyed("edit-form", "Fresh defaults")));

        Assert.Contains("Fresh defaults", html);
        Assert.Contains("HTMLFormElement.prototype.reset.call(el)", html);
        Assert.Contains("document.getElementById(\"edit-form\")", System.Net.WebUtility.HtmlDecode(html));
        Assert.True(html.IndexOf("Fresh defaults", StringComparison.Ordinal) <
            html.IndexOf("HTMLFormElement.prototype.reset.call(el)", StringComparison.Ordinal));
    }

    [Fact]
    public void AppendKeepsTheGivenOrderUnderTheListKey()
    {
        var patch = Patch.Append("list", Keyed("a"), Keyed("b"), Keyed("c"));

        Assert.Equal(
            [new PatchOp(PatchOpKind.Append, "list"), new PatchOp(PatchOpKind.Append, "list"), new PatchOp(PatchOpKind.Append, "list")],
            patch.Ops);
    }

    [Fact]
    public void PrependSendsTheFirstItemFirstAndEachLaterOneAfterThePrevious()
    {
        var patch = Patch.Prepend("list", Keyed("a"), Keyed("b"), Keyed("c"));

        Assert.Equal(
            [new PatchOp(PatchOpKind.Prepend, "list"), new PatchOp(PatchOpKind.After, "a"), new PatchOp(PatchOpKind.After, "b")],
            patch.Ops);
    }

    [Fact]
    public void AfterSendsTheFirstItemAfterTheSiblingAndEachLaterOneAfterThePrevious()
    {
        var patch = Patch.After("sibling", Keyed("a"), Keyed("b"), Keyed("c"));

        Assert.Equal(
            [new PatchOp(PatchOpKind.After, "sibling"), new PatchOp(PatchOpKind.After, "a"), new PatchOp(PatchOpKind.After, "b")],
            patch.Ops);
    }

    [Fact]
    public void ACombinedPatchListsTheOpsInTheOrderTheyWereAdded()
    {
        var page = new ItemsPage("a");
        var patch = Patch.Script("go()")
            + Patch.Widgets(Keyed("w"))
            + Patch.Remove("gone")
            + Patch.PageElements(page, "one")
            + Patch.Signals("g", new Dictionary<string, string?> { ["k"] = "v" });

        Assert.Equal(
            [
                new PatchOp(PatchOpKind.Script, null),
                new PatchOp(PatchOpKind.Widget, "w"),
                new PatchOp(PatchOpKind.Remove, "gone"),
                new PatchOp(PatchOpKind.PageElement, "one"),
                new PatchOp(PatchOpKind.Signals, "g"),
            ],
            patch.Ops);
        Assert.Equal(
            [PatchOpKind.Script, PatchOpKind.Widget, PatchOpKind.Remove, PatchOpKind.PageElement, PatchOpKind.Signals],
            Patch.Combine([Patch.Script("go()"), Patch.Widgets(Keyed("w")), Patch.Remove("gone"), Patch.PageElements(page, "one"), Patch.Signals("g", new Dictionary<string, string?>())]).Ops.Select(o => o.Kind));
    }

    [Fact]
    public async Task RenderAsyncReturnsTheHtmlThatTheDomSeesAfterExecute()
    {
        var patch = Patch.Widgets(Keyed("a", "new a"), Keyed("b", "new b"));
        const string start = """<div id="a">old</div><div id="b">old</div>""";

        var applied = new TestDom(start);
        applied.Apply(await Sse(patch));
        var rendered = new TestDom(start);
        foreach (var fragment in await patch.RenderAsync(Services)) rendered.Apply(
            $"event: datastar-patch-elements\ndata: elements {fragment.Html}\n\n");

        Assert.Equal(applied.Html(), rendered.Html());
        Assert.Contains("new a", rendered.Html());
        Assert.Contains("new b", rendered.Html());
    }

    [Fact]
    public async Task RenderAsyncReturnsOneFragmentForEachHtmlOpInOrder()
    {
        var patch = Patch.Widgets(Keyed("a"), Keyed("b"))
            + Patch.Remove("gone")
            + Patch.Signals("g", new Dictionary<string, string?> { ["k"] = "v" })
            + Patch.Script("go()");

        var fragments = await patch.RenderAsync(Services);

        Assert.Equal([PatchOpKind.Widget, PatchOpKind.Widget], fragments.Select(f => f.Kind));
        Assert.Equal(["a", "b"], fragments.Select(f => f.Target));
        Assert.All(fragments, f => Assert.Contains($"id=\"{f.Target}\"", f.Html));
    }

    [Fact]
    public async Task RenderAsyncRendersAnEmptyPatchAsNothing()
    {
        Assert.Empty(await Patch.None.RenderAsync(Services));
    }

    [Fact]
    public async Task RenderAsyncRendersPageElementsThenStandaloneInserts()
    {
        var page = new ItemsPage("page");
        var patch = Patch.PageElements(page, "two") + Patch.Append("list", Keyed("one", "standalone one"));

        var fragments = await patch.RenderAsync(Services);

        Assert.Equal([PatchOpKind.PageElement, PatchOpKind.Append], fragments.Select(f => f.Kind));
        Assert.Equal(["two", "list"], fragments.Select(f => f.Target));
        Assert.Contains("page two", fragments[0].Html);
        Assert.Contains("standalone one", fragments[1].Html);
    }

    [Fact]
    public async Task RenderAsyncRendersTheWholeAppElementOfAPage()
    {
        var fragments = await Patch.WholePage(new ItemsPage("whole")).RenderAsync(Services);

        var fragment = Assert.Single(fragments);
        Assert.Equal(PatchOpKind.WholePage, fragment.Kind);
        Assert.Equal("app", fragment.Target);
        Assert.Contains("id=\"app\"", fragment.Html);
        Assert.Contains("whole one", fragment.Html);
    }
}
