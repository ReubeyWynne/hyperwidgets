namespace Hyper;

/// <summary>
/// Factory methods for every built-in widget. With <c>using static Hyper.Widgets;</c> a widget tree reads
/// like Flutter: no <c>new</c>, named arguments, and defaults that match Flutter's defaults.
/// The records in <see cref="Nodes"/> stay plain data, and the factories own the defaults and overloads.
/// </summary>
public static class Widgets
{
    // Layout

    public static Widget Column(
        IReadOnlyList<Widget?> children,
        MainAxisAlignment mainAxisAlignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Center,
        MainAxisSize mainAxisSize = MainAxisSize.Max,
        Space spacing = default,
        SemanticTag tag = default,
        string? key = null) =>
        new Nodes.Flex(Axis.Vertical, children)
        {
            MainAxisAlignment = mainAxisAlignment,
            CrossAxisAlignment = crossAxisAlignment,
            MainAxisSize = mainAxisSize,
            Spacing = spacing,
            Tag = tag,
            Key = key,
        };

    public static Widget Row(
        IReadOnlyList<Widget?> children,
        MainAxisAlignment mainAxisAlignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Center,
        MainAxisSize mainAxisSize = MainAxisSize.Max,
        Space spacing = default,
        SemanticTag tag = default,
        string? key = null) =>
        new Nodes.Flex(Axis.Horizontal, children)
        {
            MainAxisAlignment = mainAxisAlignment,
            CrossAxisAlignment = crossAxisAlignment,
            MainAxisSize = mainAxisSize,
            Spacing = spacing,
            Tag = tag,
            Key = key,
        };

    public static Widget Expanded(Widget child, int flex = 1, string? key = null) =>
        new Nodes.Expanded(child, flex) { Key = key };

    public static Widget Flexible(Widget child, int flex = 1, FlexFit fit = FlexFit.Loose, string? key = null) =>
        new Nodes.Flexible(child, flex, fit) { Key = key };

    public static Widget Spacer(int flex = 1) =>
        new Nodes.Expanded(new Nodes.Box { Label = "SizedBox" }, flex);

    public static Widget SizedBox(Length? width = null, Length? height = null, Widget? child = null, string? key = null) =>
        new Nodes.Box { Width = width, Height = height, Child = child, Label = "SizedBox", Key = key };

    public static Widget Padding(EdgeInsets padding, Widget child, string? key = null) =>
        new Nodes.Box { Padding = padding, Child = child, Label = "Padding", Key = key };

    public static Widget Container(
        Widget? child = null,
        Length? width = null,
        Length? height = null,
        EdgeInsets? padding = null,
        Color? color = null,
        Radius? radius = null,
        BorderSide? border = null,
        SemanticTag tag = default,
        string? key = null) =>
        new Nodes.Box
        {
            Child = child, Width = width, Height = height, Padding = padding,
            Color = color, Radius = radius, Border = border, Tag = tag, Key = key,
        };

    public static Widget ConstrainedBox(
        Widget? child = null,
        Length? minWidth = null,
        Length? maxWidth = null,
        Length? minHeight = null,
        Length? maxHeight = null,
        string? key = null) =>
        new Nodes.ConstrainedBox(child)
        {
            MinWidth = minWidth, MaxWidth = maxWidth, MinHeight = minHeight, MaxHeight = maxHeight, Key = key,
        };

    public static Widget Wrap(
        IReadOnlyList<Widget?> children,
        Space spacing = default,
        Space runSpacing = default,
        MainAxisAlignment alignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Start,
        string? key = null) =>
        new Nodes.Wrap(children)
        {
            Spacing = spacing, RunSpacing = runSpacing, Alignment = alignment, CrossAxisAlignment = crossAxisAlignment, Key = key,
        };

    public static Widget AutoGrid(
        Length minChildWidth,
        IReadOnlyList<Widget?> children,
        Space spacing = default,
        Space runSpacing = default,
        string? key = null) =>
        new Nodes.AutoGrid(minChildWidth, children) { Spacing = spacing, RunSpacing = runSpacing, Key = key };

    public static Widget Split(
        Breakpoint breakpoint,
        Widget primary,
        Widget secondary,
        Length secondaryWidth,
        Space spacing = default,
        string? key = null) =>
        new Nodes.Split(breakpoint, primary, secondary, secondaryWidth) { Spacing = spacing, Key = key };

    public static Widget Center(Widget child, string? key = null) =>
        new Nodes.Align(child, Alignment.Center) { Key = key };

    public static Widget Align(Alignment alignment, Widget child, string? key = null) =>
        new Nodes.Align(child, alignment) { Key = key };

    public static Widget Stack(
        IReadOnlyList<Widget?> children,
        Alignment? alignment = null,
        StackFit fit = StackFit.Loose,
        string? key = null) =>
        new Nodes.Stack(children) { Alignment = alignment ?? Alignment.TopLeft, Fit = fit, Key = key };

