using System.Text;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class SkeletonTests
{
    private static string Html(Widget tree)
    {
        var shared = PageRenderer.Render(tree, Hosts.Context(Hosts.Templates));
        try
        {
            Assert.Empty(shared.Pending);
            return Encoding.UTF8.GetString(shared.Out.Written);
        }
        finally { shared.Out.Dispose(); }
    }

    private sealed record Example(Action Built) : Component
    {
        protected override Widget Build()
        {
            Built();
            return Text("Private content");
        }
    }

    [Fact]
    public void InspectionSkipsNullsAndDoesNotRunBuildersOrLoaders()
    {
        var first = new Example(() => throw new InvalidOperationException());
        var second = Deferred("later", _ => throw new InvalidOperationException(), Text("Loading"));
        var row = Row([first, null, second]);
        Assert.Equal(new Widget[] { first, second }, row.LayoutChildren());
        Assert.Empty(first.LayoutChildren());
        Assert.Equal(Text("Loading"), Assert.Single(second.LayoutChildren()));
        Assert.Same(row, Assert.Single(row.Class("custom").LayoutChildren()));
    }

    [Fact]
    public void ACustomFallbackCannotReintroduceLiveControlsOrIdentifiers()
    {
        var dialog = new Nodes.RawDialog(Text("Private")) { Key = "original" };
        var placeholder = Skeleton(dialog, node =>
            node == dialog ? SizedBox(height: 180, child: RawButton(Text("Secret"), key: "action")) : null);
        var html = Html(Column([placeholder]));
        Assert.Equal(2, html.Split("aria-hidden").Length);
        Assert.Contains("height:180px", html);
        Assert.DoesNotMatch("Private|Secret|original|action|<button|<dialog", html);
    }

    [Fact]
    public void ProjectionKeepsLayoutAndDropsContentKeysAndBehaviour()
    {
        var builds = 0;
        var source = Column(spacing: 13, key: "private-list", children: [
            Row(children: [SizedBox(width: 36, height: 27), Expanded(new Example(() => builds++))]),
            Link("/private", Text("Private link")),
            RawButton(Text("Private action"), key: "submit").Attr("data-init", "secret()"),
            Image(new ImageSource("/private.jpg", 160, 90), "Private photo"),
            Deferred("later", _ => throw new InvalidOperationException(), Text("Private placeholder")),
        ]).Class("private-class");
        var html = Html(Skeleton(source));
        Assert.Equal(1, builds);
        Assert.Contains("gap:13px", html);
        Assert.Contains("width:36px", html);
        Assert.Contains("height:27px", html);
        Assert.Contains("aspect-ratio:160 / 90", html);
        Assert.Contains("aria-hidden=\"true\"", html);
        Assert.Contains("inert", html);
        Assert.Contains("hw-placeholder-text", html);
        Assert.DoesNotMatch("(?i)private|secret|submit|data-init|<button|<img|href=|id=\"later\"", html);
        Assert.Equal("private-list", source.ElementId);
    }
}
