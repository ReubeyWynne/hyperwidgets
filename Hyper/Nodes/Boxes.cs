namespace Hyper.Nodes;

/// <summary>
/// One element with an optional size, padding and decoration. The factories Container, SizedBox
/// and Padding all create a Box, the same way Flutter's Container combines those widgets.
/// </summary>
internal sealed record Box : Widget
{
    public Widget? Child { get; init; }

    /// <summary>A fixed width, or <see cref="Length.Infinity"/> to fill the parent.</summary>
    public Length? Width { get; init; }

    /// <summary>A fixed height, or <see cref="Length.Infinity"/> to fill the parent.</summary>
    public Length? Height { get; init; }

    public EdgeInsets? Padding { get; init; }

    /// <summary>The background. A theme role that has a matching text role, such as Primary, also sets the text colour.</summary>
    public Color? Color { get; init; }

    public Radius? Radius { get; init; }
    public BorderSide? Border { get; init; }
    public SemanticTag Tag { get; init; }
    public string Label { get; init; } = "Container";

    protected override string DiagnosticName => Label;

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx)
    {
        // Flutter: a Container with no child and no size grows as large as its parent allows.
        var child = Child?.ExpandsCached(ctx) ?? (Label == "Container" ? (true, true) : (false, false));
        return (Width is { } w ? w.IsInfinity : child.Width,
                Height is { } h ? h.IsInfinity : child.Height);
    }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var layout = ctx.Layout;
        if (Width is { } w0 && w0.IsInfinity && !layout.BoundedWidth)
            throw ctx.Error($"{Label} asks for infinite width inside a parent that has an unbounded width.");
        if (Height is { } h0 && h0.IsInfinity && !layout.BoundedHeight)
            throw ctx.Error($"{Label} asks for infinite height inside a parent that has an unbounded height.");

        var fill = layout.Fill(Expands(ctx));
        bool fixedWidth = Width is { } w && !w.IsInfinity;
        bool fixedHeight = Height is { } h && !h.IsInfinity;

        var el = ctx.Element(Tag.Tag, Key, fill);
        // A tight constraint from the parent wins over the box's own size, as in Flutter.
        if (fixedWidth && !fill.Width) el.Style("width", Width!.Value.Css);
        if (fixedHeight && !fill.Height) el.Style("height", Height!.Value.Css);
        if (Padding is { } p) el.Style("padding", p.Css);
        if (Color is { } c)
        {
            el.Class("hw-bg").Style("--hw-bg", c.Css);
            if (c.On is { } on) el.Class("hw-fg").Style("--hw-fg", on);
        }
        if (Radius is { } r) el.Class("hw-rad").Style("--hw-rad", r.Css);
        if (Border is { } border) el.Class("hw-bd").Style("--hw-bd", border.Css);
        el.Open();

        var inner = layout.SingleChild((fill.Width || fixedWidth, fill.Height || fixedHeight)) with
        {
            BoundedWidth = layout.BoundedWidth || fixedWidth,
            BoundedHeight = layout.BoundedHeight || fixedHeight,
        };
        Child?.Render(ctx.Child(inner));
        el.Close();
    }
}

/// <summary>Positions its child inside itself. Center is an Align with the centre alignment.</summary>
internal sealed record Align(Widget Child, Alignment Alignment) : Widget
{
    protected override string DiagnosticName => Alignment == Alignment.Center ? "Center" : "Align";

    // Flutter: Align and Center grow to fill a bounded parent, and shrink to the child otherwise.
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, true);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        var el = ctx.Element("div", Key, fill)
            .Class("hw-grid")
            .Class(Alignment.PlaceItemsClass);
        el.Open();
        Child.Render(ctx.Child(new LayoutContext
        {
            Parent = ParentKind.Grid,
            BoundedWidth = ctx.Layout.BoundedWidth,
            BoundedHeight = ctx.Layout.BoundedHeight,
        }));
        el.Close();
    }
}

