using System.Globalization;
using System.Text;

namespace Hyper;

/// <summary>A colour at a point of a gradient. <paramref name="To"/> holds the colour as far as a second point.</summary>
public readonly record struct ColorStop(Color Color, Length? At = null, Length? To = null)
{
    internal string Css => Color.Css
        + (At is { } at ? " " + at.Css : "")
        + (To is { } to ? " " + to.Css : "");
}

/// <summary>A background: a colour, a gradient, or several painted over each other.</summary>
public sealed class Paint
{
    internal string Css { get; }

    private Paint(string css) => Css = css;

    public static implicit operator Paint(Color color) => Solid(color);

    public static implicit operator Paint(ColorToken token) => Solid(token);

    public static Paint Solid(Color color) => new(color.Css);

    /// <summary>A gradient along a line. 180 degrees runs from the top to the bottom.</summary>
    public static Paint Linear(double degrees, params ColorStop[] stops) =>
        new($"linear-gradient({Num(degrees)}deg,{Join(stops)})");

    /// <summary>A linear gradient that starts again after its last stop.</summary>
    public static Paint RepeatingLinear(double degrees, params ColorStop[] stops) =>
        new($"repeating-linear-gradient({Num(degrees)}deg,{Join(stops)})");

    /// <summary>An ellipse of these two radii around a point.</summary>
    public static Paint Radial(Length radiusX, Length radiusY, Length x, Length y, params ColorStop[] stops) =>
        new($"radial-gradient({radiusX.Css} {radiusY.Css} at {x.Css} {y.Css},{Join(stops)})");

    /// <summary>Paints several backgrounds. The first one is on top.</summary>
    public static Paint Layers(params Paint[] layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (layers.Length == 0) throw new ArgumentException("Give at least one layer.", nameof(layers));
        return new(string.Join(",", layers.Select(l => l.Css)));
    }

    private static string Join(ColorStop[] stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Length < 2) throw new ArgumentException("A gradient needs two stops.", nameof(stops));
        return string.Join(",", stops.Select(s => s.Css));
    }

    private static string Num(double value) => value.ToString(CultureInfo.InvariantCulture);
}

public enum BoxDisplay { None, Block, Flex, InlineFlex, Grid }
public enum BoxPosition { Static, Relative, Absolute, Fixed }
public enum FlexDirection { Row, Column, ColumnReverse }
public enum Justify { Start, Center, SpaceBetween, End }

/// <summary>The typed visual rules of one state of a <see cref="StyleClass"/>. A rule that is null is not written.</summary>
public sealed record BoxStyle
{
    public Paint? Background { get; init; }
    public Color? Color { get; init; }
    public BorderSide? Border { get; init; }
    public BorderSide? BorderTop { get; init; }
    public BorderSide? BorderBottom { get; init; }
    public BorderSide? Outline { get; init; }
    public double? OutlineOffset { get; init; }
    public Radius? Radius { get; init; }
    public EdgeInsets? Padding { get; init; }
    public Length? Width { get; init; }
    public Length? Height { get; init; }
    public Length? MinWidth { get; init; }
    public Length? MinHeight { get; init; }
    public Length? MaxWidth { get; init; }
    public BoxShadow[]? Shadows { get; init; }

    public string? FontFamily { get; init; }
    public Length? FontSize { get; init; }
    public FontWeight? Weight { get; init; }
    public double? LineHeight { get; init; }
    public Length? LetterSpacing { get; init; }
    public bool? Uppercase { get; init; }
    public bool? Italic { get; init; }
    public bool? NoWrap { get; init; }
    public bool? Tabular { get; init; }

    public BoxDisplay? Display { get; init; }
    public FlexDirection? Direction { get; init; }
    public Justify? Justify { get; init; }
    public bool? CenterItems { get; init; }
    public Length? Gap { get; init; }
    /// <summary>Lays a grid out in this many equal columns.</summary>
    public int? Columns { get; init; }

    public BoxPosition? Position { get; init; }
    public Length? Top { get; init; }
    public Length? Right { get; init; }
    public Length? Bottom { get; init; }
    public Length? Left { get; init; }
    public int? Layer { get; init; }

    public double? Opacity { get; init; }
    public double? Scale { get; init; }
    public double? Brightness { get; init; }
    /// <summary>Blurs what is behind the box, in pixels.</summary>
    public double? BackdropBlur { get; init; }
    public bool? Clickable { get; init; }

