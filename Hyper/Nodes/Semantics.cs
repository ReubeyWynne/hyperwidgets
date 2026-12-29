namespace Hyper.Nodes;

/// <summary>A native disclosure using HTML <c>&lt;details&gt;</c> and its keyboard-operable <c>&lt;summary&gt;</c>.</summary>
internal sealed record Details(Widget Summary, Widget Content) : Widget
{
    public bool Open { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Content.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.FastElement("details", Key, ctx.Layout.Fill(Expands(ctx)));
        if (Open) el.Attr("open");
        el.Open();
        var summary = ctx.FastElement("summary", null, (false, false));
        summary.Open();
        Summary.Render(ctx.Child(ctx.Layout.SingleChild((false, false))));
        summary.Close();
        Content.Render(ctx.Child(ctx.Layout.SingleChild(Expands(ctx))));
        el.Close();
    }
}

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

    /// <summary>Makes the button submit its form, so the browser checks the form's fields first. It needs no action of its own.</summary>
    public bool Submit { get; init; }

    /// <summary>The successful-control name for a submit button.</summary>
    public string? Name { get; init; }

    /// <summary>The successful-control value for a submit button.</summary>
    public string? Value { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => Child.ExpandsCached(ctx);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var fill = ctx.Layout.Fill(Expands(ctx));
        var el = ctx.FastElement("button", Key, fill);
        el.Attr("type", Submit ? "submit" : "button");
        if (Submit && Name is not null) el.Attr("name", Name);
        if (Submit && Value is not null) el.Attr("value", Value);
        if (Command is { } command)
        {
            el.Attr("commandfor", command.Target.Value);
            el.Attr("command", command.Name);
        }
        if (OnPressed is { } action) el.Attr("data-on:click", action.Code);
        else if (Command is null && !Submit) el.Attr("disabled");
        el.Open();
        Child.Render(ctx.Child(ctx.Layout.SingleChild(fill)));
        el.Close();
    }
}

/// <summary>
/// An unstyled native text input bound to a Datastar signal. Like Flutter's TextField, it expands to fill
/// available width and throws if placed in an unbounded horizontal parent.
/// </summary>
internal sealed record RawInput(Signal<string>? Bind) : Widget
{
    public InputType Type { get; init; }
    /// <summary>The initial value of an input without a signal. A bound input takes its value from the signal.</summary>
    public string? Value { get; init; }
    public string? Placeholder { get; init; }
    public string? FieldName { get; init; }
    public string? Autocomplete { get; init; }
    public Expr? OnSubmit { get; init; }
    public bool Disabled { get; init; }
    public bool ReadOnly { get; init; }
    public bool Required { get; init; }
    public string? Min { get; init; }
    public string? Max { get; init; }
    public string? Step { get; init; }
    public string? Pattern { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("RawInput has an unbounded width. Inside a Row, wrap it in Expanded or Flexible.");

        if (Bind is null && string.IsNullOrEmpty(FieldName))
            throw ctx.Error("A RawInput without a signal needs a name, because the browser leaves an unnamed field out of the form.");
        if (Bind is not null && Value is not null)
            throw ctx.Error("A RawInput with a signal takes its value from the signal. Remove value.");
        if (Value is not null && Type.Value == "password")
            throw ctx.Error("A password input never renders a value, because the page would carry the password in its HTML.");

        var el = ctx.FastElement("input", Key, ctx.Layout.Fill(Expands(ctx)));
        el.Attr("type", Type.Value);
        if (Bind is not null) el.Attr($"data-bind:{Bind.AttrSuffix}");
        if (Value is not null) el.Attr("value", Value);
        if (Placeholder is not null) el.Attr("placeholder", Placeholder);
        if (FieldName is not null) el.Attr("name", FieldName);
        if (Autocomplete is not null) el.Attr("autocomplete", Autocomplete);
        if (Min is not null) el.Attr("min", Min);
        if (Max is not null) el.Attr("max", Max);
        if (Step is not null) el.Attr("step", Step);
        if (Pattern is not null) el.Attr("pattern", Pattern);
        if (Disabled) el.Attr("disabled");
        if (ReadOnly) el.Attr("readonly");
        if (Required) el.Attr("required");
        if (OnSubmit is { } submit)
            el.Attr("data-on:keydown", $"if (evt.key === 'Enter' && !evt.isComposing && evt.keyCode !== 229 && !evt.defaultPrevented) {{ evt.preventDefault(); {submit.Code} }}");
        el.OpenVoid();
    }
}