/// <summary>
/// Layers its children on top of each other. It renders as a one-cell CSS grid, so the stack
/// takes the size of its largest child, as Flutter's Stack does.
/// </summary>
internal sealed record Stack(IReadOnlyList<Widget?> Children) : Widget
{
    public Alignment Alignment { get; init; } = Alignment.TopLeft;
    public StackFit Fit { get; init; } = StackFit.Loose;

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx)
    {
        if (Fit == StackFit.Expand) return (true, true);
        bool width = false, height = false;
        foreach (var child in Children)
        {
            if (child is null or Positioned) continue;
            var e = child.ExpandsCached(ctx);
            width |= e.Width;
            height |= e.Height;
        }
        return (width, height);
    }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        // The stack's own CSS puts every child that isn't Positioned in its one grid cell, so a child's element doesn't
        // depend on its parent, and a patch can render the child on its own.
        var el = ctx.Element("div", Key, fill)
            .Class("hw-grid")
            .Class("hw-stack")
            .Class(Alignment.PlaceItemsClass);
        el.Open();

        bool expand = Fit == StackFit.Expand;
        var childLayout = new LayoutContext
        {
            Parent = ParentKind.Grid,
            InStack = true,
            BoundedWidth = ctx.Layout.BoundedWidth,
            BoundedHeight = ctx.Layout.BoundedHeight,
            TightWidth = expand,
            TightHeight = expand,
        };
        foreach (var child in Children)
        {
            if (child is null) continue;
            // A Stack treats Positioned children differently, and a hole can't say in advance what it holds.
            if (child is HoleWidget) throw new TemplateNotSupportedException("A Stack's children can't be template holes.");
            child.Render(ctx.Child(childLayout));
        }
        el.Close();
    }
}

/// <summary>Places a child of a Stack at fixed distances from the stack's edges.</summary>
internal sealed record Positioned(Widget Child) : Widget
{
    public Alignment? Anchor { get; init; }
    public Length? Left { get; init; }
    public Length? Top { get; init; }
    public Length? Right { get; init; }
    public Length? Bottom { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.InStack && Anchor is null)
            throw ctx.Error("Positioned must be a direct child of a Stack.");

        var next = ForwardKey(ctx) with
        {
            // Flutter: a positioned child has a definite width only when both horizontal edges are set.
            Layout = new LayoutContext
            {
                Parent = ParentKind.Grid,
                BoundedWidth = Left is not null && Right is not null,
                BoundedHeight = Top is not null && Bottom is not null,
            },
        };
        next = next.WithRootClass("hw-abs");
        if (Anchor is { } anchor)
            next = next.WithRootStyle("translate", FormattableString.Invariant($"{-50 * (1 + anchor.X)}% {-50 * (1 + anchor.Y)}%"));
        if (Left is { } l) next = next.WithRootStyle("left", l.Css);
        if (Top is { } t) next = next.WithRootStyle("top", t.Css);
        if (Right is { } r) next = next.WithRootStyle("right", r.Css);
        if (Bottom is { } b) next = next.WithRootStyle("bottom", b.Css);
        Child.Render(next);
    }
}

/// <summary>A scrolling viewport, like Flutter's SingleChildScrollView.</summary>
internal sealed record Scroll(Widget Child, Axis Direction = Axis.Vertical) : Widget
{
    private bool Vertical => Direction == Axis.Vertical;

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, true);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var layout = ctx.Layout;
        if (Vertical ? !layout.BoundedHeight : !layout.BoundedWidth)
        {
            var (dimension, parent) = Vertical ? ("height", "Column") : ("width", "Row");
            throw ctx.Error(
                $"Scroll was given an unbounded {dimension}, so it cannot decide how much to show. " +
                $"Inside a {parent}, wrap the Scroll in Expanded or a SizedBox.");
        }

        var fill = layout.Fill(Expands(ctx));
        var el = ctx.Element("div", Key, fill).Class(Vertical ? "hw-sy" : "hw-sx");
        if (!Vertical) el.Class("hw-row");
        el.Open();

        // The child has an unbounded main axis. That is the point of scrolling.
        Child.Render(ctx.Child(new LayoutContext
        {
            Parent = Vertical ? ParentKind.FlexColumn : ParentKind.FlexRow,
            BoundedWidth = Vertical && layout.BoundedWidth,
            BoundedHeight = !Vertical && layout.BoundedHeight,
            TightWidth = Vertical && fill.Width,
            TightHeight = !Vertical && fill.Height,
        }));
        el.Close();
    }
}
