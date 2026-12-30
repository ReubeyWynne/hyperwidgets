using Hyper.Testing;
using System.Text;
using Hyper.UI;
using Microsoft.AspNetCore.Http;
using static Hyper.Widgets;

namespace Hyper.Tests;

/// <summary>Invoker commands, dialogs, popovers and view transitions in the core, and the widgets of Hyper.UI.</summary>
public sealed class OverlayAndKitTests
{
    private sealed record WidgetPage(Widget Body) : Page
    {
        public override string Title => "Widget";
        protected override Widget Scaffold() => Body;
    }

    private static string Html(Widget tree, IServiceProvider? services = null, string? path = null)
    {
        var http = Hosts.Context(services ?? Hosts.Templates);
        if (path is not null) http.Request.Path = path;
        var shared = PageRenderer.Render(tree, http);
        try
        {
            return Encoding.UTF8.GetString(shared.Out.Written);
        }
        finally
        {
            shared.Out.Dispose();
        }
    }

    private static async Task<string> Run(IResult result, IServiceProvider services, bool datastar = true)
    {
        var http = Hosts.Context(services);
        http.Request.Method = datastar ? "POST" : "GET";
        if (datastar) http.Request.Headers["Datastar-Request"] = "true";
        var body = new MemoryStream();
        http.Response.Body = body;
        await result.ExecuteAsync(http);
        return Encoding.UTF8.GetString(body.ToArray());
    }

    [Fact]
    public void BreadcrumbsRenderALabelledOrderedListWithTheCurrentPageMarked()
    {
        var html = Html(Hyper.UI.Kit.Breadcrumbs([new Crumb("Home", "/"), new Crumb("Reports", "/reports"), new Crumb("Q3 <summary>", "/reports/q3")]));
        Assert.Contains("<nav", html);
        Assert.Contains("aria-label=\"Breadcrumb\"", html);
        Assert.Contains("<ol", html);
        Assert.Equal(3, html.Split("<li").Length - 1);
        Assert.Contains("href=\"/reports\"", html);
        Assert.Equal(1, html.Split("aria-current=\"page\"").Length - 1);
        Assert.DoesNotContain("href=\"/reports/q3\"", html);
        Assert.Contains("Q3 &lt;summary&gt;", html);
    }

    [Fact]
    public void BreadcrumbsKeepAStepWithoutAnHrefAsText()
    {
        var html = Html(Hyper.UI.Kit.Breadcrumbs([new Crumb("Home", "/"), new Crumb("Archive"), new Crumb("Item")], label: "Trail"));
        Assert.Contains("aria-label=\"Trail\"", html);
        Assert.Equal(1, html.Split("<a ").Length - 1);
    }