/// <summary>A hidden input with no signal. It takes no space, because <c>type="hidden"</c> renders nothing.</summary>
internal sealed record HiddenInput(string Name, string Value) : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (false, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        var el = ctx.FastElement("input", Key, (false, false));
        el.Attr("type", "hidden");
        el.Attr("name", Name);
        el.Attr("value", Value);
        el.OpenVoid();
    }
}

/// <summary>
/// The antiforgery token as a hidden form field, for a form that posts without script. In <see cref="CsrfMode.Token"/> mode
/// the field carries this viewer's token and the response is marked <c>no-store</c>. In the other modes it renders nothing.
/// </summary>
internal sealed record CsrfToken : Widget
{
    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (false, false);

    // The token belongs to one viewer, so a template must not store it.
    protected override bool CanBakeTemplate => false;

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (ctx.Request.Options.Csrf != CsrfMode.Token) return;
        var http = ctx.Request.Http;
        var antiforgery = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>(http.RequestServices)
            ?? throw ctx.Error("CsrfToken needs the antiforgery services, which AddHyper registers when Csrf is Token.");
        var tokens = antiforgery.GetAndStoreTokens(http);
        if (!http.Response.HasStarted) http.Response.Headers.CacheControl = "no-store";
        ctx.Element("input", Key, (false, false))
            .Attr("type", "hidden")
            .Attr("name", tokens.FormFieldName)
            .Attr("value", tokens.RequestToken ?? "")
            .OpenVoid();
    }
}

/// <summary>
/// An unstyled native file input with no signal. The browser sends the chosen files when its form posts as
/// <c>multipart/form-data</c>. It fills the available width.
/// </summary>
internal sealed record RawFileInput(string FieldName) : Widget
{
    public string? Accept { get; init; }
    public bool Multiple { get; init; }
    public bool Disabled { get; init; }
    public bool Required { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("RawFileInput has an unbounded width. Inside a Row, wrap it in Expanded or Flexible.");

        var el = ctx.FastElement("input", Key, ctx.Layout.Fill(Expands(ctx)));
        el.Attr("type", "file");
        el.Attr("name", FieldName);
        if (Accept is not null) el.Attr("accept", Accept);
        if (Multiple) el.Attr("multiple");
        if (Disabled) el.Attr("disabled");
        if (Required) el.Attr("required");
        el.OpenVoid();
    }
}

