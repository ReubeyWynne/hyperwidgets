namespace Hyper.UI.Nodes;

/// <summary>The shared frame for the drawer shell and the rail/bottom-bar shell.</summary>
internal sealed record AppShell(Widget Header, IReadOnlyList<Widget> Navigation, Widget Body) : Widget
{
    public bool Drawer { get; init; }
    public Widget? Actions { get; init; }
    public string NavigationLabel { get; init; } = "Main";

    private string NavKey => (Key ?? "shell") + "-nav";

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, true);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("AppShell needs a bounded width.");

        var bounded = ctx.Layout.BoundedHeight;
        var shell = ctx.Element("div", Key, ctx.Layout.Fill(Expands(ctx))).Class("ui-shell").Class("hw-cq")
            .Class(Drawer ? "ui-shell-drawer" : "ui-shell-rail").Attr("data-hw", "app-shell");
        if (bounded) shell.Class("ui-shell-bounded");
        shell.Open();

        var row = ctx.Child(new LayoutContext { Parent = ParentKind.FlexRow, BoundedWidth = false, BoundedHeight = false });
        var parts = ctx.Child();
        var content = ctx.Child(new LayoutContext { BoundedWidth = true, TightWidth = true, BoundedHeight = false });
        var bar = parts.Element("header", null, (true, false)).Class("ui-shell-bar").Attr("data-hw-part", "app-shell-bar");
        bar.Open();
        if (Drawer)
        {
            RenderChild(Kit.Button(Widgets.Text("Menu"), variant: ButtonVariant.Ghost, command: Command.TogglePopover(NavKey))
                .Attr("aria-label", "Open navigation")
                .Attr("aria-expanded", "false")
                .Attr("aria-controls", NavKey)
                .Class("ui-shell-menu"), row);
        }
        RenderChild(Drawer ? Header.Part("app-shell-brand") : Header, Drawer ? row : content);
        if (Actions is not null)
        {
            var actions = row.Element("div", null, (false, false)).Class("hw-row").Class("hw-ai-c")
                .Class("ui-shell-actions").Attr("data-hw-part", "app-shell-actions");
            actions.Open();
            RenderChild(Actions, row);
            actions.Close();
        }
        bar.Close();

        var main = parts.Element("div", null, (true, bounded)).Class("ui-shell-main");
        main.Open();

        var nav = parts.Element("nav", null, (true, false)).Class("ui-shell-nav")
            .Attr("data-hw-part", "app-shell-navigation").Attr("aria-label", NavigationLabel);
        if (Drawer) nav.Attr("id", NavKey).Attr("popover", "auto");
        nav.Open();
        foreach (var item in Navigation)
            RenderChild(item, content);
        nav.Close();

        var body = parts.Element("main", null, (true, bounded)).Class("ui-shell-body").Attr("data-hw-part", "app-shell-content");
        if (bounded)
            body.Attr("tabindex", "0");
        body.Open();
        RenderChild(Body, content);
        body.Close();

        main.Close();
        shell.Close();
    }
}