    [Fact]
    public void AConfirmDialogRunsItsActionOnlyFromTheConfirmButtonAndStartsOnCancel()
    {
        var html = Html(Hyper.UI.Kit.ConfirmDialog("drop", "Delete project?", "This <cannot> be undone.", Js("go()"), "Delete"));
        Assert.Contains("role=\"alertdialog\"", html);
        Assert.Contains("aria-describedby=\"drop-message\"", html);
        Assert.Contains("id=\"drop-message\"", html);
        Assert.Contains("This &lt;cannot&gt; be undone.", html);
        Assert.Equal(1, html.Split("go()").Length - 1);
        Assert.Equal(1, html.Split("autofocus").Length - 1);
        var cancel = html[html.IndexOf("id=\"drop-cancel\"", StringComparison.Ordinal)..];
        Assert.True(cancel.IndexOf("autofocus", StringComparison.Ordinal) < cancel.IndexOf("id=\"drop-confirm\"", StringComparison.Ordinal));
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(html, "command=\"close\"").Count);
    }

    [Fact]
    public void LocalTabsRenderATablistWithPanelsThatShowOnlyTheSelectedValue()
    {
        var html = Html(Hyper.UI.Kit.Tabs("sec", new Signal<string>("_tab"),
            [new TabPanel("a", "Overview", Text("First")), new TabPanel("b", "Details", Text("Second"))], "Sections"));
        Assert.Contains("role=\"tablist\"", html);
        Assert.Contains("aria-label=\"Sections\"", html);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html, "role=\"tab\"").Count);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html, "role=\"tabpanel\"").Count);
        Assert.Contains("aria-controls=\"sec-panel-a\"", html);
        Assert.Contains("aria-labelledby=\"sec-tab-b\"", html);
        Assert.Contains("id=\"sec-panel-b\"", html);
        Assert.Contains("aria-selected=\"true\"", html);
        Assert.Contains("data-class:ui-tab-off=", html);
        Assert.Contains("ui-tab-off", html);
        Assert.Contains("_tab", html);
    }

    [Fact]
    public void LocalTabsRejectEmptyAndDuplicateTabs()
    {
        var signal = new Signal<string>("_tab");
        Assert.Throws<ArgumentException>(() => Hyper.UI.Kit.Tabs("x", signal, [], "Empty"));
        Assert.Throws<ArgumentException>(() => Hyper.UI.Kit.Tabs("x", signal,
            [new TabPanel("a", "One", Text("1")), new TabPanel("a", "Two", Text("2"))], "Twice"));
    }

    [Fact]
    public void RouteTabsAreLinksInANavigationLandmarkWithTheActivePageMarked()
    {
        var html = Html(Hyper.UI.Kit.RouteTabs([new RouteTab("Profile", "/me", true), new RouteTab("Billing", "/me/billing", false)], "Account"));
        Assert.Contains("<nav", html);
        Assert.Contains("aria-label=\"Account\"", html);
        Assert.DoesNotContain("role=\"tab", html);
        Assert.Equal(2, html.Split("<a ").Length - 1);
        Assert.Equal(1, html.Split("aria-current=\"page\"").Length - 1);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void NavItemForHrefUsesTheRequestedNavigationAndKeepsItsActiveState(bool document, bool datastar)
    {
        var item = document
            ? Hyper.UI.Kit.NavItem("Home", "/", active: true)
            : Hyper.UI.Kit.NavItem("Home", "/", active: true, navigation: LinkNavigation.Datastar);
        var html = Html(item);

        Assert.Contains("href=\"/\"", html);
        Assert.Contains("aria-current=\"page\"", html);
        Assert.Equal(datastar, html.Contains("data-on:click=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void NavItemForRouteUsesTheRequestedNavigationAndKeepsItsActiveState(bool document, bool datastar)
    {
        var route = new NavRoute("/");
        var item = document
            ? Hyper.UI.Kit.NavItem("Home", route, active: true)
            : Hyper.UI.Kit.NavItem("Home", route, active: true, navigation: LinkNavigation.Datastar);
        var html = Html(item);

        Assert.Contains("href=\"/\"", html);
        Assert.Contains("aria-current=\"page\"", html);
        Assert.Equal(datastar, html.Contains("data-on:click=", StringComparison.Ordinal));
    }

    [Fact]
    public void AButtonWithACommandNamesItsTargetAndIsEnabled()
    {
        var html = Html(RawButton(Text("Open"), command: Command.ShowModal("confirm")));
        Assert.Contains("commandfor=\"confirm\" command=\"show-modal\"", html);
        Assert.DoesNotContain("disabled", html);
    }

    [Fact]
    public void AButtonWithoutActionOrCommandIsDisabled() =>
        Assert.Contains(" disabled>", Html(RawButton(Text("x"))));

    [Fact]
    public void ADialogRendersItsCloseRuleAndKey()
    {
        var html = Html(RawDialog("confirm", Text("Sure?"), DialogClosedBy.CloseRequest));
        Assert.Contains("<dialog id=\"confirm\"", html);
        Assert.Contains("closedby=\"closerequest\"", html);
    }

    [Fact]
    public void ADialogWithoutAKeyIsALayoutError() =>
        Assert.Contains("RawDialog needs a key", Assert.Throws<LayoutException>(() => Html(new Nodes.RawDialog(Text("x")))).Message);

    [Fact]
    public void PopoverAddsThePopoverAttribute() =>
        Assert.Contains("popover=\"manual\"", Html(Container(key: "p", child: Text("x")).Popover(PopoverMode.Manual)));

    [Theory]
    [InlineData("todo-5", "view-transition-name:hw-todo-5")]
    [InlineData("a b;c}", "view-transition-name:hw-a-b-c-")]
    public void ViewTransitionNamesAreCssIdentifiers(string name, string expected) =>
        Assert.Contains(expected, Html(Container(key: "k", child: Text("x")).MovesAs(name)));

    [Theory]
    [InlineData("color")]
    [InlineData("--a;b")]
    public void VarRejectsNamesThatArentCustomProperties(string name) =>
        Assert.Throws<ArgumentException>(() => Text("x").Var(name, "1"));

    [Fact]
    public void VarKeepsItsValueInsideTheDeclaration() =>
        Assert.Contains("--x:1  color:red", Html(Container(key: "k", child: Text("x")).Var("--x", "1; color:red")));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATemplateHoleInAViewTransitionNameMatchesNormalRendering(bool datastar)
    {
        var page = new TransitionPage("row 7; x");
        var expected = await Run(page, Hosts.NoTemplates, datastar);
        Assert.Equal(expected, await Run(page, Hosts.Templates, datastar));
        Assert.Equal(expected, await Run(page, Hosts.Templates, datastar));
        Assert.Contains("view-transition-name:hw-row-7--x", expected);
    }

    [Fact]
    public async Task APatchWithAViewTransitionAsksDatastarForOne()
    {
        var page = new WidgetPage(Container(key: "a", child: Text("x")));
        Assert.Contains("data: useViewTransition true\n", await Run(Patch.PageElements(page, "a").WithViewTransition(), Hosts.Templates));
        Assert.DoesNotContain("useViewTransition", await Run(Patch.PageElements(page, "a"), Hosts.Templates));
    }

    [Fact]
    public async Task AScopedViewTransitionNamesTheElementThatItRunsOn()
    {
        var page = new WidgetPage(Container(key: "a", child: Text("x")));
        var sse = await Run(Patch.PageElements(page, "a").WithViewTransition("list"), Hosts.Templates);
        Assert.Contains("data: useViewTransition true\ndata: viewTransitionSelector #list\n", sse);

        var plain = await Run(Patch.PageElements(page, "a").WithViewTransition(), Hosts.Templates);
        Assert.DoesNotContain("viewTransitionSelector", plain);
    }

    [Fact]
    public async Task CombinedTransitionsKeepASharedScopeAndOtherwiseUseTheDocument()
    {
        var page = new WidgetPage(Column(children: [Text("a", key: "a"), Text("b", key: "b")]));
        var a = Patch.PageElements(page, "a").WithViewTransition("one");
        var b = Patch.PageElements(page, "b").WithViewTransition("one");
        var c = Patch.PageElements(page, "b").WithViewTransition("two");

        Assert.Contains("viewTransitionSelector #one", await Run(a + b, Hosts.Templates));
        Assert.Contains("viewTransitionSelector #one", await Run(a + Patch.Remove("z"), Hosts.Templates));
        var mixed = await Run(a + c, Hosts.Templates);
        Assert.Contains("useViewTransition true", mixed);
        Assert.DoesNotContain("viewTransitionSelector", mixed);
    }

    [Fact]
    public async Task AViewTransitionSendsTheKeyedElementsAsOneEvent()
    {
        var page = new WidgetPage(Column(children: [Text("a", key: "a"), Text("b", key: "b"), Text("c", key: "c")]));
        var sse = await Run((Patch.PageElements(page, "a", "b") + Patch.Remove("c")).WithViewTransition(), Hosts.Templates);
        var events = sse.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(2, events.Length);
        Assert.Contains("useViewTransition true", events[0]);
        Assert.Contains("id=\"a\"", events[0]);
        Assert.Contains("id=\"b\"", events[0]);
        Assert.Equal("event: datastar-patch-elements\ndata: selector #c\ndata: mode remove", events[1]);
    }

    [Fact]
    public void KitButtonsRenderTheirVariant()
    {
        Assert.Contains("class=\"w hw-fw hw-fh ui-btn ui-danger\"", Html(Kit.Button("x", onPressed: Js("1"), variant: ButtonVariant.Danger)));
        Assert.Contains("class=\"w hw-fw hw-fh ui-btn\"", Html(Kit.Button("x", onPressed: Js("1"))));
    }

    [Fact]
    public void EveryIconDrawsAtLeastOneShape()
    {
        foreach (var icon in Enum.GetValues<IconName>())
            Assert.Contains("<path", Html(Kit.Icon(icon)).Replace("<circle", "<path").Replace("<rect", "<path"));
    }

    [Fact]
    public void AnIconIsHiddenUnlessItHasALabel()
    {
        var plain = Html(Kit.Icon(IconName.Search));
        Assert.Contains("aria-hidden=\"true\"", plain);
        Assert.Contains("viewBox=\"0 0 24 24\"", plain);
        Assert.Contains("ui-icon", plain);
        var labelled = Html(Kit.Icon(IconName.Warning, 20, "Warning"));
        Assert.Contains("role=\"img\"", labelled);
        Assert.Contains("aria-label=\"Warning\"", labelled);
        Assert.DoesNotContain("aria-hidden", labelled);
    }

    [Fact]
    public void AnIconComesFromAnSvgString()
    {
        var html = Html(Kit.Icon(SvgIcon.Parse(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 16 16\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\"><path d=\"M2 8h12\"/><g><circle cx=\"8\" cy=\"8\" r=\"3\"></circle></g></svg>")));
        Assert.Contains("viewBox=\"0 0 16 16\"", html);
        Assert.Contains("<path d=\"M2 8h12\"", html);
        Assert.Contains("<circle cx=\"8\" cy=\"8\" r=\"3\"", html);
        Assert.Contains("stroke-width=\"2\"", html);
    }

    [Fact]
    public void AnSvgStringWithoutPaintIsDrawnAsAFilledGlyph()
    {
        var html = Html(Kit.Icon(SvgIcon.Parse("<svg viewBox=\"0 0 24 24\"><path d=\"M12 2 2 22h20z\"/></svg>")));
        Assert.Contains("fill=\"currentColor\"", html);
        Assert.Contains("stroke=\"none\"", html);
    }

    [Theory]
    [InlineData("<svg><script>alert(1)</script></svg>")]
    [InlineData("<svg><path d=\"M0 0\" onclick=\"alert(1)\"/></svg>")]
    [InlineData("<svg><path d=\"M0 0\" style=\"fill:red\"/></svg>")]
    [InlineData("<svg><a href=\"javascript:alert(1)\"><path d=\"M0 0\"/></a></svg>")]
    [InlineData("<svg><foreignObject><div/></foreignObject></svg>")]
    [InlineData("<svg><path d=\"M0 0\" fill=\"url(#x)\"/></svg>")]
    [InlineData("<svg viewBox=\"0 0 24\"><path d=\"M0 0\"/></svg>")]
    [InlineData("<div/>")]
    [InlineData("<!DOCTYPE svg [<!ENTITY x \"y\">]><svg><path d=\"M0 0\"/></svg>")]
    [InlineData("<svg><path")]
    public void AnSvgStringThatIsNotAPlainDrawingIsRefused(string markup) =>
        Assert.Throws<FormatException>(() => SvgIcon.Parse(markup));

    [Fact]
    public void AnIconButtonNamesItselfForAssistiveTechnology()
    {
        var html = Html(Kit.IconButton(IconName.Close, "Close", onPressed: Js("1")));
        Assert.Contains("aria-label=\"Close\"", html);
        Assert.Contains("ui-icon-btn", html);
    }

    [Fact]
    public void APopoverAnchorsItsContentToItsTrigger()
    {
        var html = Html(Kit.Popover("info", Text("Info"), Text("Body")));
        Assert.Contains("ui-popover-trigger", html);
        Assert.Equal(3, html.Split("--ui-anchor:--ui-a-info", StringSplitOptions.None).Length);
        Assert.Contains("commandfor=\"info\" command=\"toggle-popover\"", html);
        Assert.Contains("popover=\"auto\"", html);
    }

    [Fact]
    public void MenuItemsRunTheirActionAndCloseTheMenu()
    {
        var html = Html(Kit.Menu("more", "More", [
            new MenuItem("Rename", Js("rename()")),
            MenuItem.Link("Profile", "/profile"),
            new MenuItem("Delete", null) { Danger = true },
        ]));
        Assert.Contains("id=\"more-trigger\"", html);
        Assert.Contains("aria-haspopup=\"menu\"", html);
        Assert.Contains("aria-expanded=\"false\"", html);
        Assert.Contains("focusgroup=\"menu wrap nomemory\"", html);
        Assert.Contains("aria-labelledby=\"more-trigger\"", html);
        Assert.Contains("autofocus", html);
        Assert.Contains("commandfor=\"more\" command=\"hide-popover\" data-on:click=\"rename()\"", html);
        Assert.Matches("<a[^>]*class=\"[^\"]*\\bui-menu-item\\b[^\"]*\" href=\"/profile\"", html);
        Assert.Contains("ui-menu-item ui-danger", html);
    }

    [Fact]
    public void TabularNumbersKeepTheBodyFont()
    {
        var html = Html(Kit.Tabular("182 kB"));
        Assert.Contains("class=\"w hw-fw hw-fh ui-tabular hw-t\"", html);
    }

    [Fact]
    public void ADialogKeepsItsOpenAttributeThroughAPatch() =>
        Assert.Contains("data-preserve-attr=\"open\"", Html(RawDialog("confirm", Text("Sure?"))));

    [Fact]
    public void AnOverlayOpensOnHoverOnlyWhenAsked()
    {
        Assert.DoesNotContain("data-ui-hover", Html(Kit.Menu("more", "More", [new MenuItem("Rename", null)])));
        Assert.Contains("data-ui-hover", Html(Kit.Menu("more", "More", [new MenuItem("Rename", null)], openOnHover: true)));
        Assert.Contains("data-ui-hover", Html(Kit.Popover("info", Text("Info"), Text("Body"), openOnHover: true)));
    }

    [Fact]
    public void ASheetOpensAtTheSideOnlyWhenAsked()
    {
        Assert.DoesNotContain("ui-sheet-end", Html(Kit.Sheet("filters", "Filters", Text("Body"))));
        Assert.Contains("ui-sheet ui-sheet-end", Html(Kit.Sheet("filters", "Filters", Text("Body"), placement: SheetPlacement.End)));
    }

    [Fact]
    public void ASheetIsADialogWithANativeScroller()
    {
        var html = Html(Kit.Sheet("filters", "Filters", Text("Body")));
        Assert.Contains("<dialog id=\"filters\"", html);
        Assert.Contains("ui-sheet-scroller", html);
        Assert.Contains("ui-sheet-spacer", html);
        Assert.Contains("commandfor=\"filters\" command=\"close\"", html);
        Assert.Contains("aria-labelledby=\"filters-title\"", html);
        Assert.Contains("id=\"filters-title\"", html);
    }

    [Fact]
    public void AFieldAssociatesItsLabelAndDescriptionWithTheControl()
    {
        var html = Html(Kit.Field("Email", Kit.TextField(new Signal<string>("email")), hint: "Work address", key: "email-field"));

        Assert.Contains("ui-label\" for=\"email-field-control\"", html);
        Assert.Contains("id=\"email-field-control\" aria-describedby=\"email-field-control-description\"", html);
        Assert.Contains("id=\"email-field-control-description\"", html);
    }

    [Fact]
    public void AFieldKeepsTheKeyOfAControlWithModifiers()
    {
        var control = Kit.TextField(new Signal<string>("email"), key: "email").Class("custom");
        var html = Html(Kit.Field("Email", control, hint: "Work address"));

        Assert.Contains("for=\"email\"", html);
        Assert.Contains("id=\"email\"", html);
        Assert.Contains("aria-describedby=\"email-description\"", html);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFieldKeepsAnIdThroughDecoration(bool explicitId)
    {
        var bind = new Signal<string>("email");
        var control = explicitId ? Kit.TextField(bind).Attr("id", "email") : Kit.TextField(bind, key: "email");
        var html = Html(Kit.Field("Email", Widgets.Theme(Brightness.Dark, control.Var("--test", "1"))));

        Assert.Contains("for=\"email\"", html);
        Assert.Matches("""<input[^>]* id="email"[^>]*>""", html);
        Assert.DoesNotContain("id=\"ui-field-email\"", html);
    }

    private sealed record Row(string Name, int Size);

    [Fact]
    public void ADataListIsATableForAssistiveTechnology()
    {
        var html = Html(Kit.DataList<Row>(
            [new("a", 1), new("b", 2)],
            [new("Name", r => Text(r.Name)) { Width = ColumnWidth.Flex(1) }, new("Size", r => Text($"{r.Size}")) { AlignEnd = true }],
            rowKey: r => "row-" + r.Name));

        Assert.Contains("<table", html);
        Assert.Contains("<thead", html);
        Assert.Contains("<tbody", html);
        Assert.Contains("<th", html);
        Assert.Contains("<td", html);
        Assert.DoesNotContain("<div role=", html);
        Assert.Contains("role=\"table\"", html);
        Assert.Contains("role=\"rowgroup\"", html);
        Assert.Contains("--ui-dl-cols:minmax(0,1fr) minmax(max-content,auto)", html);
        Assert.Contains("id=\"row-a\"", html);
        Assert.Contains("role=\"cell\" data-label=\"Size\"", html);
        Assert.Contains("role=\"columnheader\"", html);
    }

    [Fact]
    public void ADataListScrollsUnderAPinnedHeaderOnlyWhenItHasAMaxHeight()
    {
        Row[] rows = [new("a", 1)];
        DataColumn<Row>[] columns = [new("Name", r => Text(r.Name)) { Sticky = true }, new("Size", r => Text($"{r.Size}"))];

        var plain = Html(Kit.DataList(rows, [new("Name", r => Text(r.Name)), columns[1]]));
        Assert.DoesNotContain("ui-dl-scroll", plain);
        Assert.DoesNotContain("ui-sticky", plain);

        var scrolling = Html(Kit.DataList(rows, columns, maxHeight: 240));
        Assert.Contains("ui-dl-scroll", scrolling);
        Assert.Contains("max-height:240px", scrolling);
        Assert.Equal(2, scrolling.Split("ui-sticky").Length - 1);
    }

    [Fact]
    public void ATemplatedHeaderMarksCurrentDocumentLinksOnEachRequest()
    {
        var page = new SiteHeaderExample();
        Assert.IsAssignableFrom<ITemplated>(page);
        var home = Html(page, path: "/");
        var html = Html(page, path: "/work/café/");

        Assert.Equal(["/", "/"], CurrentLinks(TestDom.Parse(home)));
        Assert.Equal(["/work/caf%C3%A9?from=nav", "/work/caf%C3%A9?from=nav"], CurrentLinks(TestDom.Parse(html)));
        Assert.DoesNotContain("data-on:click", html);

        static IEnumerable<string?> CurrentLinks(IEnumerable<TestDom.Node> nodes)
        {
            foreach (var element in nodes.OfType<TestDom.Element>())
            {
                if (element.Tag == "a" && element.Attrs.Contains(("aria-current", "page")))
                    yield return element.Attrs.Single(attr => attr.Name == "href").Value;
                foreach (var link in CurrentLinks(element.Children)) yield return link;
            }
        }
    }

    [Fact]
    public void AnAppShellCanGrowWithItsContent()
    {
        var shell = Kit.AppShell(Text("T"), Text("Nav"), Text("Body"));
        Assert.DoesNotContain("ui-shell-bounded", Html(Column(children: [shell])));
        Assert.Contains("ui-shell-bounded", Html(shell));
    }

    [Fact]
    public void AnAppShellMenuButtonDescribesItsDrawerState()
    {
        var html = Html(Kit.AppShell(Text("T"), Text("Nav"), Text("Body")));
        Assert.Contains("aria-expanded=\"false\"", html);
        Assert.Contains("aria-controls=\"shell-nav\"", html);
    }

    [Fact]
    public void KitStylesheetAppliesCrossBrowserSafeguardsAndPlatformEnhancements()
    {
        var services = Hosts.Services(o => o.UseHyperUI());
        var css = Normalise(services.Options().Stylesheet);
        static string Normalise(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace(";}", "}");
        void ContainsRule(string rule) => Assert.Contains(Normalise(rule), css);

        ContainsRule("dialog.w:modal{overscroll-behavior:contain}");
        ContainsRule("dialog.w::backdrop{overflow:hidden;overscroll-behavior:contain}");
        ContainsRule("animation:none!important");
        ContainsRule("@supports (position-area:block-end){");
        ContainsRule("flip-block,flip-inline,flip-block flip-inline");
        ContainsRule("transition:translate var(--hw-motion-exit,0ms),display var(--hw-motion-exit,0ms),overlay var(--hw-motion-exit,0ms);transition-behavior:allow-discrete");
        ContainsRule("content:attr(data-label)/''");
        ContainsRule(".ui-field:is([aria-invalid='true'],:user-invalid)");
    }

    [Fact]
    public void ACommandPaletteRendersAccessibleLocalAndServerModes()
    {
        var query = new Signal<string>("paletteQuery");
        var local = Html(Kit.CommandPalette("cmd", query, [
            PaletteCommand.Action("Archive", new Expr("$status = 'archived'"), description: "Archive item", group: "Actions", shortcut: "A"),
            PaletteCommand.Link("Docs", "/docs", group: "Navigate"),
            PaletteCommand.Action("Publish", onPressed: null, group: "Actions", disabled: true),
        ], title: "Commands"));

        Assert.Contains("id=\"cmd\"", local);
        Assert.Contains("data-hw=\"command-palette\"", local);
        Assert.Contains("data-search-dialog", local);
        Assert.Contains("data-palette-filter=\"local\"", local);
        Assert.Contains("role=\"combobox\"", local);
        Assert.Contains("aria-controls=\"cmd-options\"", local);
        Assert.Contains("role=\"listbox\"", local);
        Assert.Contains("id=\"cmd-results\"", local);
        Assert.Contains("role=\"group\"", local);
        Assert.Contains("data-palette-group", local);
        Assert.Contains("href=\"/docs\"", local);
        Assert.Contains("data-command-search=\"Archive Archive item Actions\"", local);
        Assert.Contains("aria-hidden=\"true\">A<", local);
        Assert.Contains("aria-disabled=\"true\"", local);
        Assert.Contains("disabled", local);
        Assert.Contains("data-palette-empty", local);
        Assert.Contains("hidden", local);

        var server = Html(Kit.CommandPalette("srv", query, [], onQuery: new Expr("@post('/search')"), emptyText: "Nothing found."));
        Assert.DoesNotContain("data-palette-filter=\"local\"", server);
        Assert.Contains("data-on:input__debounce.150ms=\"@post('/search')\"", server);
        Assert.Contains("Nothing found.", server);
        Assert.Contains("0 commands", server);

        var services = Hosts.Services(o => o.UseHyperUI().UseCommandPalette());
        Assert.Contains("data-search-dialog", services.Options().ClientScriptAsset.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ACommandPaletteListUsesUniqueOptionIdsAndTypedRoutes()
    {
        var html = Html(Kit.CommandPaletteList("pal", [
            PaletteCommand.Link("Home", new SiteRoute("/"), key: "opt-home"),
            PaletteCommand.Action("Run", new Expr("$ran = true")),
            PaletteCommand.Action("Blocked", new Expr("$blocked = true"), disabled: true),
        ], statusText: "3 items ready"));

        Assert.Contains("id=\"pal-results\"", html);
        Assert.Contains("id=\"pal-options\"", html);
        Assert.Contains("id=\"opt-home\"", html);
        Assert.Contains("id=\"pal-option-1\"", html);
        Assert.Contains("id=\"pal-option-2\"", html);
        Assert.Contains("3 items ready", html);
        Assert.Contains("aria-disabled=\"true\"", html);
        Assert.DoesNotContain("data-on:click=\"$blocked = true\"", html);
    }

    private sealed record SiteRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }

    [Fact]
    public void ATreeRendersRolesLevelsKeysAndRovingTabIndex()
    {
        var html = Html(Kit.Tree("files", [
            new TreeNode("n-src", "src")
            {
                Expanded = true,
                Children = [
                    new TreeNode("n-sub", "sub")
                    {
                        Expanded = false,
                        HasChildren = true,
                        Children = [new TreeNode("n-leaf", "Leaf.cs")],
                    },
                    new TreeNode("n-main", "Main.cs") { Selected = true },
                ],
            },
            new TreeNode("n-readme", "README.md"),
        ], "Project files"));

        Assert.Contains("id=\"files\"", html);
        Assert.Contains("role=\"tree\"", html);
        Assert.Contains("aria-label=\"Project files\"", html);
        Assert.Contains("id=\"n-src-item\"", html);
        Assert.Contains("aria-level=\"1\"", html);
        Assert.Contains("aria-setsize=\"2\"", html);
        Assert.Contains("aria-posinset=\"1\"", html);
        Assert.Contains("aria-expanded=\"true\"", html);
        Assert.Contains("id=\"n-sub-group\"", html);
        Assert.Contains("aria-expanded=\"false\"", html);
        Assert.Contains("role=\"group\"", html);
        Assert.Contains("hidden", html);
        Assert.Contains("aria-level=\"3\"", html);
        Assert.Contains("id=\"n-main-item\"", html);
        Assert.Equal(1, html.Split("tabindex=\"0\"").Length - 1);

        var services = Hosts.Services(o => o.UseHyperUI().UseTree());
        Assert.Contains("data-tree", services.Options().ClientScriptAsset.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ALazyTreeBranchRendersTypedLoadRouteAndTreeChildren()
    {
        var tree = Html(Kit.Tree("lazy-files", [
            new TreeNode("branch-a", "services") { LoadChildren = new SiteRoute("/tree/services") },
            new TreeNode("branch-b", "docs") { LoadChildren = new SiteRoute("/tree/docs"), Loaded = true },
        ], "Lazy files"));

        Assert.Contains("data-tree-load-url=\"/tree/services\"", tree);
        Assert.Contains("data-tree-load-method=\"GET\"", tree);
        Assert.Contains("data-tree-level=\"1\"", tree);
        Assert.Contains("data-tree-loaded=\"true\"", tree);
        Assert.Equal(2, tree.Split("aria-expanded=\"false\"").Length - 1);

        var children = Html(Kit.TreeChildren("branch-a", [
            new TreeNode("svc-api", "api.csproj"),
        ], parentLevel: 1));
        Assert.Contains("id=\"branch-a-group\"", children);
        Assert.Contains("data-tree-loaded=\"true\"", children);
        Assert.Contains("aria-level=\"2\"", children);
        Assert.Contains("id=\"svc-api-item\"", children);

        var empty = Html(Kit.TreeChildren("branch-empty", [], parentLevel: 1));
        Assert.Contains("No items.", empty);
        Assert.Contains("data-tree-loaded=\"true\"", empty);
    }

    [Fact]
    public void AToastRegionRendersScopedLiveAnnouncersAndQueuedItems()
    {
        var html = Html(Kit.ToastRegion("notices", [
            Kit.Toast("t1", "Saved record.", Status.Success, title: "Saved", actionLabel: "Undo", onAction: new Expr("$undo = true"), durationMs: 4000),
            Kit.Toast("t2", "Could not save.", Status.Danger, title: "Error", durationMs: 0, dismissible: true),
        ], label: "App notifications", maxVisible: 3));

        Assert.Contains("id=\"notices\"", html);
        Assert.Contains("role=\"region\"", html);
        Assert.Contains("aria-label=\"App notifications\"", html);
        Assert.Contains("data-toast-max=\"3\"", html);
        Assert.Contains("data-toast-live=\"polite\"", html);
        Assert.Contains("data-toast-live=\"assertive\"", html);
        Assert.Contains("data-toast-status=\"success\"", html);
        Assert.Contains("data-toast-live-mode=\"polite\"", html);
        Assert.Contains("data-toast-duration=\"4000\"", html);
        Assert.Contains("data-toast-action", html);
        Assert.Contains("Undo", html);
        Assert.Contains("aria-label=\"Dismiss Saved\"", html);
        Assert.DoesNotContain("<button disabled type=\"button\" data-hw=\"button\" data-toast-dismiss", html);
        Assert.Contains("data-toast-status=\"danger\"", html);
        Assert.Contains("data-toast-live-mode=\"assertive\"", html);
        Assert.Contains("data-toast-duration=\"0\"", html);

        var services = Hosts.Services(o => o.UseHyperUI().UseToasts());
        Assert.Contains("data-toast-region", services.Options().ClientScriptAsset.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ADateFieldFormatsTypedBoundsAsIsoAcrossCultures()
    {
        var bind = new Signal<DateOnly>("releaseDate");
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in new[] { "en-GB", "en-US" })
            {
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(name);
                var html = Html(Kit.DateField(bind,
                    min: new DateOnly(2024, 2, 1),
                    max: new DateOnly(2024, 2, 29),
                    stepDays: 7,
                    required: true,
                    invalid: true,
                    lang: name,
                    key: "release-date"));

                Assert.Contains("type=\"date\"", html);
                Assert.Contains("min=\"2024-02-01\"", html);
                Assert.Contains("max=\"2024-02-29\"", html);
                Assert.Contains("step=\"7\"", html);
                Assert.Contains($"lang=\"{name}\"", html);
                Assert.Contains("aria-invalid=\"true\"", html);
                Assert.Contains("ui-date", html);
            }
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void DateConstraintsValidateLeapDaysAndCultures()
    {
        Assert.True(DateConstraints.TryParseIso("2024-02-29", out var leap));
        Assert.Equal(new DateOnly(2024, 2, 29), leap);
        Assert.Equal("2024-02-29", DateConstraints.FormatIso(leap));
        Assert.False(DateConstraints.TryParseIso("2025-02-29", out _));
        Assert.False(DateConstraints.TryParseIso("29/02/2024", out _));

        var min = new DateOnly(2024, 2, 1);
        var max = new DateOnly(2024, 2, 29);
        Assert.Null(DateConstraints.Validate(leap, min, max));

        var gb = DateConstraints.Validate(new DateOnly(2024, 1, 31), min, max, System.Globalization.CultureInfo.GetCultureInfo("en-GB"));
        var us = DateConstraints.Validate(new DateOnly(2024, 1, 31), min, max, System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("Enter a date on or after 01/02/2024.", gb);
        Assert.Equal("Enter a date on or after 2/1/2024.", us);

        var gbMax = DateConstraints.Validate(new DateOnly(2024, 3, 1), min, max, System.Globalization.CultureInfo.GetCultureInfo("en-GB"));
        var usMax = DateConstraints.Validate(new DateOnly(2024, 3, 1), min, max, System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        Assert.Equal("Enter a date on or before 29/02/2024.", gbMax);
        Assert.Equal("Enter a date on or before 2/29/2024.", usMax);

        var bind = new Signal<DateOnly>("releaseDate");
        Assert.Throws<ArgumentException>(() => Kit.DateField(bind, min: max, max: min));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.DateField(bind, stepDays: 0));
        Assert.Throws<ArgumentException>(() => DateConstraints.Validate(leap, min: max, max: min));
    }

    [Fact]
    public void AuditAlignmentExposesHooksDensityAndInvalidStates()
    {
        var toggle = new Signal<bool>("toggle");
        var choice = new Signal<string>("choice");
        var tab = new Signal<string>("tab");
        var amount = new Signal<string>("amount");

        var tabsHtml = Html(Kit.Tabs("audit-tabs", tab, [new TabPanel("one", "One", Text("Body"))], "Audit tabs"));
        var sheetHtml = Html(Kit.Sheet("audit-sheet", "Sheet", Text("Body"), []));
        var popoverHtml = Html(Kit.Popover("audit-pop", Text("Open"), Text("Body")));
        var menuHtml = Html(Kit.Menu("audit-menu", "Menu", [new MenuItem("Run", Js("void 0"))]));
        var tipHtml = Html(Kit.Tooltip("audit-tip", Kit.Button("Info"), "Helpful hint"));
        var checkHtml = Html(Kit.Checkbox(toggle, "Accept", invalid: true));
        var switchHtml = Html(Kit.Switch(toggle, "Alerts", invalid: true));
        var radioHtml = Html(Kit.RadioGroup(choice, [new ChoiceOption("a", "A")], "choice", invalid: true));
        var affixHtml = Html(Kit.FieldAffix(Kit.TextField(amount, invalid: true), "$", "USD"));

        Assert.Contains("data-hw=\"tabs\"", tabsHtml);
        Assert.Contains("data-hw=\"sheet\"", sheetHtml);
        Assert.Contains("data-hw=\"popover\"", popoverHtml);
        Assert.Contains("data-hw=\"menu\"", menuHtml);
        Assert.Contains("data-hw=\"tooltip\"", tipHtml);
        Assert.Contains("data-hw=\"checkbox\"", checkHtml);
        Assert.Contains("<input type=\"checkbox\" data-bind:toggle aria-invalid=\"true\">", checkHtml);
        Assert.DoesNotContain("data-hw=\"checkbox\" aria-invalid=\"true\"", checkHtml);
        Assert.Contains("data-hw=\"switch\"", switchHtml);
        Assert.Contains("<input type=\"checkbox\" data-bind:toggle aria-invalid=\"true\">", switchHtml);
        Assert.DoesNotContain("data-hw=\"switch\" aria-invalid=\"true\"", switchHtml);
        Assert.Contains("data-hw=\"radio-group\"", radioHtml);
        Assert.Contains("aria-invalid=\"true\"", radioHtml);
        Assert.Contains("data-hw=\"field-affix\"", affixHtml);
        Assert.Contains("aria-invalid=\"true\"", affixHtml);

        var css = File.ReadAllText(Path.Combine(Repo.Root, "Hyper.UI", "Styles", "kit.css"));
        Assert.Contains("min-height: max(var(--ui-control-h), var(--ui-hit));", css);
        Assert.Contains(".ui-switch input[aria-invalid='true']", css);
        Assert.Contains(".ui-check:has(input[aria-invalid='true'])", css);
        Assert.Contains(".ui-radios[aria-invalid='true']", css);
        Assert.Contains(".ui-field-affix:has([aria-invalid='true'], :user-invalid)", css);
    }

    [Fact]
    public void ADateRangeAssociatesErrorsWithBothControlsAndSupportsOpenBounds()
    {
        var start = new Signal<string>("rangeStart");
        var end = new Signal<string>("rangeEnd");

        var invalidHtml = Html(Kit.DateRange("window", "Release window", start, end,
            min: new DateOnly(2024, 1, 1), max: new DateOnly(2026, 12, 31),
            allowOpenStart: true, allowOpenEnd: false,
            error: "End date must be on or after start date."));

        Assert.Contains("role=\"group\"", invalidHtml);
        Assert.Contains("aria-labelledby=\"window-legend\"", invalidHtml);
        Assert.Contains("id=\"window-description\"", invalidHtml);
        Assert.Contains("role=\"alert\"", invalidHtml);
        Assert.Equal(2, invalidHtml.Split("aria-invalid=\"true\"").Length - 1);
        Assert.Equal(2, invalidHtml.Split("aria-describedby=\"window-description\"").Length - 1);
        Assert.Matches("""id="window-end"[^>]*required""", invalidHtml);
        Assert.DoesNotMatch("""id="window-start"[^>]*required""", invalidHtml);
        Assert.Contains("min=\"2024-01-01\"", invalidHtml);
        Assert.Contains("max=\"2026-12-31\"", invalidHtml);

        var validHtml = Html(Kit.DateRange("window", "Release window", start, end, hint: "Optional bounds."));
        Assert.DoesNotContain("aria-invalid", validHtml);
        Assert.DoesNotContain("role=\"alert\"", validHtml);
        Assert.Contains("Optional bounds.", validHtml);

        Assert.True(DateConstraints.TryParseOptionalIso("", out var emptyDate));
        Assert.Null(emptyDate);
        Assert.True(DateConstraints.TryParseOptionalIso("2024-02-29", out var parsed));
        Assert.Equal(new DateOnly(2024, 2, 29), parsed);
        Assert.False(DateConstraints.TryParseOptionalIso("2025-02-29", out _));

        Assert.Equal("End date must be on or after start date.",
            DateConstraints.ValidateRange(new DateOnly(2024, 6, 10), new DateOnly(2024, 6, 5)));
        Assert.Null(DateConstraints.ValidateRange(new DateOnly(2024, 6, 10), new DateOnly(2024, 6, 10), allowEqual: true));
        Assert.Equal("End date must be after start date.",
            DateConstraints.ValidateRange(new DateOnly(2024, 6, 10), new DateOnly(2024, 6, 10), allowEqual: false));
        Assert.Null(DateConstraints.ValidateRange(null, new DateOnly(2024, 6, 10), allowOpenStart: true));
        Assert.Equal("Enter a start date.",
            DateConstraints.ValidateRange(null, new DateOnly(2024, 6, 10), allowOpenStart: false));
        Assert.Null(DateConstraints.ValidateRange(new DateOnly(2024, 6, 10), null, allowOpenEnd: true));
        Assert.Equal("Enter an end date.",
            DateConstraints.ValidateRange(new DateOnly(2024, 6, 10), null, allowOpenEnd: false));
        Assert.Equal("Enter a date on or after 01/06/2024.",
            DateConstraints.ValidateRange(new DateOnly(2024, 5, 31), new DateOnly(2024, 6, 10),
                min: new DateOnly(2024, 6, 1), culture: System.Globalization.CultureInfo.GetCultureInfo("en-GB")));
        Assert.Throws<ArgumentException>(() => Kit.DateRange("bad", "Bad", start, end,
            min: new DateOnly(2025, 1, 1), max: new DateOnly(2024, 1, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.DateRange("bad", "Bad", start, end, stepDays: 0));
    }

    [Fact]
    public void ProgressRendersDeterminateIndeterminateAndValidatesArguments()
    {
        var det = Html(Kit.Progress("Release upload", 64, max: 100, key: "up"));
        Assert.Contains("<progress", det);
        Assert.Contains("id=\"up\"", det);
        Assert.Contains("data-hw=\"progress\"", det);
        Assert.Contains("aria-label=\"Release upload\"", det);
        Assert.Contains("value=\"64\"", det);
        Assert.Contains("max=\"100\"", det);
        Assert.DoesNotContain("ui-progress-indeterminate", det);

        var clampedHigh = Html(Kit.Progress("Over", 250, max: 100));
        Assert.Contains("value=\"100\"", clampedHigh);
        var clampedLow = Html(Kit.Progress("Under", -10, max: 50));
        Assert.Contains("value=\"0\"", clampedLow);
        Assert.Contains("max=\"50\"", clampedLow);

        var ind = Html(Kit.Progress("Syncing replicas", key: "sync"));
        Assert.Contains("data-hw=\"progress\"", ind);
        Assert.Contains("aria-label=\"Syncing replicas\"", ind);
        Assert.Contains("ui-progress-indeterminate", ind);
        Assert.DoesNotContain("value=", ind);

        Assert.Throws<ArgumentException>(() => Kit.Progress("  "));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.Progress("Bad", 10, max: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.Progress("Bad", 10, max: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Kit.Progress("Bad", double.PositiveInfinity));
    }

    private sealed record NavRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }
}

public sealed partial record TransitionPage(string Label) : Page
{
    public override string Title => "Transition";

    protected override Widget Scaffold() =>
        Container(key: "row", child: Text(Label)).MovesAs(Label);
}

internal sealed partial record SiteHeaderExample : Component
{
    protected override Widget Build() =>
        Kit.SiteHeader(Text("Studio"), [
            new("Home", new SiteRoute("/")),
            new("Café", new SiteRoute("/work/caf%C3%A9?from=nav")),
        ]);

    private sealed record SiteRoute(string Url) : IRoute
    {
        public string Method => "GET";
    }
}