    internal string Declarations()
    {
        var css = new StringBuilder();
        void Add(string property, string? value)
        {
            if (value is not null) css.Append(property).Append(':').Append(value).Append(';');
        }

        Add("background", Background?.Css);
        Add("color", Color?.Css);
        Add("border", Border is { } b ? b.Css : null);
        Add("border-top", BorderTop?.Css);
        Add("border-bottom", BorderBottom?.Css);
        Add("outline", Outline?.Css);
        Add("outline-offset", OutlineOffset is { } offset ? Hyper.Css.Px(offset) : null);
        Add("border-radius", Radius?.Css);
        Add("padding", Padding?.Css);
        Add("width", Width?.Css);
        Add("height", Height?.Css);
        Add("min-width", MinWidth?.Css);
        Add("min-height", MinHeight?.Css);
        Add("max-width", MaxWidth?.Css);
        Add("box-shadow", Shadows is null ? null : string.Join(",", Shadows.Select(s => s.Value)));
        Add("font-family", FontFamily is null ? null : Hyper.Css.Value(FontFamily));
        Add("font-size", FontSize?.Css);
        Add("font-weight", Weight?.Css);
        Add("line-height", LineHeight is { } line ? Num(line) : null);
        Add("letter-spacing", LetterSpacing?.Css);
        Add("text-transform", Uppercase switch { true => "uppercase", false => "none", _ => null });
        Add("font-style", Italic switch { true => "italic", false => "normal", _ => null });
        Add("white-space", NoWrap switch { true => "nowrap", false => "normal", _ => null });
        Add("font-variant-numeric", Tabular == true ? "tabular-nums" : null);
        Add("display", Display switch
        {
            BoxDisplay.None => "none",
            BoxDisplay.Block => "block",
            BoxDisplay.Flex => "flex",
            BoxDisplay.InlineFlex => "inline-flex",
            BoxDisplay.Grid => "grid",
            _ => null,
        });
        Add("flex-direction", Direction switch
        {
            FlexDirection.Row => "row",
            FlexDirection.Column => "column",
            FlexDirection.ColumnReverse => "column-reverse",
            _ => null,
        });
        Add("justify-content", Justify switch
        {
            Hyper.Justify.Start => "start",
            Hyper.Justify.Center => "center",
            Hyper.Justify.SpaceBetween => "space-between",
            Hyper.Justify.End => "end",
            _ => null,
        });
        Add("align-items", CenterItems == true ? "center" : null);
        Add("gap", Gap?.Css);
        Add("grid-template-columns", Columns is { } columns ? $"repeat({columns.ToString(CultureInfo.InvariantCulture)},minmax(0,1fr))" : null);
        Add("position", Position switch
        {
            BoxPosition.Static => "static",
            BoxPosition.Relative => "relative",
            BoxPosition.Absolute => "absolute",
            BoxPosition.Fixed => "fixed",
            _ => null,
        });
        Add("top", Top?.Css);
        Add("right", Right?.Css);
        Add("bottom", Bottom?.Css);
        Add("left", Left?.Css);
        Add("z-index", Layer?.ToString(CultureInfo.InvariantCulture));
        Add("opacity", Opacity is { } opacity ? Num(opacity) : null);
        Add("scale", Scale is { } scale ? Num(scale) : null);
        Add("filter", Brightness is { } bright ? $"brightness({Num(bright)})" : null);
        Add("backdrop-filter", BackdropBlur is { } blur ? $"blur({Hyper.Css.Px(blur)})" : null);
        Add("cursor", Clickable == true ? "pointer" : null);
        return css.ToString();
    }

    private static string Num(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// A named set of typed styles for the states that an inline style can't express. Register it with
/// <see cref="HyperOptions.AddStyles"/> and apply it with <c>Styled</c>. It overrides classes of the same element
/// in the app's own stylesheets.
/// </summary>
public sealed class StyleClass
{
    /// <summary>A narrow screen, such as a phone held upright, is at most this many pixels wide.</summary>
    public const int NarrowPixels = 760;

    public string Name { get; }
    public BoxStyle Rest { get; }
    public BoxStyle? Hover { get; init; }
    public BoxStyle? Pressed { get; init; }
    public BoxStyle? Focused { get; init; }
    public BoxStyle? Narrow { get; init; }

    /// <summary>Rules that apply while the element itself has a class, such as one that <c>ClassWhen</c> toggles.</summary>
    public (string Class, BoxStyle Style)[] When { get; init; } = [];

    /// <summary>Rules that apply inside an element with a class, such as <c>("app-muted", faded)</c>.</summary>
    public (string Ancestor, BoxStyle Style)[] Inside { get; init; } = [];

    /// <summary>As <see cref="Inside"/>, on narrow screens only.</summary>
    public (string Ancestor, BoxStyle Style)[] NarrowInside { get; init; } = [];

    public StyleClass(string name, BoxStyle rest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Hyper.Css.Ident(name) != name) throw new ArgumentException($"'{name}' isn't a CSS identifier.", nameof(name));
        ArgumentNullException.ThrowIfNull(rest);
        (Name, Rest) = (name, rest);
    }

    internal string ClassName => "hw-s-" + Name;

    internal string ToCss()
    {
        // The class is written twice, so that a rule such as ".panel button" in app CSS doesn't win.
        var self = $".{ClassName}.{ClassName}";
        var css = new StringBuilder();
        static void Rule(StringBuilder to, string selector, BoxStyle? style)
        {
            if (style?.Declarations() is { Length: > 0 } declarations)
                to.Append(selector).Append('{').Append(declarations).Append('}');
        }

        Rule(css, self, Rest);
        Rule(css, self + ":hover", Hover);
        Rule(css, self + ":focus-visible", Focused);
        Rule(css, self + ":active", Pressed);
        foreach (var (name, style) in When)
            Rule(css, $"{self}.{Hyper.Css.Ident(name)}", style);
        foreach (var (ancestor, style) in Inside)
            Rule(css, $".{Hyper.Css.Ident(ancestor)} {self}", style);

        var narrow = new StringBuilder();
        Rule(narrow, self, Narrow);
        foreach (var (ancestor, style) in NarrowInside)
            Rule(narrow, $".{Hyper.Css.Ident(ancestor)} {self}", style);
        if (narrow.Length > 0)
            css.Append("@media (max-width:").Append(NarrowPixels).Append("px){").Append(narrow).Append('}');
        return css.ToString();
    }
}

public static class StyleClassExtensions
{
    public static Widget Styled(this Widget child, params StyleClass[] styles)
    {
        ArgumentNullException.ThrowIfNull(styles);
        return child.Class(string.Join(' ', styles.Select(s => s.ClassName)));
    }
}
