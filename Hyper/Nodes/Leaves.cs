namespace Hyper.Nodes;

internal sealed record Text : Widget
{
    /// <summary>Text that the server renders.</summary>
    public string? Value { get; init; }

    /// <summary>An expression that Datastar keeps the text equal to, such as a signal.</summary>
    public Expr? Bound { get; init; }

    public TextStyle? Style { get; init; }

    /// <summary>When set, renders as <c>h1</c> to <c>h6</c> instead of <c>span</c>.</summary>
    public HeadingLevel? Heading { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var tag = Heading switch
        {
            HeadingLevel.H1 => "h1",
            HeadingLevel.H2 => "h2",
            HeadingLevel.H3 => "h3",
            HeadingLevel.H4 => "h4",
            HeadingLevel.H5 => "h5",
            HeadingLevel.H6 => "h6",
            _ => "span",
        };
        var el = ctx.FastElement(tag, Key, ctx.Layout.Fill((false, false)));
        el.Class("hw-t");
        if (Style is { } s)
        {
            if (s.Size is { } size) el.Style("font-size", size.Css);
            else if (s.Role is { } role) el.Style("font-size", role.SizeVar);
            if (s.Weight is { } weight) el.Style("font-weight", weight.Css);
            else if (s.Role is { } role) el.Style("font-weight", role.WeightVar);
            if (s.Color is { } color) { el.Class("hw-fg"); el.Style("--hw-fg", color.Css); }
            if (s.Decoration is { } decoration) el.Style("text-decoration", decoration switch
            {
                TextDecoration.Underline => "underline",
                TextDecoration.LineThrough => "line-through",
                TextDecoration.Overline => "overline",
                _ => "none",
            });
            if (s.LineHeight is { } lineHeight) el.Style("line-height", Css.Value(lineHeight.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (s.Tabular) el.Style("font-variant-numeric", "tabular-nums");
            if (s.LetterSpacing is { } letterSpacing) el.Style("letter-spacing", letterSpacing.Css);
            if (s.NoWrap || s.Overflow is not null) el.Style("white-space", "nowrap");
            if (s.AlignmentCss is { } alignment) el.Style("text-align", alignment);
            if (s.Overflow is { } overflow)
            {
                el.Style("overflow", "hidden");
                el.Style("text-overflow", overflow == TextOverflow.Ellipsis ? "ellipsis" : "clip");
            }
        }
        if (Bound is { } bound) el.Attr("data-text", bound.Code);
        el.Open();
        if (Value is not null) Html.AppendText(ctx.Out, Value);
        el.Close();
    }
}

/// <summary>
/// A link that works without JavaScript. By default, Datastar fetches eligible clicks as patches.
/// </summary>
internal sealed record Link(string Href, Widget Child) : Widget
{
    public LinkNavigation Navigation { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        var el = ctx.FastElement("a", Key, fill);
        el.Attr("href", Href);
        if (Navigation == LinkNavigation.Datastar) el.Attr("data-on:click", Widgets.Navigate().Code);
        el.Open();
        Child.Render(ctx.Child(ctx.Layout.SingleChild(fill)));
        el.Close();
    }
}
