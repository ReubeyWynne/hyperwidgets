namespace Hyper.Nodes;

/// <summary>A Row or a Column. Both render as a CSS flex container.</summary>
public sealed record Flex(Axis Direction, IReadOnlyList<Widget?> Children) : Widget
{
    public MainAxisAlignment MainAxisAlignment { get; init; }
    public CrossAxisAlignment CrossAxisAlignment { get; init; } = CrossAxisAlignment.Center;
    public MainAxisSize MainAxisSize { get; init; } = MainAxisSize.Max;
    public double Spacing { get; init; }

    private bool Vertical => Direction == Axis.Vertical;

    protected override string Name => Vertical ? "Column" : "Row";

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

        if (stretch && !crossBounded)
            throw ctx.Error($"{Name} stretches its children across an unbounded {(Vertical ? "width" : "height")}.");

        var fill = layout.Fill(Expands(ctx));
        var el = ctx.Element("div", Key, fill)
            .Style("flex-direction", Vertical ? "column" : "row")
            .Style("align-items", Css.Align(CrossAxisAlignment));
        if (MainAxisAlignment != MainAxisAlignment.Start) el.Style("justify-content", Css.Justify(MainAxisAlignment));
        if (Spacing > 0) el.Style("gap", Css.Px(Spacing));
        el.Open();

        // Children get an unbounded main axis, as in Flutter. Only Expanded gives a child a definite size.
        var childLayout = new LayoutContext
        {
            Parent = Vertical ? ParentKind.FlexColumn : ParentKind.FlexRow,
            FlexAxis = Direction,
            FlexMainBounded = mainBounded,
            BoundedWidth = Vertical && crossBounded,
            BoundedHeight = !Vertical && crossBounded,
            TightWidth = Vertical && stretch,
            TightHeight = !Vertical && stretch,
        };
        foreach (var child in Children)
            child?.Render(ctx.Child(childLayout));

        el.Close();
    }
}

/// <summary>Makes its child fill the remaining space along the main axis of a Row or Column.</summary>
public sealed record Expanded(Widget Child, int Flex = 1) : Widget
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
        Child.Render(ForwardKey(ctx) with { Layout = inner with { FlexAxis = null, FlexFactor = Flex } });
    }
}
