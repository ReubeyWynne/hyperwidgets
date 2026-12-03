namespace Hyper.Nodes;

public sealed record Text : Widget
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
        var el = ctx.Element(tag, Key, ctx.Layout.Fill((false, false))).Class("hw-t");
        if (Style is { } s)
        {
            if (s.Size is { } size) el.Style("font-size", Css.Px(size));
            else if (s.Role is { } role) el.Style("font-size", $"var(--hw-{role}-size)");
            if (s.Weight is { } weight) el.Style("font-weight", weight.Css);
            else if (s.Role is { } role) el.Style("font-weight", $"var(--hw-{role}-weight)");
            if (s.Color is { } color) el.Class("hw-fg").Style("--hw-fg", color.Css);
            if (s.Decoration is { } decoration) el.Style("text-decoration", decoration switch
            {
                TextDecoration.Underline => "underline",
                TextDecoration.LineThrough => "line-through",
                TextDecoration.Overline => "overline",
                _ => "none",
            });
        }
        if (Bound is { } bound) el.Attr("data-text", bound.Code);
        el.Open();
        if (Value is not null) Html.AppendText(ctx.Out, Value);
        el.Close();
    }
}

public sealed record Button(Widget Label) : Widget
{
    /// <summary>The action to run on click. Without one, the button is disabled, as in Flutter.</summary>
    public Expr? OnPressed { get; init; }
    public ButtonVariant Variant { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.Element("button", Key, ctx.Layout.Fill((false, false)))
            .Class("btn")
            .Attr("type", "button");
        switch (Variant)
        {
            case ButtonVariant.Tonal: el.Class("tonal"); break;
            case ButtonVariant.Outlined: el.Class("outlined"); break;
            case ButtonVariant.Text: el.Class("text"); break;
        }
        if (OnPressed is { } action) el.Attr("data-on:click", action.Code);
        else el.Attr("disabled");
        el.Open();
        Label.Render(ctx.Child(ctx.Layout.SingleChild((false, false)) with { Parent = ParentKind.FlexRow }));
        el.Close();
    }
}

/// <summary>A text input that is bound to a signal.</summary>
public sealed record TextField(Signal<string> Bind) : Widget
{
    public string? Placeholder { get; init; }

    /// <summary>An action to run when the user presses Enter.</summary>
    public Expr? OnSubmit { get; init; }

    // Flutter: a TextField takes all of the available width.
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("TextField has an unbounded width. Inside a Row, wrap the TextField in Expanded.");

        var el = ctx.Element("input", Key, ctx.Layout.Fill(Expands(ctx)))
            .Class("field")
            .Attr($"data-bind:{Bind.AttrSuffix}");
        if (Placeholder is not null) el.Attr("placeholder", Placeholder);
        if (OnSubmit is { } submit) el.Attr("data-on:keydown", $"evt.key === 'Enter' && ({submit.Code})");
        el.OpenVoid();
    }
}

public sealed record Checkbox(Signal<bool> Bind, string Label) : Widget
{
    protected internal override void RenderCore(RenderContext ctx)
    {
        var label = ctx.Element("label", Key, ctx.Layout.Fill((false, false))).Class("check");
        label.Open();
        ctx.Out.Append($"<input type=\"checkbox\" data-bind:{Bind.AttrSuffix}>");
        ctx.Out.Append("<span>").Append(Html.Text(Label)).Append("</span>");
        label.Close();
    }
}

/// <summary>
/// A link that works without JavaScript. With Datastar, a click fetches the page as a patch
/// instead of loading a new document.
/// </summary>
public sealed record Link(string Href, Widget Child) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        var el = ctx.Element("a", Key, fill)
            .Attr("href", Href)
            .Attr("data-on:click__prevent", Widgets.Get(Href).Code);
        el.Open();
        Child.Render(ctx.Child(ctx.Layout.SingleChild(fill)));
        el.Close();
    }
}
