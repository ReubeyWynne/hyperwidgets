namespace Hyper.Nodes;

/// <summary>A Row or a Column. Both render as a CSS flex container.</summary>
internal sealed record Flex(Axis Direction, IReadOnlyList<Widget?> Children) : Widget
{
    public MainAxisAlignment MainAxisAlignment { get; init; }
    public CrossAxisAlignment CrossAxisAlignment { get; init; } = CrossAxisAlignment.Center;
    public MainAxisSize MainAxisSize { get; init; } = MainAxisSize.Max;
    public Space Spacing { get; init; }
    public SemanticTag Tag { get; init; }

    /// <summary>Draws a hairline in each gap with CSS gap decorations. Browsers without them show plain gaps.</summary>
    public bool Hairlines { get; init; }

    private bool Vertical => Direction == Axis.Vertical;

    protected override string DiagnosticName => Vertical ? "Column" : "Row";

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx)
    {
        // Flutter: a flex takes all of its main axis when MainAxisSize is Max,
        // and all of its cross axis when it stretches its children.
        bool main = MainAxisSize == MainAxisSize.Max;
        bool cross = CrossAxisAlignment == CrossAxisAlignment.Stretch;
        return Vertical ? (cross, main) : (main, cross);
    }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var layout = ctx.Layout;
        bool mainBounded = Vertical ? layout.BoundedHeight : layout.BoundedWidth;
        bool crossBounded = Vertical ? layout.BoundedWidth : layout.BoundedHeight;
        bool stretch = CrossAxisAlignment == CrossAxisAlignment.Stretch;

        if (!Vertical && stretch && !crossBounded)
            throw ctx.Error("Row stretches its children across an unbounded height.");

        var fill = layout.Fill(Expands(ctx));
        var el = ctx.FastElement(Tag.Tag, Key, fill);
        if (!Vertical) el.Class("hw-row");
        if (Hairlines) el.Class("hw-hairlines");
        if (Css.AlignClass(CrossAxisAlignment) is { } align) el.Class(align);
        if (Css.JustifyClass(MainAxisAlignment) is { } justify) el.Class(justify);
        if (!Spacing.IsZero) el.Style("gap", Spacing.Css);
        el.Open();

        // Children get an unbounded main axis, as in Flutter. Only Expanded or Flexible gives a child a bounded size.
        // A Column stretches auto-width items through align-items, so their own markup can also be rendered as a patch.
        var childLayout = LayoutContext.Intern(
            Vertical ? ParentKind.FlexColumn : ParentKind.FlexRow,
            Vertical && crossBounded,
            !Vertical && crossBounded,
            tightWidth: false,
            !Vertical && stretch,
            flexAxis: Direction,
            flexMainBounded: mainBounded);
        var childCtx = ctx.Child(childLayout);
        foreach (var child in Children)
            child?.Render(childCtx);

        el.Close();
    }
}

/// <summary>Makes its child fill the remaining space along the main axis of a Row or Column.</summary>
internal sealed record Expanded(Widget Child, int Flex = 1) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var layout = ctx.Layout;
        if (layout.FlexAxis is not { } axis)
            throw ctx.Error("Expanded must be a direct child of a Row or Column.");

        if (!layout.FlexMainBounded)
        {
            var (parent, dimension) = axis == Axis.Vertical ? ("Column", "height") : ("Row", "width");
            throw ctx.Error(
                $"Expanded is inside a {parent} that has an unbounded {dimension}, so there is no remaining space to fill. " +
                $"This happens when the {parent} is inside a Scroll or inside another {parent} without Expanded.");
        }

        // Expanded renders no element. It changes the constraints of its child's element instead,
        // because a wrapper div would break the chain of flex containers.
        var inner = axis == Axis.Vertical
            ? layout with { BoundedHeight = true, TightHeight = true }
            : layout with { BoundedWidth = true, TightWidth = true };
        Child.Render(ForwardKey(ctx) with { Layout = inner with { FlexAxis = null, FlexFactor = Flex, FlexFit = FlexFit.Tight } });
    }
}

/// <summary>
/// Gives its child a bounded share of a Row or Column. With <see cref="FlexFit.Loose"/>, the child keeps its
/// natural size when there is room and shrinks when space is tight. With <see cref="FlexFit.Tight"/>, it behaves
/// like <see cref="Expanded"/>.
/// </summary>
internal sealed record Flexible(Widget Child, int Flex = 1, FlexFit Fit = FlexFit.Loose) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var layout = ctx.Layout;
        if (layout.FlexAxis is not { } axis)
            throw ctx.Error("Flexible must be a direct child of a Row or Column.");

        if (!layout.FlexMainBounded)
        {
            var (parent, dimension) = axis == Axis.Vertical ? ("Column", "height") : ("Row", "width");
            throw ctx.Error(
                $"Flexible is inside a {parent} that has an unbounded {dimension}, so there is no remaining space to share. " +
                $"This happens when the {parent} is inside a Scroll or inside another {parent} without Expanded.");
        }

        var tight = Fit == FlexFit.Tight;
        var inner = axis == Axis.Vertical
            ? layout with { BoundedHeight = true, TightHeight = tight }
            : layout with { BoundedWidth = true, TightWidth = tight };
        Child.Render(ForwardKey(ctx) with { Layout = inner with { FlexAxis = null, FlexFactor = Flex, FlexFit = Fit } });
    }
}
