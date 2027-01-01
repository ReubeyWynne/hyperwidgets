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
        Check(Kit.AppShell(Text("Brand"), [Text("Navigation")], Text("Content"), drawer: true, actions: Text("Actions")), "app-shell",
            "bar", "brand", "navigation", "content", "actions");
        Check(Kit.AppShell(Text("Brand").Part("app-shell-brand"), [Kit.NavItem("Home", "/", true)], Text("Content")),
            "app-shell", "bar", "brand", "navigation", "content");
        Check(Kit.Dialog("standard", "Title", Text("Body"), [Text("Done")]), "dialog", "header", "title", "body", "actions");
        Check(Kit.Dialog("compact", "Title", Text("Body"), [Text("Done")], compact: true), "dialog", "header", "title", "body", "actions");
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
        Check(Kit.Tabs("tabs", new Signal<string>("tab"), [new TabPanel("one", "One", Text("Body"))], "Tabs"), "tabs");
        Check(Kit.RouteTabs([new RouteTab("Home", "/", true)], "Route tabs"), "route-tabs");
        Check(Kit.Breadcrumbs([new Crumb("Home", "/"), new Crumb("Kit")]), "breadcrumbs");
        Check(Kit.Sheet("sheet", "Sheet", Text("Body"), []), "sheet");
        Check(Kit.Popover("pop", Text("Open"), Text("Body")), "popover");
        Check(Kit.Menu("menu", "Menu", [new MenuItem("Run", Js("void 0"))]), "menu");
        Check(Kit.Tooltip("tip", Kit.Button("Info"), "Hint"), "tooltip");
        Check(Kit.Checkbox(new Signal<bool>("check"), "Accept"), "checkbox");
        Check(Kit.Switch(new Signal<bool>("sw"), "Alerts"), "switch");
        Check(Kit.RadioGroup(new Signal<string>("radio"), [new ChoiceOption("a", "A")], "radio"), "radio-group");
        Check(Kit.DataGrid(["a"],
            [new GridColumn<string, TestGridColumn>(TestGridColumn.Name, new DataColumn<string>("Name", s => Text(s)))
            {
                Sortable = true,
                Filter = f => Kit.GridTextFilter(f, "Name"),
            }],
            new GridQuery<TestGridColumn>().WithFilter(TestGridColumn.Name, "a"),
            _ => new TestGridRoute("/grid"),
            s => "row-" + s,
            GridPaging.Total(1),
            filters: new Dictionary<TestGridColumn, GridFilter> { [TestGridColumn.Name] = new("name", "a", []) },
            selection: new GridSelection(new HashSet<string>(StringComparer.Ordinal) { "row-a" }, "sel", Kit.SubmitButton("Run"))),
            "data-grid", "sort", "filters", "filter", "filter-clear", "selection", "select");
        Check(Kit.Pager(new GridPage(1, 10), GridPaging.Total(30), _ => new TestGridRoute("/p"), pageSizes: [10, 25]),
            "pager", "status", "nav", "sizes");
        Check(Kit.ChoiceSelect(new Signal<string>("pick"), [new Choice<string>("a", "Alpha")], "pick"), "choice-select");
        Check(Kit.SearchChoice(new Signal<string>("searchPick"), null, "searchPick", [new Choice<string>("a", "Alpha")]),
            "combobox", "input", "list", "option");
        Check(Kit.Progress("Upload", 40), "progress");
        Check(Kit.SearchChoice(new Signal<string>("remotePick"), null, "remotePick", _ => new TestGridRoute("/choices")),
            "combobox", "input", "list");
        var optionsResult = PageRenderer.Render(
            Kit.SearchChoiceOptions("remotePick", new ChoicePage<string>([new Choice<string>("a", "Alpha")]), queryText: "a"),
            Hosts.Context(Hosts.For(templates)));
        try
        {
            var optionsHtml = Encoding.UTF8.GetString(optionsResult.Out.Written);
            Assert.Contains("data-hw-part=\"combobox-option\"", optionsHtml);
            Assert.Contains("data-choice-query=\"a\"", optionsHtml);
        }
        finally
        {
            optionsResult.Out.Dispose();
        }
        Check(Kit.ChoiceSelectMany(new Signal<string[]>("teamPick"), [new Choice<string>("a", "Alpha")], "teamPick"),
            "choice-select-many", "select");
        Check(Kit.SearchChoiceMany(new Signal<string[]>("teamSearch"), [new Choice<string>("a", "Alpha")], "teamSearch",
            [new Choice<string>("a", "Alpha")]),
            "combobox", "chips", "chip", "chip-remove", "input", "list");
        Check(Kit.FormSummary(new FormErrors([new FormError([new FieldPath("Quantity")], "Enter a whole number.")])),
            "form-summary", "title", "list", "link");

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