    public static Widget Positioned(
        Widget child,
        Length? left = null,
        Length? top = null,
        Length? right = null,
        Length? bottom = null,
        string? key = null) =>
        new Nodes.Positioned(child) { Left = left, Top = top, Right = right, Bottom = bottom, Key = key };

    public static Widget Scroll(Widget child, Axis direction = Axis.Vertical, string? key = null) =>
        new Nodes.Scroll(child, direction) { Key = key };

    // Semantic landmarks

    public static Widget Main(Widget child, EdgeInsets? padding = null, Color? color = null, string? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Main, key: key);

    public static Widget Nav(Widget child, EdgeInsets? padding = null, Color? color = null, string? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Nav, key: key);

    public static Widget Header(Widget child, EdgeInsets? padding = null, Color? color = null, string? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Header, key: key);

    public static Widget Footer(Widget child, EdgeInsets? padding = null, Color? color = null, string? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Footer, key: key);

    public static Widget Section(Widget child, EdgeInsets? padding = null, Color? color = null, string? key = null) =>
        Container(child: child, padding: padding, color: color, tag: SemanticTag.Section, key: key);

    // Content & unstyled primitives

    public static Widget Text(string value, TextStyle? style = null, string? key = null) =>
        new Nodes.Text { Value = value, Style = style, Key = key };

    /// <summary>Text that Datastar keeps equal to an expression, such as a signal.</summary>
    public static Widget Text(Expr bind, TextStyle? style = null, string? key = null) =>
        new Nodes.Text { Bound = bind, Style = style, Key = key };

    /// <summary>Text that Datastar keeps equal to a translated lambda.</summary>
    public static Widget Text([ClientLambda] Func<string> bind, TextStyle? style = null, string? key = null) =>
        throw ClientCode.NotTranslated();

    public static Widget Heading(HeadingLevel level, string value, TextStyle? style = null, string? key = null) =>
        new Nodes.Text { Value = value, Style = style, Heading = level, Key = key };

    public static Widget RichText(IReadOnlyList<Nodes.TextSpan> spans, TextStyle? style = null, string? key = null) =>
        new Nodes.RichText(spans) { Style = style, Key = key };

    public static Nodes.TextSpan Span(string value, TextStyle? style = null) => new Nodes.PlainSpan(value, style);
    public static Nodes.TextSpan Strong(string value, TextStyle? style = null) => new Nodes.TaggedSpan("strong", [Span(value)], style);
    public static Nodes.TextSpan Em(string value, TextStyle? style = null) => new Nodes.TaggedSpan("em", [Span(value)], style);
    public static Nodes.TextSpan Code(string value, TextStyle? style = null) => new Nodes.TaggedSpan("code", [Span(value)], style);
    public static Nodes.TextSpan InlineLink(string href, string label, TextStyle? style = null) => new Nodes.InlineLinkSpan(href, [Span(label)], style);

    public static Widget RawButton(Widget child, Expr? onPressed = null, string? key = null) =>
        new Nodes.RawButton(child) { OnPressed = onPressed, Key = key };

    public static Widget RawButton(Widget child, [ClientLambda] Action onPressed, string? key = null) =>
        throw ClientCode.NotTranslated();

    public static Widget RawInput(
        Signal<string> bind,
        InputType type = default,
        string? placeholder = null,
        string? name = null,
        string? autocomplete = null,
        Expr? onSubmit = null,
        string? key = null) =>
        new Nodes.RawInput(bind)
        {
            Type = type, Placeholder = placeholder, FieldName = name, Autocomplete = autocomplete, OnSubmit = onSubmit, Key = key,
        };

    public static Widget RawCheckbox(Signal<bool> bind, Widget label, string? key = null) =>
        new Nodes.RawCheckbox(bind, label) { Key = key };

    /// <summary>A button that runs a translated lambda.</summary>
    public static Widget Button(string label, [ClientLambda] Action onPressed, ButtonVariant variant = ButtonVariant.Filled, string? key = null) =>
        throw ClientCode.NotTranslated();

    public static Widget Button(string label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Filled, string? key = null) =>
        new Nodes.Button(Text(label)) { OnPressed = onPressed, Variant = variant, Key = key };

    public static Widget Button(Widget label, Expr? onPressed = null, ButtonVariant variant = ButtonVariant.Filled, string? key = null) =>
        new Nodes.Button(label) { OnPressed = onPressed, Variant = variant, Key = key };

    [Obsolete("Use variant: ButtonVariant.Tonal.")]
    public static Widget Button(string label, Expr? onPressed, bool subtle, string? key = null) =>
        Button(label, onPressed, subtle ? ButtonVariant.Tonal : ButtonVariant.Filled, key);

