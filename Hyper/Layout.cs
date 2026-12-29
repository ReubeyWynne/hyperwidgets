using System.Buffers;
using System.Globalization;

namespace Hyper;

public enum Axis { Horizontal, Vertical }

internal enum AxisBounds { Unbounded, Finite, Unknown }

/// <summary>The kind of CSS container that the parent element is.</summary>
public enum ParentKind { FlexColumn, FlexRow, Grid }

public enum MainAxisAlignment { Start, End, Center, SpaceBetween, SpaceAround, SpaceEvenly }

public enum CrossAxisAlignment { Start, End, Center, Stretch }

public enum MainAxisSize { Min, Max }

public enum StackFit { Loose, Expand }

/// <summary>
/// A coarse version of Flutter's BoxConstraints. Each parent creates one for its children.
/// "Bounded" means that the parent has a definite size on that axis.
/// "Tight" means that the child must fill that axis.
/// </summary>
public sealed record LayoutContext
{
    public ParentKind Parent { get; init; } = ParentKind.FlexColumn;
    public bool BoundedWidth { get; init; } = true;
    public bool BoundedHeight { get; init; } = true;
    public bool TightWidth { get; init; }
    public bool TightHeight { get; init; }

    /// <summary>The main axis of the parent when the parent is a Row or Column widget.</summary>
    internal Axis? FlexAxis { get; init; }

    /// <summary>Whether that Row or Column has a bounded main axis, which Expanded requires.</summary>
    internal AxisBounds FlexMainBounds { get; init; }
    internal bool WidthUnknown { get; init; }
    internal bool HeightUnknown { get; init; }

    internal static LayoutContext CssChildren { get; } = new()
    {
        BoundedWidth = false, BoundedHeight = false, WidthUnknown = true, HeightUnknown = true,
    };

    internal AxisBounds Bounds(Axis axis) => axis == Axis.Horizontal
        ? BoundedWidth ? AxisBounds.Finite : WidthUnknown ? AxisBounds.Unknown : AxisBounds.Unbounded
        : BoundedHeight ? AxisBounds.Finite : HeightUnknown ? AxisBounds.Unknown : AxisBounds.Unbounded;

    /// <summary>The flex factor that an Expanded or Flexible parent set, or 0.</summary>
    internal int FlexFactor { get; init; }

    /// <summary>Whether the flex child must fill its share tightly (Expanded) or may shrink to fit (Flexible).</summary>
    internal FlexFit FlexFit { get; init; } = FlexFit.Tight;

    /// <summary>Whether the parent is a Stack, which Positioned requires.</summary>
    internal bool InStack { get; init; }

    private static readonly LayoutContext?[] Interned = new LayoutContext?[2048];

    /// <summary>
    /// The context in which a patch renders a widget on its own: a block in a column with a definite width and an open
    /// height. A widget whose element doesn't depend on its parent renders the same here as inside the page.
    /// </summary>
    internal static LayoutContext Patch { get; } = Intern(ParentKind.FlexColumn, boundedWidth: true, boundedHeight: false, tightWidth: false, tightHeight: false, flexAxis: Axis.Vertical);

    /// <summary>A document root fills the width and lets its content determine the height.</summary>
    internal static LayoutContext Document { get; } = Intern(ParentKind.FlexColumn, boundedWidth: true, boundedHeight: false, tightWidth: true, tightHeight: false);

    /// <summary>A viewport root fills both axes.</summary>
    internal static LayoutContext Viewport { get; } = Intern(ParentKind.FlexColumn, boundedWidth: true, boundedHeight: true, tightWidth: true, tightHeight: true);

    internal static LayoutContext Intern(
        ParentKind parent,
        bool boundedWidth,
        bool boundedHeight,
        bool tightWidth,
        bool tightHeight,
        Axis? flexAxis = null,
        AxisBounds flexMainBounds = AxisBounds.Unbounded,
        bool inStack = false)
    {
        var axisCode = flexAxis is null ? 0 : flexAxis == Axis.Horizontal ? 1 : 2;
        var index = (int)parent
            | (boundedWidth ? 4 : 0)
            | (boundedHeight ? 8 : 0)
            | (tightWidth ? 16 : 0)
            | (tightHeight ? 32 : 0)
            | (axisCode << 6)
            | ((int)flexMainBounds << 8)
            | (inStack ? 1024 : 0);
        return Volatile.Read(ref Interned[index]) ?? CreateInterned(index, parent, boundedWidth, boundedHeight, tightWidth, tightHeight, flexAxis, flexMainBounds, inStack);
    }

