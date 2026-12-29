using System.Globalization;
using System.Text.RegularExpressions;

namespace Hyper;

/// <summary>
/// A CSS length value: a pixel measurement, <see cref="Infinity"/> to fill a bounded axis, or a CSS token.
/// Plain numbers convert implicitly, so <c>width: 360</c> and <c>width: Length.Infinity</c> both work.
/// </summary>
public readonly record struct Length
{
    private readonly double px;
    private readonly string? css;

    private Length(double px) => this.px = px;
    private Length(string css) => this.css = css;

    public static Length Zero => default;
    public static Length Infinity { get; } = new(double.PositiveInfinity);

    public static Length Px(double value) => new(value);

    /// <summary>A length relative to the root font size, so it scales with the browser's text size setting.</summary>
    public static Length Rem(double value) => new(Num(value) + "rem");

    /// <summary>A share of the viewport's inline size, from 0 to 100.</summary>
    public static Length Vi(double value) => new(Num(value) + "vi");

    /// <summary>A share of the nearest size container's inline size, from 0 to 100.</summary>
    public static Length Cqi(double value) => new(Num(value) + "cqi");

    /// <summary>A length relative to the element's own font size.</summary>
    public static Length Em(double value) => new(Num(value) + "em");

    /// <summary>The size that the content and its container give.</summary>
    public static Length Auto { get; } = new("auto");

    /// <summary>A pixel width that leaves 16 pixels free on each side of a narrow viewport.</summary>
    public static Length FromViewport(double pixels) => new($"min({Num(pixels)}px,calc(100vw - 32px))");

    /// <summary>At least <paramref name="atLeast"/> pixels, and more where a phone's notch or home bar needs it.</summary>
    public static Length SafeArea(string side, double atLeast) =>
        side is "top" or "right" or "bottom" or "left"
            ? new($"max({Num(atLeast)}px,env(safe-area-inset-{side}))")
            : throw new ArgumentException($"'{side}' isn't top, right, bottom or left.", nameof(side));

    public static Length Percent(double value) => new(Num(value) + "%");

    /// <summary>
    /// A fluid length that follows <paramref name="preferred"/> but stays between <paramref name="min"/> and
    /// <paramref name="max"/>, with CSS <c>clamp()</c>. Mix rem with vi in the preferred value, such as
    /// <c>Length.Rem(1.1) + Length.Vi(1.2)</c>, so that browser zoom still scales the result.
    /// </summary>
    public static Length Clamp(Length min, Length preferred, Length max) =>
        new($"clamp({min.Css},{preferred.Css},{max.Css})");

    /// <summary>The sum of two lengths, with CSS <c>calc()</c>.</summary>
    public static Length operator +(Length a, Length b) => new($"calc({Inner(a)} + {Inner(b)})");

    /// <summary>A length scaled by a factor, with CSS <c>calc()</c>.</summary>
    public static Length operator *(Length a, double factor) => new($"calc(({Inner(a)}) * {Num(factor)})");

    /// <summary>The negative of a length.</summary>
    public static Length operator -(Length a) => new($"calc(-1 * {Inner(a)})");

    /// <summary>The smaller of two lengths, with CSS <c>min()</c>.</summary>
    public static Length Min(Length a, Length b) => new($"min({a.Css},{b.Css})");

    /// <summary>A share of the viewport's height, allowing for a phone's browser bars. From 0 to 100.</summary>
    public static Length ViewportHeight(double value) => new(Num(value) + "dvh");

    /// <summary>A share of the viewport's width, from 0 to 100.</summary>
    public static Length ViewportWidth(double value) => new(Num(value) + "vw");

    internal static Length FromCss(string css) => new(css);

    internal static Length Var(string css) => new(css);

    private static string Num(double value) => value.ToString(CultureInfo.InvariantCulture);

    // A calc() inside another calc() needs no second calc keyword.
    private static string Inner(Length l) => l.Css.StartsWith("calc(", StringComparison.Ordinal) ? l.Css[4..] : l.Css;

    internal bool ExceedsPixels(Length other) =>
        css is null && other.css is null && double.IsFinite(other.px) && px > other.px;

    public bool IsZero => css is null && px == 0;
    public bool IsInfinity => css is null && double.IsInfinity(px);

    public string Css => css ?? Hyper.Css.Px(px);

    public static implicit operator Length(double px) => new(px);
    public static implicit operator Length(int px) => new(px);

    public override string ToString() => Css;
}

/// <summary>
/// A spacing value for padding and gaps. Use the theme's spacing tokens (<see cref="Xs"/> to <see cref="Xl"/>)
/// so a scoped theme can adjust density, or pass a pixel number when an exact size is needed.
/// </summary>
public readonly record struct Space
{
    private readonly double px;
    private readonly string? css;

    private Space(double px) => this.px = px;
    private Space(string css) => this.css = css;

    public static Space Zero => default;
    public static Space Xs { get; } = new("var(--hw-space-xs)");
    public static Space Sm { get; } = new("var(--hw-space-sm)");
    public static Space Md { get; } = new("var(--hw-space-md)");
    public static Space Lg { get; } = new("var(--hw-space-lg)");
    public static Space Xl { get; } = new("var(--hw-space-xl)");

    public static Space Px(double value) => new(value);

    internal static Space FromCss(string css) => new(css);

    public bool IsZero => css is null && px == 0;

    public string Css => css ?? Hyper.Css.Px(px);

    public static implicit operator Space(double px) => new(px);
    public static implicit operator Space(int px) => new(px);

    /// <summary>Takes any length, such as one in container units.</summary>
    public static implicit operator Space(Length length) => new(length.Css);

    public override string ToString() => Css;
}

