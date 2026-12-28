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

    /// <summary>A picture repeated in tiles of this size, such as a drawing in a <c>data:</c> address.</summary>
    public static Paint Image(string url, Length tileWidth, Length tileHeight)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        if (url.AsSpan().IndexOfAny("\"\\\n\r<") >= 0)
            throw new ArgumentException("Encode quotes, backslashes, line breaks and '<' in the address.", nameof(url));
        return new($"url(\"{url}\") 0 0 / {tileWidth.Css} {tileHeight.Css} repeat");
    }

    /// <summary>A picture that a theme supplies through an image token, repeated in tiles of this size.</summary>
    public static Paint Image(ImageToken token, Length tileWidth, Length tileHeight)
    {
        ArgumentNullException.ThrowIfNull(token);
        return new($"{token.Var} 0 0 / {tileWidth.Css} {tileHeight.Css} repeat");
    }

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
/// <summary>The reference box for SVG transforms.</summary>
public enum TransformBox { ViewBox, FillBox, StrokeBox }
/// <summary>Named transform origins.</summary>
public enum OriginPoint { Center, CenterTop, CenterBottom, LeftCenter, RightCenter, LeftTop, RightTop, LeftBottom, RightBottom }
public enum FlexDirection { Row, Column, ColumnReverse }
public enum Justify { Start, Center, SpaceBetween, End }
public enum BoxOverflow { Visible, Hidden }

/// <summary>The mouse pointer over a box.</summary>
public enum BoxCursor { Pointer, Grab, Grabbing }

/// <summary>Which touch gestures the browser keeps for itself. <see cref="None"/> hands them all to the page's own code.</summary>
public enum BoxTouch { None, PanY }