    private static LayoutContext CreateInterned(
        int index,
        ParentKind parent,
        bool boundedWidth,
        bool boundedHeight,
        bool tightWidth,
        bool tightHeight,
        Axis? flexAxis,
        AxisBounds flexMainBounds,
        bool inStack)
    {
        var created = new LayoutContext
        {
            Parent = parent,
            BoundedWidth = boundedWidth,
            BoundedHeight = boundedHeight,
            TightWidth = tightWidth,
            TightHeight = tightHeight,
            FlexAxis = flexAxis,
            FlexMainBounds = flexMainBounds,
            InStack = inStack,
        };
        Volatile.Write(ref Interned[index], created);
        return created;
    }

    /// <summary>
    /// Decides whether an element fills each axis. An element fills an axis when the parent forces it to,
    /// or when the element expands and the parent has a definite size on that axis.
    /// </summary>
    public (bool Width, bool Height) Fill((bool Width, bool Height) expands) =>
        (TightWidth || (expands.Width && BoundedWidth), TightHeight || (expands.Height && BoundedHeight));

    /// <summary>The context for the only child of a box that renders as a CSS flex column.</summary>
    public LayoutContext SingleChild((bool Width, bool Height) fill) =>
        Intern(ParentKind.FlexColumn, BoundedWidth, BoundedHeight, fill.Width, fill.Height);
}

public readonly record struct EdgeInsets(Space Left, Space Top, Space Right, Space Bottom)
{
    public static EdgeInsets All(Space value) => new(value, value, value, value);

    public static EdgeInsets Symmetric(Space horizontal = default, Space vertical = default) =>
        new(horizontal, vertical, horizontal, vertical);

    public static EdgeInsets Only(Space left = default, Space top = default, Space right = default, Space bottom = default) =>
        new(left, top, right, bottom);

    internal string Css =>
        Top == Right && Right == Bottom && Bottom == Left ? Top.Css
        : Top == Bottom && Left == Right ? $"{Top.Css} {Right.Css}"
        : $"{Top.Css} {Right.Css} {Bottom.Css} {Left.Css}";
}

/// <summary>A position inside a box, where -1 is the start, 0 is the centre and 1 is the end.</summary>
public readonly record struct Alignment(double X, double Y)
{
    public static Alignment TopLeft => new(-1, -1);
    public static Alignment TopCenter => new(0, -1);
    public static Alignment TopRight => new(1, -1);
    public static Alignment CenterLeft => new(-1, 0);
    public static Alignment Center => new(0, 0);
    public static Alignment CenterRight => new(1, 0);
    public static Alignment BottomLeft => new(-1, 1);
    public static Alignment BottomCenter => new(0, 1);
    public static Alignment BottomRight => new(1, 1);

    /// <summary>The value for CSS <c>place-items</c>, which takes the vertical position first.</summary>
    internal string PlaceItems => $"{Part(Y)} {Part(X)}";

    /// <summary>The layout class for this alignment in <c>@layer hw.layout</c>.</summary>
    internal string PlaceItemsClass => (Y < 0 ? -1 : Y > 0 ? 1 : 0, X < 0 ? -1 : X > 0 ? 1 : 0) switch
    {
        (-1, -1) => "hw-pi-tl",
        (-1, 0) => "hw-pi-tc",
        (-1, 1) => "hw-pi-tr",
        (0, -1) => "hw-pi-cl",
        (0, 0) => "hw-pi-c",
        (0, 1) => "hw-pi-cr",
        (1, -1) => "hw-pi-bl",
        (1, 0) => "hw-pi-bc",
        _ => "hw-pi-br",
    };

    private static string Part(double v) => v < 0 ? "start" : v > 0 ? "end" : "center";
}

public enum TextAlign { Start, Center, End, Justify }
public enum TextOverflow { Clip, Ellipsis }

/// <summary>
/// How a piece of text looks. A style with a <see cref="Role"/> takes its size and weight from the theme's text role,
/// so it renders as <c>var(--role-size)</c>. A kit offers presets of its roles; use <c>with</c> to change one property.
/// </summary>
public sealed record TextStyle(
    Length? Size = null,
    FontWeight? Weight = null,
    Color? Color = null,
    TextDecoration? Decoration = null)
{
    /// <summary>The text role of the theme that supplies the size and weight, unless Size or Weight is set.</summary>
    public TextRole? Role { get; init; }

    /// <summary>The line height as a multiple of the font size.</summary>
    public double? LineHeight
    {
        get;
        init
        {
            if (value is { } height && (!double.IsFinite(height) || height < 0))
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
        }
    }

    /// <summary>Whether text uses tabular numerals.</summary>
    public bool Tabular { get; init; }

    /// <summary>The letter spacing.</summary>
    public Length? LetterSpacing { get; init; }

    /// <summary>Whether text stays on one line.</summary>
    public bool NoWrap { get; init; }
    public TextAlign? Align { get; init; }
    public TextOverflow? Overflow { get; init; }

    internal string? AlignmentCss => Align switch
    {
        TextAlign.Start => "start",
        TextAlign.End => "end",
        TextAlign.Center => "center",
        TextAlign.Justify => "justify",
        _ => null,
    };
}