/// <summary>
/// A corner radius for boxes. Use the theme's radius tokens (<see cref="Sm"/>, <see cref="Md"/>, <see cref="Lg"/>),
/// <see cref="Full"/> for pills, or pass a pixel number.
/// </summary>
public readonly record struct Radius
{
    private readonly double px;
    private readonly string? css;

    private Radius(double px) => this.px = px;
    private Radius(string css) => this.css = css;

    public static Radius None => default;
    public static Radius Sm { get; } = new("var(--hw-radius-sm)");
    public static Radius Md { get; } = new("var(--hw-radius-md)");
    public static Radius Lg { get; } = new("var(--hw-radius-lg)");
    public static Radius Full { get; } = new("9999px");

    public static Radius Px(double value) => new(value);

    internal static Radius FromCss(string css) => new(css);

    public string Css => css ?? Hyper.Css.Px(px);

    public static implicit operator Radius(double px) => new(px);
    public static implicit operator Radius(int px) => new(px);

    public static implicit operator Radius(Length length) => new(length.Css);

    public override string ToString() => Css;
}

/// <summary>A validated HTML structural element tag for layout containers.</summary>
public readonly record struct SemanticTag
{
    private readonly string? tag;

    private SemanticTag(string tag) => this.tag = tag;

    public string Tag => tag ?? "div";

    public static SemanticTag Div => default;
    public static SemanticTag Main { get; } = new("main");
    public static SemanticTag Nav { get; } = new("nav");
    public static SemanticTag Header { get; } = new("header");
    public static SemanticTag Footer { get; } = new("footer");
    public static SemanticTag Section { get; } = new("section");
    public static SemanticTag Article { get; } = new("article");
    public static SemanticTag Aside { get; } = new("aside");
    public static SemanticTag UnorderedList { get; } = new("ul");
    public static SemanticTag OrderedList { get; } = new("ol");
    public static SemanticTag ListItem { get; } = new("li");
    public static SemanticTag Form { get; } = new("form");
    public static SemanticTag Table { get; } = new("table");
    public static SemanticTag TableHead { get; } = new("thead");
    public static SemanticTag TableBody { get; } = new("tbody");
    public static SemanticTag TableFoot { get; } = new("tfoot");
    public static SemanticTag TableRow { get; } = new("tr");
    public static SemanticTag TableHeaderCell { get; } = new("th");
    public static SemanticTag TableCell { get; } = new("td");

    public override string ToString() => Tag;
}

public enum HeadingLevel { H1 = 1, H2 = 2, H3 = 3, H4 = 4, H5 = 5, H6 = 6 }

/// <summary>Whether an eligible link click fetches a patch or loads a document.</summary>
public enum LinkNavigation { Datastar, Document }

/// <summary>An HTML <c>input</c> type for <see cref="Nodes.RawInput"/>.</summary>
public readonly record struct InputType
{
    private readonly string? type;

    private InputType(string type) => this.type = type;

    public string Value => type ?? "text";

    public static InputType Text => default;
    public static InputType Email { get; } = new("email");
    public static InputType Password { get; } = new("password");
    public static InputType Search { get; } = new("search");
    public static InputType Url { get; } = new("url");
    public static InputType Tel { get; } = new("tel");
    public static InputType Number { get; } = new("number");
    public static InputType Date { get; } = new("date");
    public static InputType Time { get; } = new("time");
    public static InputType DateTimeLocal { get; } = new("datetime-local");
    public static InputType Month { get; } = new("month");
    public static InputType Week { get; } = new("week");
    public static InputType Color { get; } = new("color");
    public static InputType Range { get; } = new("range");

    public override string ToString() => Value;
}

/// <summary>One choice of a select or a radio group.</summary>
/// <param name="Value">The text that the signal holds when the choice is picked.</param>
/// <param name="Label">The text that the viewer sees.</param>
/// <param name="Disabled">Whether the viewer can't pick the choice.</param>
public sealed record ChoiceOption(string Value, string Label, bool Disabled = false);

/// <summary>How a <see cref="Nodes.Flexible"/> child uses its share of a Row or Column.</summary>
public enum FlexFit { Loose, Tight }

/// <summary>
/// A container-query width threshold for responsive layout widgets such as <see cref="Nodes.Split"/>.
/// The built-in breakpoints (<see cref="Sm"/>, <see cref="Md"/>, <see cref="Lg"/>) are always in the stylesheet.
/// Register custom breakpoints at start-up with <see cref="HyperOptions.AddBreakpoint"/>.
/// </summary>
public readonly partial record struct Breakpoint
{
    public string Name { get; }
    public int MinWidthPx { get; }
    internal bool BuiltIn { get; }

    private Breakpoint(string name, int minWidthPx, bool builtIn)
    {
        Name = name;
        MinWidthPx = minWidthPx;
        BuiltIn = builtIn;
    }

    public static Breakpoint Sm { get; } = new("sm", 480, builtIn: true);
    public static Breakpoint Md { get; } = new("md", 720, builtIn: true);
    public static Breakpoint Lg { get; } = new("lg", 1024, builtIn: true);

    public static Breakpoint Custom(string name, int minWidthPx)
    {
        if (!NamePattern().IsMatch(name))
            throw new ArgumentException($"'{name}' isn't a valid breakpoint name. Use lower-case letters, digits and hyphens.", nameof(name));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minWidthPx);
        return new(name, minWidthPx, builtIn: false);
    }

    internal string SplitClass => $"hw-split-{Name}";
    internal string CssWidth => MinWidthPx.ToString(CultureInfo.InvariantCulture) + "px";

    [GeneratedRegex("^[a-z][a-z0-9-]*$")]
    private static partial Regex NamePattern();
}
