namespace Hyper.Nodes;

/// <summary>
/// An unstyled native dialog element. A button opens it with <see cref="Command.ShowModal"/>, so it needs no script.
/// The dialog keeps its open state in the browser, and a patch of its content leaves it open. Its content gets a
/// bounded width and an unbounded height, like the body of a page.
/// </summary>
internal sealed record RawDialog(Widget Child) : Widget
{
    public DialogClosedBy ClosedBy { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (Key is null) throw ctx.Error("RawDialog needs a key, which buttons use as the target of their command.");
        var el = ctx.FastElement("dialog", Key, (false, false));
        el.Attr("closedby", ClosedBy switch
        {
            DialogClosedBy.CloseRequest => "closerequest",
            DialogClosedBy.None => "none",
            _ => "any",
        });
        // The browser owns this attribute. The server never writes it, so a patch would otherwise close an open dialog.
        el.Attr("data-preserve-attr", "open");
        el.Open();
        RenderChild(Child, ctx.Child(LayoutContext.Intern(ParentKind.FlexColumn, boundedWidth: true, boundedHeight: false, tightWidth: true, tightHeight: false)));
        el.Close();
    }
}

/// <summary>Sets a CSS custom property on the child's element, for a kit's or an app's own stylesheet rules.</summary>
internal sealed record CustomProperty(string PropertyName, string Value, Widget Child) : Widget
{
    protected override string DiagnosticName => "Var";

    internal override Key? RegionKey => Key ?? Child.RegionKey;
    public override Key? ElementId => Key ?? Child.ElementId;

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx) =>
        RenderChild(Child, ForwardKey(ctx).WithRootStyle(PropertyName, Value));
}