/// <summary>CSS helpers and the layered stylesheets that built-in widgets depend on.</summary>
public static class Css
{
    private static readonly string[] PxCache = Enumerable.Range(0, 1025).Select(i => i + "px").ToArray();

    /// <summary><c>translate(xpx, ypx)</c>. In a translated lambda, it builds the same text in the browser.</summary>
    public static string Translate(double x, double y) => $"translate({Px(x)}, {Px(y)})";

    /// <summary><c>scale(factor)</c>. In a translated lambda, it builds the same text in the browser.</summary>
    public static string Scale(double factor) => $"scale({factor.ToString(CultureInfo.InvariantCulture)})";

    public static string Px(double value) =>
        value >= 0 && value <= 1024 && value == Math.Floor(value)
            ? PxCache[(int)value]
            : value.ToString(CultureInfo.InvariantCulture) + "px";

    /// <summary>
    /// Turns any text into a valid part of a CSS identifier, such as a view transition name or an anchor name.
    /// ASCII letters, digits, hyphens and underscores stay, every other ASCII character becomes a hyphen, and
    /// other characters stay, because CSS allows them in identifiers. The change is character by character, so it
    /// also works on the data in a compiled template.
    /// </summary>
    public static string Ident(string value)
    {
        if (!value.AsSpan().ContainsAnyExcept(IdentChars)) return value;
        return string.Create(value.Length, value, static (span, v) =>
        {
            for (var i = 0; i < v.Length; i++)
                span[i] = v[i] > 0x7F || IdentChars.Contains(v[i]) ? v[i] : '-';
        });
    }

    /// <summary>
    /// Makes text safe as the value of one CSS declaration in a style attribute: the characters that could end the
    /// declaration or the rule become spaces. The change is character by character, so it works in compiled templates.
    /// </summary>
    public static string Value(string value)
    {
        if (value.AsSpan().IndexOfAny(UnsafeValueChars) < 0) return value;
        return string.Create(value.Length, value, static (span, v) =>
        {
            for (var i = 0; i < v.Length; i++) span[i] = UnsafeValueChars.Contains(v[i]) ? ' ' : v[i];
        });
    }

    private static readonly SearchValues<char> IdentChars =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_");
    private static readonly SearchValues<char> UnsafeValueChars = SearchValues.Create(";{}<>\\\n\r");

    internal static string? JustifyClass(MainAxisAlignment a) => a switch
    {
        MainAxisAlignment.End => "hw-jc-e",
        MainAxisAlignment.Center => "hw-jc-c",
        MainAxisAlignment.SpaceBetween => "hw-jc-sb",
        MainAxisAlignment.SpaceAround => "hw-jc-sa",
        MainAxisAlignment.SpaceEvenly => "hw-jc-se",
        _ => null,
    };

    // .w already sets align-items: flex-start, so Start needs no extra class.
    internal static string? AlignClass(CrossAxisAlignment a) => a switch
    {
        CrossAxisAlignment.End => "hw-ai-e",
        CrossAxisAlignment.Center => "hw-ai-c",
        CrossAxisAlignment.Stretch => "hw-ai-st",
        _ => null,
    };

    internal const string LayerOrder = "@layer hw.reset, hw.tokens, hw.layout, hw.components, hw.app;\n";

    /// <summary>
    /// The bridge properties that widget arguments set inline. They don't inherit, so a child never picks up its
    /// parent's colour, and an invalid colour falls back to transparent instead of making the background invalid.
    /// <c>@property</c> rules are global, so they sit outside the layers.
    /// </summary>
    internal static readonly string Properties = EmbeddedAsset.Read("Styles.properties.css");

    /// <summary>
    /// Every widget element gets the class <c>w</c>. The rule makes every element a flex column that does
    /// not shrink, does not stretch unless told to, and can become smaller than its content.
    /// A closed dialog or popover stays hidden, because <c>.w</c> would otherwise override the browser's own rule.
    /// </summary>
    internal static readonly string Reset = EmbeddedAsset.Read("Styles.reset.css");

    /// <summary>
    /// Short utility classes for structural layout and CSS-variable bridges. Living in <c>@layer hw.layout</c> lets
    /// component classes and app stylesheets override visual properties cleanly without <c>!important</c>.
    /// </summary>
    internal static readonly string Layout = EmbeddedAsset.Read("Styles.layout.css");

    /// <summary>
    /// The few states that the unstyled primitives need: a pointer cursor, a focus ring and a disabled look.
    /// A kit adds its own look in the same layer.
    /// </summary>
    internal static readonly string Components = EmbeddedAsset.Read("Styles.components.css");
}
