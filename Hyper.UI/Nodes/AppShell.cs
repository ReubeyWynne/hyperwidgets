namespace Hyper.UI.Nodes;

/// <summary>
/// The page frame of <see cref="Kit.AppShell"/>. The shell is a size container, so its own width decides whether
/// the navigation is a column or a drawer, and the server renders one tree for every viewport.
/// </summary>
internal sealed record AppShell(Widget Title, Widget Navigation, Widget Body) : Widget
{
    public Widget? Actions { get; init; }

    private string NavKey => (Key ?? "shell") + "-nav";

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, true);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth || !ctx.Layout.BoundedHeight)
            throw ctx.Error("AppShell must fill a bounded box, such as the page itself. Put it at the root of the page.");

        var fill = ctx.Layout.Fill(Expands(ctx));
        var shell = ctx.Element("div", Key, fill).Class("ui-shell").Class("hw-cq").Attr("data-hw", "app-shell");
        shell.Open();

        var row = new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false };
        var bar = ctx.Child(new LayoutContext { Parent = ParentKind.Grid, TightWidth = true }).Element("header", null, (true, false))
            .Class("ui-shell-bar").Attr("data-hw-part", "app-shell-bar");
        bar.Open();
        RenderChild(Kit.Button(Text("Menu"), variant: ButtonVariant.Ghost, command: Command.TogglePopover(NavKey))
            .Attr("aria-label", "Open navigation")
            .Attr("aria-expanded", "false")
            .Attr("aria-controls", NavKey)
            .Class("ui-shell-menu"), ctx.Child(row));
        RenderChild(Title.Part("app-shell-brand"), ctx.Child(row));
        if (Actions is not null)
        {
            var actions = ctx.Child(row).Element("div", null, (false, false)).Class("hw-row").Class("hw-ai-c").Class("ui-shell-actions").Attr("data-hw-part", "app-shell-actions");
            actions.Open();
            RenderChild(Actions, ctx.Child(row));
            actions.Close();
        }
        bar.Close();

        var main = ctx.Child(new LayoutContext { Parent = ParentKind.Grid, TightWidth = true, TightHeight = true })
            .Element("div", null, (true, true)).Class("ui-shell-main");
        main.Open();
        var pane = ctx.Child(new LayoutContext { Parent = ParentKind.Grid, BoundedWidth = true, TightWidth = true, BoundedHeight = true, TightHeight = true });

        var nav = pane.Element("nav", null, (true, true)).Class("ui-shell-nav").Attr("data-hw-part", "app-shell-navigation").Attr("id", NavKey).Attr("popover", "auto")
            .Attr("aria-label", "Main");
        nav.Open();
        RenderChild(Navigation, ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false }));
        nav.Close();

        var body = pane.Element("main", null, (true, true)).Class("ui-shell-body").Attr("data-hw-part", "app-shell-content");
        body.Open();
        RenderChild(Body, ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false }));
        body.Close();

        main.Close();
        shell.Close();
    }

    private static Widget Text(string value) => Widgets.Text(value);
}
