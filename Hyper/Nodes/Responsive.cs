namespace Hyper.Nodes;

/// <summary>
/// Places minimum and maximum size constraints on its child, like Flutter's ConstrainedBox.
/// Setting <see cref="MaxWidth"/> or <see cref="MaxHeight"/> bounds that axis for descendants,
/// so scrolling or expanding widgets work inside it.
/// </summary>
internal sealed record ConstrainedBox(Widget? Child) : Widget
{
    public Length? MinWidth { get; init; }
    public Length? MaxWidth { get; init; }
    public Length? MinHeight { get; init; }
    public Length? MaxHeight { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) =>
        Child?.ExpandsCached(ctx) ?? (false, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var layout = ctx.Layout;
        if (MinWidth is { } minWidth && MaxWidth is { } maxWidth && minWidth.ExceedsPixels(maxWidth))
            throw ctx.Error("ConstrainedBox minWidth exceeds maxWidth.");
        if (MinHeight is { } minHeight && MaxHeight is { } maxHeight && minHeight.ExceedsPixels(maxHeight))
            throw ctx.Error("ConstrainedBox minHeight exceeds maxHeight.");

        var hasMaxWidth = MaxWidth is { } mw && !mw.IsInfinity;
        var hasMaxHeight = MaxHeight is { } mh && !mh.IsInfinity;

        var fill = layout.Fill(Expands(ctx));
        var el = ctx.FastElement("div", Key, fill);
        if (MinWidth is { } minW && !minW.IsInfinity) el.Style("min-width", minW.Css);
        if (hasMaxWidth) el.Style("max-width", MaxWidth!.Value.Css);
        if (MinHeight is { } minH && !minH.IsInfinity) el.Style("min-height", minH.Css);
        if (hasMaxHeight) el.Style("max-height", MaxHeight!.Value.Css);
        el.Open();

        if (Child is { } child)
        {
            var inner = LayoutContext.Intern(
                ParentKind.FlexColumn,
                layout.BoundedWidth || hasMaxWidth,
                layout.BoundedHeight || hasMaxHeight,
                fill.Width,
                fill.Height);
            child.Render(ctx.Child(ctx.InheritCssBounds(inner)));
        }
        el.Close();
    }
}

/// <summary>
/// Lays out children horizontally and wraps them onto new lines when there is no room, like Flutter's Wrap.
/// Children receive loose constraints and cannot use <see cref="Expanded"/>.
/// </summary>
internal sealed record Wrap(IReadOnlyList<Widget?> Children) : Widget
{
    public Space Spacing { get; init; }
    public Space RunSpacing { get; init; }
    public MainAxisAlignment Alignment { get; init; }
    public CrossAxisAlignment CrossAxisAlignment { get; init; } = CrossAxisAlignment.Start;

    /// <summary>Asks the browser to even out the lines, with <c>flex-wrap: balance</c>. Browsers without it wrap as usual.</summary>
    public bool Balance { get; init; }

    /// <summary>Draws a hairline in each gap with CSS gap decorations. Browsers without them show plain gaps.</summary>
    public bool Hairlines { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill((false, false));
        var el = ctx.FastElement("div", Key, fill);
        el.Class("hw-row");
        el.Class("hw-wrap");
        if (Balance) el.Class("hw-balance");
        if (Hairlines) el.Class("hw-hairlines");
        if (Css.AlignClass(CrossAxisAlignment) is { } align) el.Class(align);
        if (Css.JustifyClass(Alignment) is { } justify) el.Class(justify);
        if (!Spacing.IsZero || !RunSpacing.IsZero)
        {
            var run = RunSpacing.IsZero ? Spacing : RunSpacing;
            el.Style("gap", run == Spacing ? Spacing.Css : $"{run.Css} {Spacing.Css}");
        }
        el.Open();

        var childLayout = LayoutContext.Intern(
            ParentKind.FlexRow,
            ctx.Layout.BoundedWidth,
            boundedHeight: false,
            tightWidth: false,
            tightHeight: false);
        var childCtx = ctx.Child(childLayout);
        foreach (var child in Children)
            child?.Render(childCtx);
        el.Close();
    }
}

/// <summary>
/// A responsive CSS grid whose columns fit automatically to the available width without breakpoints.
/// Each cell is at least <see cref="MinChildWidth"/> wide (capped at 100% so narrow viewports never overflow).
/// </summary>
internal sealed record AutoGrid(Length MinChildWidth, IReadOnlyList<Widget?> Children) : Widget
{
    public Space Spacing { get; init; }
    public Space RunSpacing { get; init; }

    /// <summary>Draws a hairline in each gap with CSS gap decorations. Browsers without them show plain gaps.</summary>
    public bool Hairlines { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {

        var fill = ctx.Layout.Fill(Expands(ctx));
        var el = ctx.FastElement("div", Key, fill);
        el.Class("hw-grid");
        el.Style("grid-template-columns", $"repeat(auto-fit,minmax(min(100%,{MinChildWidth.Css}),1fr))");
        if (Hairlines) el.Class("hw-hairlines");
        if (!Spacing.IsZero || !RunSpacing.IsZero)
        {
            var run = RunSpacing.IsZero ? Spacing : RunSpacing;
            el.Style("gap", run == Spacing ? Spacing.Css : $"{run.Css} {Spacing.Css}");
        }
        el.Open();

        var childLayout = LayoutContext.Intern(
            ParentKind.Grid,
            boundedWidth: true,
            boundedHeight: false,
            tightWidth: true,
            tightHeight: false);
        var childCtx = ctx.Child(childLayout);
        foreach (var child in Children)
            child?.Render(childCtx);
        el.Close();
    }
}

/// <summary>
/// A two-pane responsive layout driven by a CSS container query (<c>@container</c>).
/// Below <see cref="Breakpoint"/>, the panes stack vertically; at or above it, <see cref="Primary"/> takes
/// the remaining width beside <see cref="Secondary"/>. The server renders one viewport-agnostic tree.
/// </summary>
internal sealed record Split(Breakpoint Breakpoint, Widget Primary, Widget Secondary, Length SecondaryWidth) : Widget
{
    public Space Spacing { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!Breakpoint.BuiltIn && !ctx.Request.Options.HasBreakpoint(Breakpoint))
            throw new InvalidOperationException(
                $"The breakpoint '{Breakpoint.Name}' isn't registered. Call options.AddBreakpoint in AddHyper.");

        var fill = ctx.Layout.Fill(Expands(ctx));
        // Container queries match an ancestor container, so the outer element establishes container-type: inline-size
        // and the inner grid queries it.
        var outer = ctx.FastElement("div", Key, fill);
        outer.Class("hw-cq");
        outer.Open();

        var gridCtx = ctx.Child(ctx.Layout.SingleChild(fill));
        var grid = gridCtx.FastElement("div", null, (true, fill.Height));
        grid.Class("hw-split");
        grid.Class(Breakpoint.SplitClass);
        grid.Style("--hw-side", SecondaryWidth.Css);
        if (fill.Height) grid.Class("hw-split-fill");
        if (!Spacing.IsZero) grid.Style("gap", Spacing.Css);
        grid.Open();

        var paneLayout = LayoutContext.Intern(
            ParentKind.Grid,
            boundedWidth: true,
            boundedHeight: fill.Height,
            tightWidth: true,
            tightHeight: fill.Height);
        var paneCtx = gridCtx.Child(paneLayout);
        Primary.Render(paneCtx);
        Secondary.Render(paneCtx);

        grid.Close();
        outer.Close();
    }
}
