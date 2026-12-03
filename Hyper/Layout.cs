using System.Globalization;

namespace Hyper;

public enum Axis { Horizontal, Vertical }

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
    public Axis? FlexAxis { get; init; }

    /// <summary>Whether that Row or Column has a bounded main axis, which Expanded requires.</summary>
    public bool FlexMainBounded { get; init; }

    /// <summary>The flex factor that an Expanded parent set, or 0.</summary>
    public int FlexFactor { get; init; }

    /// <summary>Whether the parent is a Stack, which Positioned requires.</summary>
    public bool InStack { get; init; }

    /// <summary>The context of the root element, which fills the browser viewport.</summary>
    public static LayoutContext Viewport { get; } = new() { TightWidth = true, TightHeight = true };

    /// <summary>
    /// Decides whether an element fills each axis. An element fills an axis when the parent forces it to,
    /// or when the element expands and the parent has a definite size on that axis.
    /// </summary>
    public (bool Width, bool Height) Fill((bool Width, bool Height) expands) =>
        (TightWidth || (expands.Width && BoundedWidth), TightHeight || (expands.Height && BoundedHeight));

    /// <summary>The context for the only child of a box that renders as a CSS flex column.</summary>
    public LayoutContext SingleChild((bool Width, bool Height) fill) => new()
    {
        Parent = ParentKind.FlexColumn,
        BoundedWidth = BoundedWidth,
        BoundedHeight = BoundedHeight,
        TightWidth = fill.Width,
        TightHeight = fill.Height,
    };
}

public readonly record struct EdgeInsets(double Left, double Top, double Right, double Bottom)
{
    public static EdgeInsets All(double value) => new(value, value, value, value);

    public static EdgeInsets Symmetric(double horizontal = 0, double vertical = 0) =>
        new(horizontal, vertical, horizontal, vertical);

    public static EdgeInsets Only(double left = 0, double top = 0, double right = 0, double bottom = 0) =>
        new(left, top, right, bottom);

    internal string Css =>
        Top == Right && Right == Bottom && Bottom == Left ? Hyper.Css.Px(Top)
        : Top == Bottom && Left == Right ? $"{Hyper.Css.Px(Top)} {Hyper.Css.Px(Right)}"
        : $"{Hyper.Css.Px(Top)} {Hyper.Css.Px(Right)} {Hyper.Css.Px(Bottom)} {Hyper.Css.Px(Left)}";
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

    private static string Part(double v) => v < 0 ? "start" : v > 0 ? "end" : "center";
}

/// <summary>
/// How a piece of text looks. The presets such as <see cref="Title"/> refer to the theme's text roles, so they
/// render as <c>var(--hw-title-size)</c>. Use <c>with</c> to change one property of a preset.
/// </summary>
public sealed record TextStyle(
    double? Size = null,
    FontWeight? Weight = null,
    Color? Color = null,
    TextDecoration? Decoration = null)
{
    /// <summary>The text role of the theme that supplies the size and weight, unless Size or Weight is set.</summary>
    internal string? Role { get; init; }

    public static TextStyle Headline { get; } = new() { Role = "headline" };
    public static TextStyle Title { get; } = new() { Role = "title" };
    public static TextStyle Body { get; } = new() { Role = "body" };
    public static TextStyle Muted { get; } = new(Color: Colors.OnSurfaceVariant);
}

/// <summary>CSS helpers and the reset stylesheet that every widget element depends on.</summary>
public static class Css
{
    private static readonly string[] PxCache = Enumerable.Range(0, 1025).Select(i => i + "px").ToArray();

    /// <summary><c>translate(xpx, ypx)</c>. In a translated lambda, it builds the same text in the browser.</summary>
    public static string Translate(double x, double y) => $"translate({Px(x)}, {Px(y)})";

    /// <summary><c>scale(factor)</c>. In a translated lambda, it builds the same text in the browser.</summary>
    public static string Scale(double factor) => $"scale({factor.ToString(System.Globalization.CultureInfo.InvariantCulture)})";