    /// <summary>
    /// A button that cycles the page between the system mode, light and dark. It works in the browser alone:
    /// it changes an attribute on the html element and stores the choice in a cookie for the next page load.
    /// The label comes from CSS, so the HTML is the same for every user and every mode.
    /// </summary>
    public static Widget ThemeToggle(ButtonVariant variant = ButtonVariant.Text, string? key = null) =>
        Attribute("title", "Switch between the system, light and dark themes",
            Button(
                Row(mainAxisSize: MainAxisSize.Min, children: [
                    Class("hw-mode hw-mode-system", Text("Theme: System")),
                    Class("hw-mode hw-mode-light", Text("Theme: Light")),
                    Class("hw-mode hw-mode-dark", Text("Theme: Dark")),
                ]),
                onPressed: Js("hyperTheme.cycle()"),
                variant: variant,
                key: key));

    public static Widget TextField(Signal<string> bind, string? placeholder = null, Expr? onSubmit = null, string? key = null) =>
        new Nodes.TextField(bind) { Placeholder = placeholder, OnSubmit = onSubmit, Key = key };

    public static Widget Checkbox(Signal<bool> bind, string label, string? key = null) =>
        new Nodes.Checkbox(bind, label) { Key = key };

    public static Widget Link(string href, Widget child, string? key = null) =>
        new Nodes.Link(href, child) { Key = key };

    /// <summary>An inline SVG drawing of a fixed size. Patch it as a whole by its key.</summary>
    public static Widget Svg(double width, double height, IReadOnlyList<SvgNode> children, string? viewBox = null, string? key = null) =>
        new Nodes.Svg(width, height, children) { ViewBox = viewBox, Key = key };

    // Streaming

    /// <summary>
    /// A section that loads after the rest of the page. The page shows <paramref name="placeholder"/> at once, and the
    /// content replaces it when <paramref name="load"/> finishes. On a full page load, the browser gets the rest of the page
    /// first and each section as soon as it is ready. The placeholder and the content must fill the same axes.
    /// </summary>
    public static Widget Deferred(string key, Func<CancellationToken, Task<Widget>> load, Widget placeholder, Func<Exception, Widget>? onError = null) =>
        new Nodes.Deferred(load, placeholder) { Key = key, OnError = onError };

    /// <summary>A deferred section that loads data and then builds its content from the data.</summary>
    public static Widget Deferred<T>(string key, Func<CancellationToken, Task<T>> load, Func<T, Widget> build, Widget placeholder, Func<Exception, Widget>? onError = null) =>
        new Nodes.Deferred(async ct => build(await load(ct).ConfigureAwait(false)), placeholder) { Key = key, OnError = onError };

    // Decorators

    public static Widget On(string @event, Expr action, Widget child) => new Nodes.On(@event, action, child);

    public static Widget Show(Expr when, Widget child) => new Nodes.Show(when, child);

    public static Widget Attribute(string name, string? value, Widget child) => new Nodes.Attribute(name, value, child);

    /// <summary>Adds one or more space-separated CSS classes to the child's element.</summary>
    public static Widget Class(string names, Widget child) => new Nodes.ClassName(names, child);

    // Theming

    /// <summary>Renders the child and everything inside it in one mode, whatever mode the page is in.</summary>
    public static Widget Theme(Brightness brightness, Widget child, string? key = null) =>
        new Nodes.Theme(child) { Brightness = brightness, Key = key };

    /// <summary>Applies a scoped theme to the child. Register the theme with <see cref="HyperOptions.AddTheme"/> first.</summary>
    public static Widget Theme(ThemeData data, Widget child, Brightness? brightness = null, string? key = null) =>
        new Nodes.Theme(child) { Data = data, Brightness = brightness, Key = key };

    // Client actions. Each one becomes a Datastar expression in a data-on attribute.

    // The URL goes in as a JSON literal, so a quote, a line break, @, $ or a backtick in it stays inside the string.
    public static Expr Get(string url) => new($"@get({ClientJson.String(url)})");
    public static Expr Post(string url) => new($"@post({ClientJson.String(url)})");
    public static Expr Put(string url) => new($"@put({ClientJson.String(url)})");
    public static Expr Delete(string url) => new($"@delete({ClientJson.String(url)})");

    /// <summary>
    /// A link click that fetches the page as a patch. A click with a modifier key or another button keeps the
    /// browser's own behaviour, such as opening the link in a new tab.
    /// </summary>
    internal static Expr Navigate(string href) =>
        new("if (evt.button === 0 && !evt.metaKey && !evt.ctrlKey && !evt.shiftKey && !evt.altKey) " +
            $"{{ evt.preventDefault(); {Get(href).Code} }}");

    /// <summary>A raw Datastar expression. Prefer a lambda, which the generator translates and checks.</summary>
    public static Expr Js(string code) => new(code);

    /// <summary>A translated action, for any parameter that takes an <see cref="Expr"/>.</summary>
    public static Expr Js([ClientLambda] Action action) => throw ClientCode.NotTranslated();

    /// <summary>A translated value, for any parameter that takes an <see cref="Expr"/>.</summary>
    public static Expr Js<T>([ClientLambda] Func<T> value) => throw ClientCode.NotTranslated();

    /// <summary>The identity overload that a translated <c>Js(() =&gt; ...)</c> call uses.</summary>
    public static Expr Js(Expr translated) => translated;
}
