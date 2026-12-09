namespace Hyper.Nodes;

/// <summary>
/// An unstyled native button element (<c>&lt;button type="button"&gt;</c>). It gives keyboard focus, Enter/Space
/// activation and disabled behaviour without imposing visual styling. Design-system buttons and custom clickable
/// rows build on this primitive.
/// </summary>
internal sealed record RawButton(Widget Child) : Widget
{
    /// <summary>
    /// The action to run on click. Without one, and without a <see cref="Command"/>, the button is disabled, as in Flutter.
    /// </summary>
    public Expr? OnPressed { get; init; }

    /// <summary>An invoker command that the browser runs on click, such as opening a dialog. It runs after <see cref="OnPressed"/>.</summary>
    public Command? Command { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        var el = ctx.Element("button", Key, fill).Attr("type", "button");
        if (Command is { } command) el.Attr("commandfor", command.Target).Attr("command", command.Name);
        if (OnPressed is { } action) el.Attr("data-on:click", action.Code);
        else if (Command is null) el.Attr("disabled");
        el.Open();
        Child.Render(ctx.Child(ctx.Layout.SingleChild(fill)));
        el.Close();
    }
}

/// <summary>
/// An unstyled native text input bound to a Datastar signal. Like Flutter's TextField, it expands to fill
/// available width and throws if placed in an unbounded horizontal parent.
/// </summary>
internal sealed record RawInput(Signal<string> Bind) : Widget
{
    public InputType Type { get; init; }
    public string? Placeholder { get; init; }
    public string? FieldName { get; init; }
    public string? Autocomplete { get; init; }
    public Expr? OnSubmit { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("RawInput has an unbounded width. Inside a Row, wrap it in Expanded or Flexible.");

        var el = ctx.Element("input", Key, ctx.Layout.Fill(Expands(ctx)))
            .Attr("type", Type.Value)
            .Attr($"data-bind:{Bind.AttrSuffix}");
        if (Placeholder is not null) el.Attr("placeholder", Placeholder);
        if (FieldName is not null) el.Attr("name", FieldName);
        if (Autocomplete is not null) el.Attr("autocomplete", Autocomplete);
        if (OnSubmit is { } submit)
            el.Attr("data-on:keydown", $"if (evt.key === 'Enter' && !evt.isComposing && evt.keyCode !== 229 && !evt.defaultPrevented) {{ evt.preventDefault(); {submit.Code} }}");
        el.OpenVoid();
    }
}

/// <summary>An unstyled native checkbox wrapped in a label, bound to a boolean Datastar signal.</summary>
internal sealed record RawCheckbox(Signal<bool> Bind, Widget Label) : Widget
{
    protected internal override void RenderCore(RenderContext ctx)
    {
        var label = ctx.Element("label", Key, ctx.Layout.Fill((false, false))).Class("hw-row").Class("hw-ai-c");
        label.Open();
        ctx.Out.Append($"<input type=\"checkbox\" data-bind:{Bind.AttrSuffix}>");
        Label.Render(ctx.Child(ctx.Layout.SingleChild((false, false)) with { Parent = ParentKind.FlexRow }));
        label.Close();
    }
}

/// <summary>
/// Flowing inline prose with mixed formatting, code spans and inline links. Renders as a block paragraph
/// whose children stay inline so text wraps naturally across lines.
/// </summary>
internal sealed record RichText(IReadOnlyList<TextSpan> Spans) : Widget
{
    public TextStyle? Style { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.Element("p", Key, ctx.Layout.Fill((false, false))).Class("hw-t").Class("hw-prose");
        if (Style is { } s)
        {
            if (s.Size is { } size) el.Style("font-size", size.Css);
            else if (s.Role is { } role) el.Style("font-size", role.SizeVar);
            if (s.Weight is { } weight) el.Style("font-weight", weight.Css);
            else if (s.Role is { } role) el.Style("font-weight", role.WeightVar);
            if (s.Color is { } color) el.Class("hw-fg").Style("--hw-fg", color.Css);
        }
        el.Open();
        foreach (var span in Spans) span.Write(ctx.Out);
        el.Close();
    }
}

/// <summary>An inline piece of text inside <see cref="RichText"/>.</summary>
public abstract record TextSpan
{
    internal abstract void Write(HtmlBuffer o);

    internal static void WriteStyle(HtmlBuffer o, TextStyle? s)
    {
        if (s is null) return;
        var has = false;
        void Add(string name, string value)
        {
            o.Append(has ? ";" : " style=\"");
            Html.AppendAttr(o.Append(name).Append(':'), value);
            has = true;
        }
        if (s.Size is { } size) Add("font-size", size.Css);
        else if (s.Role is { } role) Add("font-size", role.SizeVar);
        if (s.Weight is { } weight) Add("font-weight", weight.Css);
        else if (s.Role is { } role) Add("font-weight", role.WeightVar);
        if (s.Color is { } color) Add("color", color.Css);
        if (s.Decoration is { } decoration) Add("text-decoration", decoration switch
        {
            TextDecoration.Underline => "underline",
            TextDecoration.LineThrough => "line-through",
            TextDecoration.Overline => "overline",
            _ => "none",
        });
        if (has) o.Append('"');
    }
}

internal sealed record PlainSpan(string Value, TextStyle? Style) : TextSpan
{
    internal override void Write(HtmlBuffer o)
    {
        if (Style is null)
        {
            Html.AppendText(o, Value);
            return;
        }
        o.Append("<span");
        WriteStyle(o, Style);
        o.Append('>');
        Html.AppendText(o, Value);
        o.Append("</span>");
    }
}

internal sealed record TaggedSpan(string Tag, IReadOnlyList<TextSpan> Children, TextStyle? Style) : TextSpan
{
    internal override void Write(HtmlBuffer o)
    {
        o.Append('<').Append(Tag);
        WriteStyle(o, Style);
        o.Append('>');
        foreach (var child in Children) child.Write(o);
        o.Append("</").Append(Tag).Append('>');
    }
}

internal sealed record InlineLinkSpan(string Href, IReadOnlyList<TextSpan> Children, TextStyle? Style) : TextSpan
{
    internal override void Write(HtmlBuffer o)
    {
        o.Append("<a href=\"");
        Html.AppendAttr(o, Href);
        o.Append("\" data-on:click=\"");
        Html.AppendAttr(o, Widgets.Navigate().Code);
        o.Append('"');
        WriteStyle(o, Style);
        o.Append('>');
        foreach (var child in Children) child.Write(o);
        o.Append("</a>");
    }
}