    public static string Px(double value) =>
        value >= 0 && value <= 1024 && value == Math.Floor(value)
            ? PxCache[(int)value]
            : value.ToString(CultureInfo.InvariantCulture) + "px";

    internal static string Justify(MainAxisAlignment a) => a switch
    {
        MainAxisAlignment.End => "flex-end",
        MainAxisAlignment.Center => "center",
        MainAxisAlignment.SpaceBetween => "space-between",
        MainAxisAlignment.SpaceAround => "space-around",
        MainAxisAlignment.SpaceEvenly => "space-evenly",
        _ => "flex-start",
    };

    internal static string Align(CrossAxisAlignment a) => a switch
    {
        CrossAxisAlignment.End => "flex-end",
        CrossAxisAlignment.Center => "center",
        CrossAxisAlignment.Stretch => "stretch",
        _ => "flex-start",
    };

    /// <summary>The stylesheet that every page carries: the theme's tokens, the reset and the classes of the built-in widgets.</summary>
    public static string Stylesheet => HyperConfig.Stylesheet;

    /// <summary>
    /// Every widget element gets the class <c>w</c>. The rule makes every element a flex column that does
    /// not shrink, does not stretch unless told to, and can become smaller than its content.
    /// The renderer then only ever adds a small, predictable set of properties.
    /// </summary>
    internal const string Base = """
        html,body{margin:0;height:100%}
        body{font-family:var(--hw-font-family);font-size:var(--hw-body-size);font-weight:var(--hw-body-weight);
             line-height:1.45;color:var(--hw-on-surface);background:var(--hw-surface)}
        .w{display:flex;flex-direction:column;align-items:flex-start;flex-shrink:0;min-width:0;min-height:0;
           position:relative;margin:0;padding:0;border:0 solid;font:inherit;color:inherit;
           text-decoration:none;background:none;text-align:inherit}
        .w.t{display:block}
        #app{height:100%}

        """;

    /// <summary>
    /// The default look of the built-in widgets. Every colour is a theme token. Hover, focus and disabled states
    /// live here, because inline styles can't target them.
    /// </summary>
    internal const string Components = """
        .btn{flex-direction:row;align-items:center;padding:6px 14px;border-radius:var(--hw-radius-md);
             background:var(--hw-primary);color:var(--hw-on-primary);cursor:pointer}
        .btn:hover{background:color-mix(in oklab,var(--hw-primary) 88%,var(--hw-on-surface))}
        .btn.tonal{background:var(--hw-secondary-container);color:var(--hw-on-secondary-container)}
        .btn.tonal:hover{background:color-mix(in oklab,var(--hw-secondary-container) 88%,var(--hw-on-surface))}
        .btn.outlined{background:none;color:var(--hw-primary);border:1px solid var(--hw-outline)}
        .btn.text{background:none;color:var(--hw-primary);padding:6px 8px}
        .btn.outlined:hover,.btn.text:hover{background:color-mix(in oklab,var(--hw-primary) 12%,transparent)}
        .btn:focus-visible{outline:2px solid var(--hw-primary);outline-offset:2px}
        .btn:disabled{opacity:.45;cursor:default;pointer-events:none}
        .field{padding:8px 10px;border:1px solid var(--hw-outline);border-radius:var(--hw-radius-md);
               background:var(--hw-surface-container);color:var(--hw-on-surface)}
        .field::placeholder{color:var(--hw-on-surface-variant)}
        .field:focus-visible{outline:2px solid var(--hw-primary);outline-offset:-1px}
        .check{flex-direction:row;align-items:center;gap:6px;cursor:pointer;accent-color:var(--hw-primary)}
        a.w{cursor:pointer}
        .w.hw-mode{display:none}
        :root:not([data-theme]) .w.hw-mode-system,html[data-theme=light] .w.hw-mode-light,
        html[data-theme=dark] .w.hw-mode-dark{display:block}
        .layout-error{white-space:pre-wrap;font:13px/1.5 ui-monospace,monospace;color:var(--hw-on-error);
                      background:var(--hw-error);padding:16px;border-radius:var(--hw-radius-md)}

        """;
}