/// <summary>Elements inside a styled box that the app doesn't build one by one, such as the buttons in a panel.</summary>
public enum Part { Children, Buttons, FocusedButtons, PressedButtons, ButtonDrawings, Drawings, Links }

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
    public Length? MaxHeight { get; init; }
    public EdgeInsets? Margin { get; init; }
    /// <summary>Width divided by height.</summary>
    public double? AspectRatio { get; init; }
    public BoxOverflow? Overflow { get; init; }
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
    public bool? CentreText { get; init; }
    /// <summary>True takes the free room of a flex parent. False keeps the box at its own size.</summary>
    public bool? Grow { get; init; }
    /// <summary>Cuts text that doesn't fit and ends it with an ellipsis. Turn <see cref="NoWrap"/> on for one line.</summary>
    public bool? Ellipsis { get; init; }
    /// <summary>Shows at most this many lines of text, and ends the last one with an ellipsis.</summary>
    public int? MaxLines { get; init; }

    public BoxDisplay? Display { get; init; }
    public FlexDirection? Direction { get; init; }
    public Justify? Justify { get; init; }
    public bool? CenterItems { get; init; }
    public Length? Gap { get; init; }
    /// <summary>Lays a grid out in this many equal columns.</summary>
    public int? Columns { get; init; }
    /// <summary>Puts a column of this width before the equal <see cref="Columns"/>, for a row's label.</summary>
    public Length? LabelColumn { get; init; }
    /// <summary>Puts each grid child in the middle of its cell.</summary>
    public bool? PlaceCentre { get; init; }

    public BoxPosition? Position { get; init; }
    public Length? Top { get; init; }
    public Length? Right { get; init; }
    public Length? Bottom { get; init; }
    public Length? Left { get; init; }
    public int? Layer { get; init; }

    public Number? Opacity { get; init; }
    public Number? Scale { get; init; }
    /// <summary>Nonuniform scale, taking precedence over Scale.</summary>
    public (Number X, Number Y)? ScaleXY { get; init; }
    /// <summary>Rotation in degrees.</summary>
    public Number? Rotate { get; init; }
    public TransformBox? TransformBox { get; init; }
    public OriginPoint? Origin { get; init; }
    /// <summary>Origin as two lengths, taking precedence over Origin.</summary>
    public (Length X, Length Y)? OriginXY { get; init; }
    public Number? Brightness { get; init; }
    /// <summary>Blurs what is behind the box, in pixels.</summary>
    public double? BackdropBlur { get; init; }
    public bool? Clickable { get; init; }
    /// <summary>The mouse pointer over the box. <see cref="Clickable"/> is the short form of a pointing hand.</summary>
    public BoxCursor? Cursor { get; init; }
    /// <summary>Which touch gestures the browser keeps, such as <see cref="BoxTouch.PanY"/> for a drawing that scrolls the page.</summary>
    public BoxTouch? TouchAction { get; init; }
    /// <summary>False stops a drag from selecting text or shapes in the box.</summary>
    public bool? SelectText { get; init; }
    /// <summary>Lets the children size themselves from this box's width, in <c>cqi</c> units.</summary>
    public bool? SizeContainer { get; init; }
    /// <summary>False lets clicks and touches pass through to what is behind.</summary>
    public bool? HitTest { get; init; }
    /// <summary>Moves the box from where layout put it. A percentage is of the box's own size.</summary>
    public (Length X, Length Y)? Translate { get; init; }
    public Number? Saturation { get; init; }
    /// <summary>The colour inside an SVG shape.</summary>
    public Color? Fill { get; init; }
    /// <summary>The colour of an SVG shape's outline.</summary>
    public Color? Stroke { get; init; }
    /// <summary>The width of the outline, in the drawing's units.</summary>
    public double? StrokeWidth { get; init; }
    /// <summary>The colour of a gradient's <c>stop</c>.</summary>
    public Color? StopColor { get; init; }
    /// <summary>A shadow that follows the painted shape, such as the outline of an icon.</summary>
    public BoxShadow[]? Glow { get; init; }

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
        Add("max-height", MaxHeight?.Css);
        Add("margin", Margin?.Css);
        Add("aspect-ratio", AspectRatio is { } ratio ? Num(ratio) : null);
        Add("overflow", Overflow switch { BoxOverflow.Visible => "visible", BoxOverflow.Hidden => "hidden", _ => null });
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
        Add("flex", Grow switch { true => "1 1 auto", false => "none", _ => null });
        Add("text-overflow", Ellipsis switch { true => "ellipsis", false => "clip", _ => null });
        Add("text-align", CentreText == true ? "center" : null);
        Add("display", MaxLines is not null ? null : Display switch
        {
            BoxDisplay.None => "none",
            BoxDisplay.Block => "block",
            BoxDisplay.Flex => "flex",
            BoxDisplay.InlineFlex => "inline-flex",
            BoxDisplay.Grid => "grid",
            _ => null,
        });
        if (MaxLines is { } lines)
            css.Append("display:-webkit-box;-webkit-box-orient:vertical;overflow:hidden;-webkit-line-clamp:")
                .Append(lines.ToString(CultureInfo.InvariantCulture)).Append(';');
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
        Add("align-items", CenterItems switch { true => "center", false => "flex-start", _ => null });
        Add("gap", Gap?.Css);
        Add("grid-template-columns", Columns is { } columns
            ? (LabelColumn is { } label ? label.Css + " " : "") + $"repeat({columns.ToString(CultureInfo.InvariantCulture)},minmax(0,1fr))"
            : null);
        Add("place-items", PlaceCentre == true ? "center" : null);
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
        Add("opacity", Opacity is { } opacity ? opacity.Css : null);
        Add("scale", ScaleXY is { } pair ? $"{pair.X.Css} {pair.Y.Css}" : Scale is { } scale ? scale.Css : null);
        Add("rotate", Rotate is { } rotate ? rotate.Degrees : null);
        Add("transform-box", TransformBox switch { Hyper.TransformBox.ViewBox => "view-box", Hyper.TransformBox.FillBox => "fill-box", Hyper.TransformBox.StrokeBox => "stroke-box", _ => null });
        Add("transform-origin", OriginXY is { } origin ? $"{origin.X.Css} {origin.Y.Css}" : Origin switch { OriginPoint.Center => "center", OriginPoint.CenterBottom => "center bottom", OriginPoint.CenterTop => "center top", OriginPoint.LeftCenter => "left center", OriginPoint.RightCenter => "right center", OriginPoint.LeftTop => "left top", OriginPoint.RightTop => "right top", OriginPoint.LeftBottom => "left bottom", OriginPoint.RightBottom => "right bottom", _ => null });
        Add("fill", Fill?.Css);
        Add("stroke", Stroke?.Css);
        Add("stroke-width", StrokeWidth is { } thick ? Num(thick) : null);
        Add("stop-color", StopColor?.Css);
        Add("container-type", SizeContainer == true ? "inline-size" : null);
        Add("translate", Translate is { } move ? $"{move.X.Css} {move.Y.Css}" : null);
        var filter = string.Join(' ', new[]
        {
            Saturation is { } saturation ? $"saturate({saturation.Css})" : null,
            Brightness is { } bright ? $"brightness({bright.Css})" : null,
            Glow is null ? null : string.Join(' ', Glow.Select(g => g.DropShadow)),
        }.Where(f => !string.IsNullOrEmpty(f)));
        Add("filter", filter.Length > 0 ? filter : null);
        Add("pointer-events", HitTest switch { true => "auto", false => "none", _ => null });
        Add("backdrop-filter", BackdropBlur is { } blur ? $"blur({Hyper.Css.Px(blur)})" : null);
        Add("cursor", Cursor switch
        {
            BoxCursor.Pointer => "pointer",
            BoxCursor.Grab => "grab",
            BoxCursor.Grabbing => "grabbing",
            _ => Clickable == true ? "pointer" : null,
        });
        Add("touch-action", TouchAction switch { BoxTouch.None => "none", BoxTouch.PanY => "pan-y", _ => null });
        Add("user-select", SelectText switch { false => "none", true => "text", _ => null });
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
    /// <summary>A box painted under the element's content, such as a backdrop that reaches outside it.</summary>
    public BoxStyle? Before { get; init; }
    /// <summary>A box painted over the element's content, such as a vignette or a larger touch area.</summary>
    public BoxStyle? After { get; init; }
    /// <summary>Rules for a touch screen, which has no precise pointer.</summary>
    public BoxStyle? Touch { get; init; }
    /// <summary>As <see cref="After"/>, on touch screens only.</summary>
    public BoxStyle? TouchAfter { get; init; }

    /// <summary>Rules for parts inside the box. A style on a part itself overrides them.</summary>
    public (Part Part, BoxStyle Style)[] Parts { get; init; } = [];

    /// <summary>As <see cref="Parts"/>, on narrow screens only.</summary>
    public (Part Part, BoxStyle Style)[] NarrowParts { get; init; } = [];

    /// <summary>As <see cref="When"/>, on narrow screens only.</summary>
    public (string Class, BoxStyle Style)[] NarrowWhen { get; init; } = [];

    // A part is matched less strongly than a class of its own, so that a style on the part wins wherever it was declared.
    private static string Select(string owner, Part part) => part switch
    {
        Part.Children => owner + ">:where(*)",
        Part.Buttons => owner + " :where(button)",
        Part.FocusedButtons => owner + " :where(button:focus-visible)",
        Part.PressedButtons => owner + " :where(button:active)",
        Part.ButtonDrawings => owner + " :where(button svg)",
        Part.Drawings => owner + " :where(svg)",
        _ => owner + " :where(a)",
    };

    /// <summary>Rules that apply while the element itself has a class, such as one that <c>ClassWhen</c> toggles.</summary>
    public (string Class, BoxStyle Style)[] When { get; init; } = [];

    public StyleClass(string name, BoxStyle rest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Hyper.Css.Ident(name) != name) throw new ArgumentException($"'{name}' isn't a CSS identifier.", nameof(name));
        ArgumentNullException.ThrowIfNull(rest);
        (Name, Rest) = (name, rest);
    }

    /// <summary>The class that <c>Styled</c> adds. Use it in markup that Hyper doesn't build, such as an SVG drawing.</summary>
    public string ClassName => "hw-s-" + Name;

    internal string ToCss()
    {
        // The class is written twice, so that a rule such as ".panel button" in app CSS doesn't win.
        var self = $".{ClassName}.{ClassName}";
        var owner = $".{ClassName}";
        var css = new StringBuilder();
        static void Rule(StringBuilder to, string selector, BoxStyle? style)
        {
            if (style?.Declarations() is { Length: > 0 } declarations)
                to.Append(selector).Append('{').Append(declarations).Append('}');
        }

        static void Pseudo(StringBuilder to, string selector, BoxStyle? style)
        {
            if (style is not null) to.Append(selector).Append("{content:'';").Append(style.Declarations()).Append('}');
        }

        Rule(css, self, Rest);
        Pseudo(css, self + "::before", Before);
        Pseudo(css, self + "::after", After);
        Rule(css, self + ":hover", Hover);
        Rule(css, self + ":focus-visible", Focused);
        Rule(css, self + ":active", Pressed);
        foreach (var (name, style) in When)
            Rule(css, $"{self}.{Hyper.Css.Ident(name)}", style);

        foreach (var (part, style) in Parts)
            Rule(css, Select(owner, part), style);

        var touch = new StringBuilder();
        Rule(touch, self, Touch);
        Pseudo(touch, self + "::after", TouchAfter);
        if (touch.Length > 0) css.Append("@media (pointer:coarse){").Append(touch).Append('}');

        var narrow = new StringBuilder();
        Rule(narrow, self, Narrow);
        foreach (var (part, style) in NarrowParts)
            Rule(narrow, Select(owner, part), style);
        foreach (var (name, style) in NarrowWhen)
            Rule(narrow, $"{self}.{Hyper.Css.Ident(name)}", style);
        if (narrow.Length > 0)
            css.Append("@media (max-width:").Append(NarrowPixels).Append("px){").Append(narrow).Append('}');
        return css.ToString();
    }
}

public static class StyleClassExtensions
{
    /// <summary>Styles a shape inside an SVG drawing.</summary>
    public static SvgNode Styled(this SvgNode node, params StyleClass[] styles)
    {
        ArgumentNullException.ThrowIfNull(styles);
        return node.WithAttribute("class", string.Join(' ', styles.Select(s => s.ClassName)), ' ');
    }

    public static Widget Styled(this Widget child, params StyleClass[] styles)
    {
        ArgumentNullException.ThrowIfNull(styles);
        return child.Class(string.Join(' ', styles.Select(s => s.ClassName)));
    }
}
