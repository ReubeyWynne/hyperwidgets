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
        double spacing = 0,
        string? key = null) =>
        new Nodes.Flex(Axis.Vertical, children)
        {
            MainAxisAlignment = mainAxisAlignment,
            CrossAxisAlignment = crossAxisAlignment,
            MainAxisSize = mainAxisSize,
            Spacing = spacing,
            Key = key,
        };

    public static Widget Row(
        IReadOnlyList<Widget?> children,
        MainAxisAlignment mainAxisAlignment = MainAxisAlignment.Start,
        CrossAxisAlignment crossAxisAlignment = CrossAxisAlignment.Center,
        MainAxisSize mainAxisSize = MainAxisSize.Max,
        double spacing = 0,
        string? key = null) =>
        new Nodes.Flex(Axis.Horizontal, children)
        {
            MainAxisAlignment = mainAxisAlignment,
            CrossAxisAlignment = crossAxisAlignment,
            MainAxisSize = mainAxisSize,
            Spacing = spacing,
            Key = key,
        };

    public static Widget Expanded(Widget child, int flex = 1, string? key = null) =>
        new Nodes.Expanded(child, flex) { Key = key };

    public static Widget Spacer(int flex = 1) =>
        new Nodes.Expanded(new Nodes.Box { Label = "SizedBox" }, flex);

    public static Widget SizedBox(double? width = null, double? height = null, Widget? child = null, string? key = null) =>
        new Nodes.Box { Width = width, Height = height, Child = child, Label = "SizedBox", Key = key };

    public static Widget Padding(EdgeInsets padding, Widget child, string? key = null) =>
        new Nodes.Box { Padding = padding, Child = child, Label = "Padding", Key = key };

    public static Widget Container(
        Widget? child = null,
        double? width = null,
        double? height = null,
        EdgeInsets? padding = null,
        string? color = null,
        double? radius = null,
        string? border = null,
        string? key = null) =>
        new Nodes.Box
        {
            Child = child, Width = width, Height = height, Padding = padding,
            Color = color, Radius = radius, Border = border, Key = key,
        };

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
        double? left = null,
        double? top = null,
        double? right = null,
        double? bottom = null,
        string? key = null) =>
        new Nodes.Positioned(child) { Left = left, Top = top, Right = right, Bottom = bottom, Key = key };

    public static Widget Scroll(Widget child, Axis direction = Axis.Vertical, string? key = null) =>
        new Nodes.Scroll(child, direction) { Key = key };

    // Content

    public static Widget Text(string value, TextStyle? style = null, string? key = null) =>
        new Nodes.Text { Value = value, Style = style, Key = key };

    /// <summary>Text that Datastar keeps equal to an expression, such as a signal.</summary>
    public static Widget Text(Expr bind, TextStyle? style = null, string? key = null) =>
        new Nodes.Text { Bound = bind, Style = style, Key = key };

    public static Widget Button(string label, Expr? onPressed = null, bool subtle = false, string? key = null) =>
        new Nodes.Button(Text(label)) { OnPressed = onPressed, Subtle = subtle, Key = key };

    public static Widget Button(Widget label, Expr? onPressed = null, bool subtle = false, string? key = null) =>
        new Nodes.Button(label) { OnPressed = onPressed, Subtle = subtle, Key = key };

    public static Widget TextField(Signal<string> bind, string? placeholder = null, Expr? onSubmit = null, string? key = null) =>
        new Nodes.TextField(bind) { Placeholder = placeholder, OnSubmit = onSubmit, Key = key };

    public static Widget Checkbox(Signal<bool> bind, string label, string? key = null) =>
        new Nodes.Checkbox(bind, label) { Key = key };

    public static Widget Link(string href, Widget child, string? key = null) =>
        new Nodes.Link(href, child) { Key = key };

    // Decorators

    public static Widget On(string @event, Expr action, Widget child) => new Nodes.On(@event, action, child);

    public static Widget Show(Expr when, Widget child) => new Nodes.Show(when, child);

    public static Widget Attribute(string name, string? value, Widget child) => new Nodes.Attribute(name, value, child);

    // Client actions. Each one becomes a Datastar expression in a data-on attribute.

    public static Expr Get(string url) => new($"@get({JsString(url)})");
    public static Expr Post(string url) => new($"@post({JsString(url)})");
    public static Expr Put(string url) => new($"@put({JsString(url)})");
    public static Expr Delete(string url) => new($"@delete({JsString(url)})");

    /// <summary>A raw Datastar expression.</summary>
    public static Expr Js(string code) => new(code);

    private static string JsString(string value) =>
        "'" + value.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
}
