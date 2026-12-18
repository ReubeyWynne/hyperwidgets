using System.Buffers;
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
    internal Axis? FlexAxis { get; init; }

    /// <summary>Whether that Row or Column has a bounded main axis, which Expanded requires.</summary>
    internal bool FlexMainBounded { get; init; }

    /// <summary>The flex factor that an Expanded or Flexible parent set, or 0.</summary>
    internal int FlexFactor { get; init; }

    /// <summary>Whether the flex child must fill its share tightly (Expanded) or may shrink to fit (Flexible).</summary>
    internal FlexFit FlexFit { get; init; } = FlexFit.Tight;

    /// <summary>Whether the parent is a Stack, which Positioned requires.</summary>
    internal bool InStack { get; init; }

    /// <summary>
    /// The context in which a patch renders a widget on its own: a block in a column with a definite width and an open
    /// height. A widget whose element doesn't depend on its parent renders the same here as inside the page.
    /// </summary>
    internal static LayoutContext Patch { get; } = new() { FlexAxis = Axis.Vertical, BoundedHeight = false };

    /// <summary>The context of the root element, which fills the browser viewport.</summary>
    internal static LayoutContext Viewport { get; } = new() { TightWidth = true, TightHeight = true };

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
    internal const string Properties = """
        @property --hw-bg{syntax:"<color>";inherits:false;initial-value:transparent}
        @property --hw-fg{syntax:"*";inherits:false}
        @property --hw-bd{syntax:"*";inherits:false}
        @property --hw-rad{syntax:"*";inherits:false}
        @property --hw-side{syntax:"*";inherits:false}

        """;

    /// <summary>
    /// Every widget element gets the class <c>w</c>. The rule makes every element a flex column that does
    /// not shrink, does not stretch unless told to, and can become smaller than its content.
    /// A closed dialog or popover stays hidden, because <c>.w</c> would otherwise override the browser's own rule.
    /// </summary>
    internal const string Reset = """
        *,*::before,*::after{box-sizing:border-box}
        html,body{margin:0;height:100%}
        body{font-family:var(--hw-font-family);font-size:var(--hw-body-size);font-weight:var(--hw-body-weight);
             line-height:1.45;color:var(--hw-ink);background:var(--hw-canvas)}
        .w{display:flex;flex-direction:column;align-items:flex-start;flex-shrink:0;min-width:0;min-height:0;
           position:relative;margin:0;padding:0;border:0 solid;font:inherit;color:inherit;
           text-decoration:none;background:none;text-align:inherit}
        dialog.w:not([open]),.w[popover]:not(:popover-open){display:none}
        dialog.w,.w[popover]{position:fixed;inset:0;margin:auto;color:var(--hw-ink);background:var(--hw-canvas)}
        dialog.w:modal{overscroll-behavior:contain}
        dialog.w::backdrop{overflow:hidden;overscroll-behavior:contain}
        #app{height:100%}
        @media (prefers-reduced-motion:reduce){::view-transition-group(*),::view-transition-old(*),::view-transition-new(*){animation:none!important}}

        """;

    /// <summary>
    /// Short utility classes for structural layout and CSS-variable bridges. Living in <c>@layer hw.layout</c> lets
    /// component classes and app stylesheets override visual properties cleanly without <c>!important</c>.
    /// </summary>
    internal const string Layout = """
        .hw-t{display:block}
        .hw-placeholder{background:color-mix(in srgb,currentColor 14%,transparent);border-radius:.25rem}
        .hw-placeholder-text{overflow-wrap:anywhere;user-select:none;position:relative}
        .hw-placeholder-text::before{content:"";position:absolute;inset:0;background:repeating-linear-gradient(transparent 0 .2lh,color-mix(in srgb,currentColor 14%,transparent) .2lh .8lh,transparent .8lh 1lh)}
        .hw-in{display:inline}
        .hw-row{flex-direction:row}
        .hw-wrap{flex-wrap:wrap}
        @supports (flex-wrap:balance){.hw-balance{flex-wrap:balance}}
        @supports (row-rule:1px solid red){.hw-hairlines{row-rule:1px solid var(--hw-rule,color-mix(in oklab,currentColor 18%,transparent));column-rule:1px solid var(--hw-rule,color-mix(in oklab,currentColor 18%,transparent))}}
        .hw-f1{flex:1 1 0}
        .hw-fa{flex:0 1 auto}
        .w:not(.hw-row,.hw-grid)>.hw-fw{align-self:stretch}
        .w:not(.hw-row,.hw-grid)>.hw-fh{flex:1 1 0}
        .hw-row>.hw-fw{flex:1 1 0}
        .hw-row>.hw-fh{align-self:stretch}
        .hw-grid>.hw-fw{justify-self:stretch}
        .hw-grid>.hw-fh{align-self:stretch}
        .hw-ai-e{align-items:flex-end}
        .hw-ai-c{align-items:center}
        .hw-ai-st{align-items:stretch}
        .hw-jc-e{justify-content:flex-end}
        .hw-jc-c{justify-content:center}
        .hw-jc-sb{justify-content:space-between}
        .hw-jc-sa{justify-content:space-around}
        .hw-jc-se{justify-content:space-evenly}
        .hw-grid{display:grid}
        .hw-stack>:not(.hw-abs){grid-area:1/1}
        .hw-pi-tl{place-items:start start}
        .hw-pi-tc{place-items:start center}
        .hw-pi-tr{place-items:start end}
        .hw-pi-cl{place-items:center start}
        .hw-pi-c{place-items:center}
        .hw-pi-cr{place-items:center end}
        .hw-pi-bl{place-items:end start}
        .hw-pi-bc{place-items:end center}
        .hw-pi-br{place-items:end end}
        .hw-sy{overflow-y:auto}
        .hw-sx{overflow-x:auto}
        @supports named-feature(single-axis-scroll-container){.hw-sy{overflow:clip auto}.hw-sx{overflow:auto clip}}
        .hw-abs{position:absolute}
        @media (prefers-reduced-motion:no-preference){.hw-motion{transition:var(--hw-motion)}}
        .hw-scene{position:relative;grid-template-columns:minmax(0,1fr);width:100%}
        .hw-scene>.hw-scene-art{display:block;width:100%;height:auto}
        .hw-bg{background:var(--hw-bg)}
        .hw-fg{color:var(--hw-fg)}
        .hw-bd{border:var(--hw-bd)}
        .hw-rad{border-radius:var(--hw-rad)}
        .hw-cq{container-type:inline-size}
        .hw-split{display:grid;grid-template-columns:minmax(0,1fr);align-items:stretch}
        .hw-split-fill{grid-template-rows:minmax(240px,1fr) auto;overflow-y:auto}
        @container (min-width:480px){.hw-split-sm{grid-template-columns:minmax(0,1fr) var(--hw-side)}.hw-split-sm.hw-split-fill{grid-template-rows:minmax(0,1fr);overflow-y:visible}}
        @container (min-width:720px){.hw-split-md{grid-template-columns:minmax(0,1fr) var(--hw-side)}.hw-split-md.hw-split-fill{grid-template-rows:minmax(0,1fr);overflow-y:visible}}
        @container (min-width:1024px){.hw-split-lg{grid-template-columns:minmax(0,1fr) var(--hw-side)}.hw-split-lg.hw-split-fill{grid-template-rows:minmax(0,1fr);overflow-y:visible}}

        """;

    /// <summary>
    /// The few states that the unstyled primitives need: a pointer cursor, a focus ring and a disabled look.
    /// A kit adds its own look in the same layer.
    /// </summary>
    internal const string Components = """
        button.w{cursor:pointer}
        button.w:focus-visible,a.w:focus-visible{outline:2px solid var(--hw-focus);outline-offset:2px}
        button.w:disabled{opacity:.45;cursor:default;pointer-events:none}
        a.w{cursor:pointer}
        .hw-prose{text-wrap:pretty}
        .hw-prose a{color:inherit;text-decoration:underline;cursor:pointer}
        .hw-prose code{font-family:ui-monospace,monospace;font-size:.9em}
        .w.hw-mode{display:none}
        :root:not([data-theme]) .w.hw-mode-system,html[data-theme=light] .w.hw-mode-light,
        html[data-theme=dark] .w.hw-mode-dark{display:block}
        .layout-error{white-space:pre-wrap;font:13px/1.5 ui-monospace,monospace;color:light-dark(#7f1d1d,#fecaca);
                      background:light-dark(#fee2e2,#450a0a);padding:16px;border:1px solid currentcolor}

        """;
}