/// <summary>An unstyled native multi-line text input bound to a Datastar signal. It fills the available width.</summary>
internal sealed record RawTextArea(Signal<string>? Bind) : Widget
{
    /// <summary>The initial text of a text area without a signal. A bound text area takes its text from the signal.</summary>
    public string? Value { get; init; }
    public int Rows { get; init; } = 3;
    public string? Placeholder { get; init; }
    public string? FieldName { get; init; }
    public int? MaxLength { get; init; }
    public bool Disabled { get; init; }
    public bool ReadOnly { get; init; }
    public bool Required { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("RawTextArea has an unbounded width. Inside a Row, wrap it in Expanded or Flexible.");

        if (Bind is null && string.IsNullOrEmpty(FieldName))
            throw ctx.Error("A RawTextArea without a signal needs a name, because the browser leaves an unnamed field out of the form.");
        if (Bind is not null && Value is not null)
            throw ctx.Error("A RawTextArea with a signal takes its text from the signal. Remove value.");

        var el = ctx.FastElement("textarea", Key, ctx.Layout.Fill(Expands(ctx)));
        el.Attr("rows", Rows.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (Bind is not null) el.Attr($"data-bind:{Bind.AttrSuffix}");
        if (Placeholder is not null) el.Attr("placeholder", Placeholder);
        if (FieldName is not null) el.Attr("name", FieldName);
        if (MaxLength is { } max) el.Attr("maxlength", max.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (Disabled) el.Attr("disabled");
        if (ReadOnly) el.Attr("readonly");
        if (Required) el.Attr("required");
        el.Open();
        // The HTML parser drops one newline that follows the opening tag, so a leading newline needs a second one.
        if (!string.IsNullOrEmpty(Value)) ctx.Out.Append(Value[0] is '\n' or '\r' ? "\n" : "").Append(Html.Text(Value));
        el.Close();
    }
}

/// <summary>An unstyled native select bound to a Datastar signal. It fills the available width.</summary>
internal sealed record RawSelect(Signal<string>? Bind, IReadOnlyList<ChoiceOption> Options) : Widget
{
    /// <summary>The chosen option of a select without a signal. A bound select takes its choice from the signal.</summary>
    public string? Selected { get; init; }
    public string? FieldName { get; init; }
    public bool Disabled { get; init; }
    public bool Required { get; init; }

    protected internal override (bool Width, bool Height) Expands(RenderContext ctx) => (true, false);

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (!ctx.Layout.BoundedWidth)
            throw ctx.Error("RawSelect has an unbounded width. Inside a Row, wrap it in Expanded or Flexible.");

        if (Bind is null && string.IsNullOrEmpty(FieldName))
            throw ctx.Error("A RawSelect without a signal needs a name, because the browser leaves an unnamed field out of the form.");
        if (Bind is not null && Selected is not null)
            throw ctx.Error("A RawSelect with a signal takes its choice from the signal. Remove selected.");

        var el = ctx.FastElement("select", Key, ctx.Layout.Fill(Expands(ctx)));
        if (Bind is not null) el.Attr($"data-bind:{Bind.AttrSuffix}");
        if (FieldName is not null) el.Attr("name", FieldName);
        if (Disabled) el.Attr("disabled");
        if (Required) el.Attr("required");
        el.Open();
        var o = ctx.Out;
        for (var i = 0; i < Options.Count; i++)
        {
            var option = Options[i];
            Html.AppendAttr(o.AppendUtf8("<option value=\""u8), option.Value).Append('"');
            if (option.Disabled) o.AppendUtf8(" disabled"u8);
            if (Selected is not null && option.Value == Selected) o.AppendUtf8(" selected"u8);
            o.Append('>');
            Html.AppendText(o, option.Label).AppendUtf8("</option>"u8);
        }
        el.Close();
    }
}

/// <summary>An unstyled native radio button wrapped in a label. Every radio of a group shares one name and one signal.</summary>
internal sealed record RawRadio(Signal<string>? Bind, string GroupName, ChoiceOption Choice, bool GroupDisabled) : Widget
{
    /// <summary>Whether a radio without a signal starts chosen. A bound radio takes its state from the signal.</summary>
    public bool Checked { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (Bind is not null && ctx.Shared.WithoutScript)
            throw ctx.Error("A page without script can't render a radio group with a signal. Pass a name and the chosen value instead.");
        var label = ctx.FastElement("label", Key, ctx.Layout.Fill((false, false)));
        label.Class("hw-row");
        label.Class("hw-ai-c");
        label.Open();
        var o = ctx.Out;
        Html.AppendAttr(o.AppendUtf8("<input type=\"radio\" name=\""u8), GroupName).AppendUtf8("\" value=\""u8);
        Html.AppendAttr(o, Choice.Value).Append('"');
        if (Bind is not null) o.AppendUtf8(" data-bind:"u8).Append(Bind.AttrSuffix);
        if (Checked) o.AppendUtf8(" checked"u8);
        if (GroupDisabled || Choice.Disabled) o.AppendUtf8(" disabled"u8);
        o.Append('>');
        new Text { Value = Choice.Label }.Render(ctx.Child(LayoutContext.Intern(ParentKind.FlexRow, ctx.Layout.BoundedWidth, ctx.Layout.BoundedHeight, tightWidth: false, tightHeight: false)));
        label.Close();
    }
}

/// <summary>An unstyled native checkbox wrapped in a label, bound to a boolean Datastar signal.</summary>
internal sealed record RawCheckbox(Signal<bool>? Bind, Widget Label) : Widget
{
    /// <summary>The name of a checkbox without a signal. The form sends <see cref="Value"/> under it when the box is checked.</summary>
    public string? FieldName { get; init; }
    public string Value { get; init; } = "true";
    public bool Checked { get; init; }

