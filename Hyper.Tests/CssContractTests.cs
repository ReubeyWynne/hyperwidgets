using System.Text;
using Hyper.UI;
using static Hyper.Widgets;

namespace Hyper.Tests;

public sealed class CssContractTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComponentsExposeTheirPublicParts(bool templates)
    {
        Check(Kit.AppShell(Text("Brand"), Text("Navigation"), Text("Content"), Text("Actions")), "app-shell",
            "bar", "brand", "navigation", "content", "actions");
        Check(Kit.Dialog("standard", "Title", Text("Body"), [Text("Done")]), "dialog", "header", "title", "body", "actions");
        Check(Kit.CompactDialog("compact", "Title", Text("Body"), [Text("Done")]), "dialog", "header", "title", "body", "actions");
        Check(Kit.Button("Save"), "button");
        Check(Kit.Card(Text("Note")), "card");
        Check(Kit.Label("Note"), "label");
        Check(Kit.Headline("Note"), "heading");
        Check(Kit.TextField(new Signal<string>("value")), "field");
        Check(Kit.StatusDot(Status.Success, "Ready"), "status");
        Check(Kit.NavItem("Home", "/", true), "nav-item");
        Check(Kit.Prose(Text("Article")), "prose");
        Check(Kit.CodeBlock(Text("42"), "42", "cs", title: "Example"), "code-block",
            "toolbar", "meta", "title", "language", "copy", "pre", "code");
        Check(Kit.FieldAffix(Kit.TextField(new Signal<string>("amount")), "£", "GBP"), "field-affix");
        Check(Kit.DataGrid(["a"], [new GridColumn<string, TestGridColumn>(TestGridColumn.Name, new DataColumn<string>("Name", s => Text(s)))],
            new GridQuery<TestGridColumn>(), _ => new TestGridRoute("/grid"), s => "row-" + s, GridPaging.Total(1)), "data-grid");
        Check(Kit.Pager(new GridPage(1, 10), GridPaging.Total(30), _ => new TestGridRoute("/p"), pageSizes: [10, 25]),
            "pager", "status", "nav", "sizes");

        void Check(Widget widget, string root, params string[] parts)
        {
            var result = PageRenderer.Render(widget, Hosts.Context(Hosts.For(templates)));
            try
            {
                var html = Encoding.UTF8.GetString(result.Out.Written);
                Assert.Contains($"data-hw=\"{root}\"", html);
                if (root == "button") Assert.Contains("data-hw-variant=\"primary\"", html);
                foreach (var part in parts)
                    Assert.Contains($"data-hw-part=\"{root}-{part}\"", html);
                if (root == "field-affix")
                    foreach (var part in new[] { "prefix", "input", "suffix" })
                        Assert.Contains($"data-hw-part=\"field-{part}\"", html);
            }
            finally
            {
                result.Out.Dispose();
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("Dialog")]
    [InlineData("a.b")]
    public void PartNamesMustBeSingleLowercaseIdentifiers(string name) =>
        Assert.Throws<ArgumentException>(() => Text("Label").Part(name));

    private enum TestGridColumn { Name }

    private sealed record TestGridRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }
}