    protected internal override void RenderCore(RenderContext ctx)
    {
        if (Bind is not null && ctx.Shared.WithoutScript)
            throw ctx.Error("A page without script can't render a checkbox with a signal. Pass a name instead.");
        if (Bind is null && string.IsNullOrEmpty(FieldName))
            throw ctx.Error("A RawCheckbox without a signal needs a name, because the browser leaves an unnamed field out of the form.");
        List<(string Name, string? Value)>? inputAttrs = null;
        var labelCtx = ctx;
        if (ctx.Root.Attrs.Count > 0)
        {
            var remaining = ctx.Root.Attrs;
            foreach (var attr in ctx.Root.Attrs)
            {
                if (string.Equals(attr.Name, "aria-invalid", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(attr.Name, "aria-describedby", StringComparison.OrdinalIgnoreCase))
                {
                    inputAttrs ??= [];
                    inputAttrs.Add(attr);
                    remaining = remaining.Remove(attr);
                }
            }
            if (inputAttrs is not null)
                labelCtx = ctx with { Root = ctx.Root with { Attrs = remaining } };
        }

        var label = labelCtx.FastElement("label", Key, labelCtx.Layout.Fill((false, false)));
        label.Class("hw-row");
        label.Class("hw-ai-c");
        label.Open();
        var o = ctx.Out;
        o.AppendUtf8("<input type=\"checkbox\""u8);
        if (Bind is not null) o.AppendUtf8(" data-bind:"u8).Append(Bind.AttrSuffix);
        else
        {
            Html.AppendAttr(o.AppendUtf8(" name=\""u8), FieldName!).AppendUtf8("\" value=\""u8);
            Html.AppendAttr(o, Value).Append('"');
            if (Checked) o.AppendUtf8(" checked"u8);
        }
        if (inputAttrs is not null)
        {
            foreach (var (name, value) in inputAttrs)
            {
                o.Append(' ').Append(name);
                if (value is not null) Html.AppendAttr(o.AppendUtf8("=\""u8), value).Append('"');
            }
        }
        o.Append('>');
        Label.Render(ctx.Child(LayoutContext.Intern(ParentKind.FlexRow, ctx.Layout.BoundedWidth, ctx.Layout.BoundedHeight, tightWidth: false, tightHeight: false)));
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
        var el = ctx.FastElement("p", Key, ctx.Layout.Fill((false, false)));
        el.Class("hw-t");
        el.Class("hw-prose");
        if (Style is { } s)
        {
            if (s.Size is { } size) el.Style("font-size", size.Css);
            else if (s.Role is { } role) el.Style("font-size", role.SizeVar);
            if (s.Weight is { } weight) el.Style("font-weight", weight.Css);
            else if (s.Role is { } role) el.Style("font-weight", role.WeightVar);
            if (s.Color is { } color) { el.Class("hw-fg"); el.Style("--hw-fg", color.Css); }
        }
        el.Open();
        foreach (var span in Spans) span.Write(ctx.Out);
        el.Close();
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
        o.AppendUtf8("<span"u8);
        WriteStyle(o, Style);
        o.Append('>');
        Html.AppendText(o, Value);
        o.AppendUtf8("</span>"u8);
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
        o.AppendUtf8("</"u8).Append(Tag).Append('>');
    }
}

internal sealed record InlineLinkSpan(string Href, IReadOnlyList<TextSpan> Children, TextStyle? Style) : TextSpan
{
    internal override void Write(HtmlBuffer o)
    {
        o.AppendUtf8("<a href=\""u8);
        Html.AppendAttr(o, Href);
        o.AppendUtf8("\" data-on:click=\""u8);
        Html.AppendAttr(o, Widgets.Navigate().Code);
        o.Append('"');
        WriteStyle(o, Style);
        o.Append('>');
        foreach (var child in Children) child.Write(o);
        o.AppendUtf8("</a>"u8);
    }
}
