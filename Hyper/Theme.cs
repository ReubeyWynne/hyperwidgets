using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Hyper;

/// <summary>
/// A colour as CSS text. A <see cref="ColorToken"/> converts to a colour that renders as <c>var(--name)</c>, so the
/// browser picks the light or dark value. Use <see cref="Hex"/> or <see cref="Rgb"/> for fixed colours to keep them
/// rare and easy to find.
/// </summary>
public readonly partial record struct Color
{
    private readonly string? css;

    internal Color(string css, string? on = null)
    {
        this.css = css;
        On = on;
    }

    /// <summary>The CSS value, such as <c>var(--ui-accent)</c> or <c>#0f766e</c>.</summary>
    public string Css => css ?? "transparent";

    /// <summary>The text colour that belongs on this colour, for tokens that declare one.</summary>
    internal string? On { get; }

    public static Color Rgb(int rgb)
    {
        if ((uint)rgb > 0xffffff) throw new ArgumentOutOfRangeException(nameof(rgb));
        return new($"#{rgb:x6}");
    }

    public static Color Transparent { get; } = new("transparent");

    /// <summary>The text colour of the surrounding element, CSS <c>currentcolor</c>.</summary>
    public static Color Current { get; } = new("currentcolor");

    /// <summary>A fixed colour such as <c>#0f766e</c>. It doesn't change between light and dark mode.</summary>
    public static Color Hex(string hex) =>
        HexPattern().IsMatch(hex) ? new(hex.ToLowerInvariant()) : throw new ArgumentException($"'{hex}' isn't a hex colour such as #0f766e.", nameof(hex));

    /// <summary>
    /// Mixes two colours in the browser with <c>color-mix()</c>. It works on tokens, so a tint of an accent token
    /// follows the mode.
    /// </summary>
    public static Color Mix(Color a, Color b, int percentOfA)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percentOfA);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percentOfA, 100);
        return new($"color-mix(in oklab, {a.Css} {percentOfA.ToString(CultureInfo.InvariantCulture)}%, {b.Css})");
    }

    /// <summary>
    /// The browser picks black or white, whichever contrasts more with <paramref name="background"/>, with
    /// CSS <c>contrast-color()</c>. It works on tokens, so it follows the mode and every scoped theme.
    /// </summary>
    public static Color ContrastWith(Color background) => new($"contrast-color({background.Css})");

    /// <summary>
    /// The same colour with a different opacity from 0 to 1, with the CSS <c>alpha()</c> function. The result stays
    /// in the colour space of the original colour. It works on tokens.
    /// </summary>
    public static Color WithAlpha(Color color, double alpha)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(alpha);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(alpha, 1);
        return new($"alpha(from {color.Css} / {alpha.ToString(CultureInfo.InvariantCulture)})");
    }

    public override string ToString() => Css;

    [GeneratedRegex("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex HexPattern();
}

/// <summary>
/// A named design token. A kit or an app declares each token once as a static field, a <see cref="ThemeData"/> gives
/// it values, and the stylesheet writes it as the custom property <c>--name</c>. Hyper's own tokens start with
/// <c>hw-</c>; a kit picks its own prefix, such as <c>ui-</c>.
/// </summary>
public abstract partial record Token
{
    protected Token(string name)
    {
        if (!NamePattern().IsMatch(name))
            throw new ArgumentException($"'{name}' isn't a valid token name. Use lower-case letters, digits and hyphens.", nameof(name));
        Name = name;
    }

    public string Name { get; }

    /// <summary>The custom property, such as <c>--ui-accent</c>.</summary>
    public string Property => "--" + Name;

    /// <summary>The CSS that reads the token, such as <c>var(--ui-accent)</c>.</summary>
    public string Var => $"var(--{Name})";

    [GeneratedRegex("^[a-z][a-z0-9_-]*$")]
    private static partial Regex NamePattern();
}

/// <summary>
/// A colour token. It holds a light and a dark value, and the stylesheet joins them with <c>light-dark()</c>.
/// Pass it wherever a <see cref="Color"/> goes.
/// </summary>
public sealed record ColorToken : Token
{
    public ColorToken(string name, ColorToken? on = null) : base(name) => On = on;

    /// <summary>The text colour that belongs on this colour, such as an on-primary token for a primary token.</summary>
    public ColorToken? On { get; }

    public Color Color => new(Var, On?.Var);

    public static implicit operator Color(ColorToken token) => token.Color;
}

/// <summary>A length token, such as a step of a spacing scale or a corner radius. Pass it as a length, a space or a radius.</summary>
public sealed record LengthToken(string Name) : Token(Name)
{
    public static implicit operator Length(LengthToken token) => Length.FromCss(token.Var);
    public static implicit operator Space(LengthToken token) => Space.FromCss(token.Var);
    public static implicit operator Radius(LengthToken token) => Radius.FromCss(token.Var);
}

/// <summary>A plain number, such as a scale or an opacity. Pass it as a <see cref="Number"/>.</summary>
public sealed record NumberToken(string Name) : Token(Name);

/// <summary>A length of time, such as how long a panel takes to open. Pass it as a <see cref="Duration"/>.</summary>
public sealed record DurationToken(string Name) : Token(Name);

/// <summary>A font family token.</summary>
public sealed record FontToken(string Name) : Token(Name);

/// <summary>
/// A token that holds a keyword or another CSS value, such as <c>mono</c>. Kits use keyword tokens for structural
/// choices that CSS container style queries read, for example <c>@container style(--ui-label: mono)</c>.
/// </summary>
public sealed record KeywordToken(string Name) : Token(Name);

/// <summary>
/// A token that holds a CSS image, such as a <c>url()</c> or a gradient. A theme can give it one image or a light and a
/// dark image, which the stylesheet joins with <c>light-dark()</c>. Read it with <c>Var</c> in a
/// <c>background-image</c> or a <c>mask-image</c>.
/// </summary>
public sealed record ImageToken(string Name) : Token(Name);

/// <summary>
/// A text role, such as a headline or a body text. Each one renders as a pair of custom properties,
/// <c>--name-size</c> and <c>--name-weight</c>, so that a scoped theme can resize every text of that role.
/// </summary>
public sealed record TextRole(string Name) : Token(Name)
{
    internal string SizeVar => $"var(--{Name}-size)";
    internal string WeightVar => $"var(--{Name}-weight)";
}

/// <summary>A font weight from 100 to 900.</summary>
public readonly record struct FontWeight
{
    private FontWeight(int value) => Value = value;

    public int Value { get; }

    public static FontWeight W100 { get; } = new(100);
    public static FontWeight W200 { get; } = new(200);
    public static FontWeight W300 { get; } = new(300);
    public static FontWeight W400 { get; } = new(400);
    public static FontWeight W500 { get; } = new(500);
    public static FontWeight W600 { get; } = new(600);
    public static FontWeight W700 { get; } = new(700);
    public static FontWeight W800 { get; } = new(800);
    public static FontWeight W900 { get; } = new(900);
    public static FontWeight Normal => W400;
    public static FontWeight Bold => W700;

    // A default FontWeight has no value, so it renders as normal text.
    internal string Css => (Value == 0 ? 400 : Value).ToString(CultureInfo.InvariantCulture);
}

public enum TextDecoration { None, Underline, LineThrough, Overline }

/// <summary>The size and weight that a theme gives one <see cref="TextRole"/>.</summary>
public sealed record TextValue(Length Size, FontWeight Weight);

/// <summary>A border on every side of a box.</summary>
public sealed record BorderSide(Color Color, Length Width)
{
    public BorderSide(Color color) : this(color, Length.Px(1)) { }

    internal string Css => $"{Width.Css} solid {Color.Css}";
}

public enum Brightness { Light, Dark }

/// <summary>The mode that the user picked with the <c>hyperTheme.cycle()</c> script. System follows the operating system.</summary>
public enum ThemeMode { System, Light, Dark }

/// <summary>
/// Hyper's own tokens. The reset, the spacing and radius scales and the focus ring read them, so a page renders
/// sensibly without a kit. A kit's theme gives them its own values.
/// </summary>
public static class CoreTokens
{
    /// <summary>The page background.</summary>
    public static ColorToken Canvas { get; } = new("hw-canvas");

    /// <summary>The page text.</summary>
    public static ColorToken Ink { get; } = new("hw-ink");

    /// <summary>The focus ring of buttons and links.</summary>
    public static ColorToken Focus { get; } = new("hw-focus");

    public static FontToken FontFamily { get; } = new("hw-font-family");

    /// <summary>The text role of the page body.</summary>
    public static TextRole Body { get; } = new("hw-body");

    public static LengthToken SpaceXs { get; } = new("hw-space-xs");
    public static LengthToken SpaceSm { get; } = new("hw-space-sm");
    public static LengthToken SpaceMd { get; } = new("hw-space-md");
    public static LengthToken SpaceLg { get; } = new("hw-space-lg");
    public static LengthToken SpaceXl { get; } = new("hw-space-xl");

    public static LengthToken RadiusSm { get; } = new("hw-radius-sm");
    public static LengthToken RadiusMd { get; } = new("hw-radius-md");
    public static LengthToken RadiusLg { get; } = new("hw-radius-lg");
}

/// <summary>
/// A set of token values: a light and a dark value for each colour token, and one value for every other token.
/// The stylesheet defines them once. Widgets refer to tokens by name, and the browser picks the light or dark value,
/// so the server never needs to know the mode. Build one with the <c>With</c> methods, which each return a new theme.
/// </summary>
public sealed partial record ThemeData
{
    /// <summary>The name of a scoped theme, which becomes its CSS class. The root theme needs none.</summary>
    public string? Name
    {
        get;
        init => field = value is null || NamePattern().IsMatch(value)
            ? value
            : throw new ArgumentException($"'{value}' isn't a valid theme name. Use lower-case letters, digits and hyphens.");
    }

    /// <summary>
    /// Returns a copy that is a scoped theme with this name, so a chain can continue without parentheses:
    /// <c>Drafting.Theme.Named("warm").With(Colors.Accent, "#c2410c", "#fb923c")</c>.
    /// </summary>
    public ThemeData Named(string name) => this with { Name = name };

    /// <summary>The colour tokens, each with a light and a dark value, or one value for both modes.</summary>
    public ImmutableDictionary<ColorToken, (string Light, string? Dark)> Colors { get; init; } =
        ImmutableDictionary<ColorToken, (string Light, string? Dark)>.Empty;

    /// <summary>Every other token: lengths, fonts and keywords.</summary>
    public ImmutableDictionary<Token, string> Values { get; init; } = ImmutableDictionary<Token, string>.Empty;

    /// <summary>The text roles.</summary>
    public ImmutableDictionary<TextRole, TextValue> Text { get; init; } = ImmutableDictionary<TextRole, TextValue>.Empty;

    /// <summary>Gives a colour token a light and a dark value.</summary>
    public ThemeData With(ColorToken token, string light, string dark) =>
        this with { Colors = Colors.SetItem(token, (light, dark)) };

    /// <summary>
    /// Gives a colour token one value for both modes, such as an expression that derives it from other tokens:
    /// <c>contrast-color(var(--ui-accent))</c>.
    /// </summary>
    public ThemeData With(ColorToken token, string both) =>
        this with { Colors = Colors.SetItem(token, (both, null)) };

    public ThemeData With(LengthToken token, Length value) => this with { Values = Values.SetItem(token, value.Css) };

    public ThemeData With(NumberToken token, double value) => double.IsFinite(value)
        ? this with { Values = Values.SetItem(token, value.ToString(CultureInfo.InvariantCulture)) }
        : throw new ArgumentOutOfRangeException(nameof(value));

    public ThemeData With(DurationToken token, TimeSpan value) => value >= TimeSpan.Zero
        ? this with { Values = Values.SetItem(token, value.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) + "ms") }
        : throw new ArgumentOutOfRangeException(nameof(value));

    public ThemeData With(FontToken token, string family) => this with { Values = Values.SetItem(token, family) };

    public ThemeData With(KeywordToken token, string value) => this with { Values = Values.SetItem(token, value) };

    /// <summary>Gives an image token one image for both modes.</summary>
    public ThemeData With(ImageToken token, string both) => this with { Values = Values.SetItem(token, both) };

    /// <summary>
    /// Gives an image token a light and a dark image. The browser picks one with <c>light-dark()</c>, which accepts
    /// <c>url()</c> and gradients, so the server never branches on the mode.
    /// </summary>
    public ThemeData With(ImageToken token, string light, string dark) =>
        this with { Values = Values.SetItem(token, $"light-dark({ThemeCss.Checked(light)},{ThemeCss.Checked(dark)})") };

    public ThemeData With(TextRole role, Length size, FontWeight weight) =>
        this with { Text = Text.SetItem(role, new TextValue(size, weight)) };

    /// <summary>Adds every value of another theme, which wins where both set the same token.</summary>
    public ThemeData With(ThemeData other)
    {
        var theme = other.Contracts.Aggregate(this, (current, contract) => current.Include(contract));
        return theme with
        {
            Colors = theme.Colors.SetItems(other.Colors),
            Values = theme.Values.SetItems(other.Values),
            Text = theme.Text.SetItems(other.Text),
            Recipes = theme.Recipes.SetItems(other.Recipes),
        };
    }

    /// <summary>
    /// Hyper's own default: the browser's system colours, a system font and plain spacing and radius scales.
    /// A kit replaces it with its own theme.
    /// </summary>
    public static ThemeData Default { get; } = new ThemeData()
        .With(CoreTokens.Canvas, "Canvas")
        .With(CoreTokens.Ink, "CanvasText")
        .With(CoreTokens.Focus, "#2563eb", "#93c5fd")
        .With(CoreTokens.FontFamily, "system-ui, sans-serif")
        .With(CoreTokens.Body, Length.Rem(0.9375), FontWeight.W400)
        .With(CoreTokens.SpaceXs, 4).With(CoreTokens.SpaceSm, 8).With(CoreTokens.SpaceMd, 16)
        .With(CoreTokens.SpaceLg, 24).With(CoreTokens.SpaceXl, 32)
        .With(CoreTokens.RadiusSm, 4).With(CoreTokens.RadiusMd, 8).With(CoreTokens.RadiusLg, 12);

    // A theme is a value, so two themes with the same tokens are equal. The dictionaries compare by reference
    // otherwise, which would make a rebuilt but identical theme count as a different one.
    public bool Equals(ThemeData? other) =>
        other is not null && Name == other.Name
        && Contracts.SequenceEqual(other.Contracts) && SameItems(Recipes, other.Recipes)
        && SameItems(Colors, other.Colors) && SameItems(Values, other.Values) && SameItems(Text, other.Text);

    public override int GetHashCode() => HashCode.Combine(Name, Colors.Count, Values.Count, Text.Count);

    private static bool SameItems<TKey, TValue>(ImmutableDictionary<TKey, TValue> a, ImmutableDictionary<TKey, TValue> b)
        where TKey : notnull =>
        a.Count == b.Count && a.All(e => b.TryGetValue(e.Key, out var v) && EqualityComparer<TValue>.Default.Equals(v, e.Value));

    [GeneratedRegex("^[a-z][a-z0-9-]*$")]
    private static partial Regex NamePattern();
}

/// <summary>Turns themes, layout rules, component styles and app CSS into one layered stylesheet.</summary>
internal static class ThemeCss
{
    public static string Build(
        ThemeData root,
        IReadOnlyList<ThemeData> scoped,
        IReadOnlyList<Breakpoint>? breakpoints = null,
        string? componentCss = null,
        string? appCss = null,
        bool development = false)
    {
        var sb = new StringBuilder();
        sb.Append(root.Contracts.IsEmpty ? Css.LayerOrder :
            "@layer hw.reset, hw.tokens, hw.layout, hw.base, hw.components, hw.theme, hw.variants, hw.states, hw.app, hw.accessibility;\n");
        sb.Append(Css.Properties);

        sb.Append("@layer hw.reset{\n");
        sb.Append(Css.Reset);
        sb.Append("}\n");

        sb.Append("@layer hw.tokens{\n");
        sb.Append(":root{color-scheme:light dark;");
        AppendTokens(sb, root);
        sb.Append("}\n");
        sb.Append("html[data-theme=light]{color-scheme:light}\nhtml[data-theme=dark]{color-scheme:dark}\n");

        // A scope changes tokens or the colour scheme further down the tree, but `color` was already resolved
        // at the body and is inherited as a fixed colour. Mode and legacy named themes set it again.
        sb.Append(".hw-light{color-scheme:light;color:var(--hw-ink)}\n");
        sb.Append(".hw-dark{color-scheme:dark;color:var(--hw-ink)}\n");
        foreach (var theme in scoped)
        {
            sb.Append(".hw-t-").Append(theme.Name).Append('{');
            AppendTokens(sb, theme);
            if (!theme.IsValueScope) sb.Append("color:var(--hw-ink);font-family:var(--hw-font-family)");
            sb.Append("}\n");
        }

        // Browsers before April 2026 lack contrast-color(). Fall back first to light-dark(#fff,#000), and then to
        // a CIE XYZ relative-colour luminance threshold where relative colours and sign() are supported.
        var rootContrast = ContrastTokens(root);
        var scopedContrast = scoped.Select(t => (t.Name!, Items: ContrastTokens(t))).Where(e => e.Items.Count > 0).ToList();
        if (rootContrast.Count > 0 || scopedContrast.Count > 0)
        {
            sb.Append("@supports not (color:contrast-color(red)){");
            AppendContrastFallbacks(sb, rootContrast, scopedContrast, static _ => "light-dark(#fff,#000)");
            sb.Append("}\n");

            sb.Append("@supports (not (color:contrast-color(red))) and (color:color(from red xyz x y z)) and (opacity:sign(1)){");
            AppendContrastFallbacks(sb, rootContrast, scopedContrast, ContrastXyz);
            sb.Append("}\n");
        }

        // Browsers before May 2024 don't know light-dark(). Give them explicit light and dark values, following
        // prefers-color-scheme, data-theme and .hw-light / .hw-dark scopes.
        // The block comes after the scoped themes and contrast-color fallbacks, because its rules set the same properties.
        sb.Append("@supports not (color:light-dark(#000,#fff)){:root{");
        AppendLightColours(sb, root);
        foreach (var theme in scoped)
        {
            sb.Append("}.hw-t-").Append(theme.Name).Append('{');
            AppendLightColours(sb, theme);
        }
        sb.Append("}@media (prefers-color-scheme:dark){:root:not([data-theme=light]){");
        AppendDarkColours(sb, root);
        foreach (var theme in scoped)
        {
            sb.Append("}html:not([data-theme=light]) .hw-t-").Append(theme.Name).Append('{');
            AppendDarkColours(sb, theme);
        }
        sb.Append("}}html[data-theme=dark]{");
        AppendDarkColours(sb, root);
        foreach (var theme in scoped)
        {
            sb.Append("}html[data-theme=dark] .hw-t-").Append(theme.Name).Append('{');
            AppendDarkColours(sb, theme);
        }
        sb.Append("}.hw-dark{");
        AppendDarkColours(sb, root);
        sb.Append("}.hw-light{");
        AppendLightColours(sb, root);
        sb.Append("}}\n");
        sb.Append("}\n");

        sb.Append("@layer hw.layout{\n");
        sb.Append(Css.Layout);
        sb.Append(GridLayoutModifiers.Stylesheet(new[] { Breakpoint.Sm, Breakpoint.Md, Breakpoint.Lg }
            .Concat(breakpoints ?? Array.Empty<Breakpoint>()).DistinctBy(bp => bp.Name)));
        void HideBelow(Breakpoint bp) =>
            sb.Append("@container (width < ").Append(bp.CssWidth).Append("){.hw-hide-below-")
              .Append(bp.Name).Append("{display:none!important}}\n");
        HideBelow(Breakpoint.Sm);
        HideBelow(Breakpoint.Md);
        HideBelow(Breakpoint.Lg);
        if (breakpoints is { Count: > 0 })
        {
            foreach (var bp in breakpoints)
            {
                HideBelow(bp);
                sb.Append("@container (min-width:").Append(bp.CssWidth).Append("){.")
                  .Append(bp.SplitClass).Append("{grid-template-columns:minmax(0,1fr) var(--hw-side)}.")
                  .Append(bp.SplitClass).Append(".hw-split-fill{grid-template-rows:minmax(0,1fr);overflow-y:visible}}\n");
            }
        }
        sb.Append("}\n");

        sb.Append("@layer hw.components{\n");
        sb.Append(Css.Components);
        if (!string.IsNullOrWhiteSpace(componentCss)) sb.Append(componentCss);
        sb.Append("}\n");

        if (!root.Contracts.IsEmpty)
        {
            root.ValidateContracts(scoped);
            foreach (var contract in root.OrderedContracts()) contract.AppendCss(sb, development);
            root.AppendRecipes(sb);
        }

        if (!string.IsNullOrWhiteSpace(appCss))
        {
            sb.Append("@layer hw.app{\n");
            sb.Append(appCss);
            sb.Append("}\n");
        }

        return sb.ToString();
    }

    // Tokens are written in name order, so the stylesheet, and therefore its hash, doesn't depend on the order of the With calls.
    private static void AppendTokens(StringBuilder sb, ThemeData theme)
    {
        foreach (var (token, (light, dark)) in theme.Colors.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
            Token(sb, token.Property, dark is null ? Checked(light) : $"light-dark({Checked(light)},{Checked(dark)})");
        foreach (var (token, value) in theme.Values.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
            Token(sb, token.Property, value);
        foreach (var (role, value) in theme.Text.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
        {
            Token(sb, $"--{role.Name}-size", value.Size.Css);
            Token(sb, $"--{role.Name}-weight", value.Weight.Css);
        }
    }

    private static List<(ColorToken Token, string Arg)> ContrastTokens(ThemeData theme)
    {
        var list = new List<(ColorToken, string)>();
        foreach (var (token, (light, dark)) in theme.Colors.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
            if (dark is null && TryContrastArg(light, out var arg))
                list.Add((token, arg));
        return list;
    }

    private static bool TryContrastArg(string value, out string arg)
    {
        var trimmed = value.AsSpan().Trim();
        const string prefix = "contrast-color(";
        if (trimmed.StartsWith(prefix, StringComparison.Ordinal) && trimmed.EndsWith(')'))
        {
            var depth = 0;
            for (var i = prefix.Length - 1; i < trimmed.Length; i++)
            {
                if (trimmed[i] == '(') depth++;
                else if (trimmed[i] == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        if (i == trimmed.Length - 1)
                        {
                            arg = trimmed[prefix.Length..^1].Trim().ToString();
                            return arg.Length > 0;
                        }
                        break;
                    }
                }
            }
        }
        arg = "";
        return false;
    }

    private static void AppendContrastFallbacks(
        StringBuilder sb,
        List<(ColorToken Token, string Arg)> rootContrast,
        List<(string Name, List<(ColorToken Token, string Arg)> Items)> scopedContrast,
        Func<string, string> format)
    {
        if (rootContrast.Count > 0)
        {
            sb.Append(":root{");
            foreach (var (token, arg) in rootContrast) Token(sb, token.Property, format(arg));
            sb.Append('}');
        }
        foreach (var (name, items) in scopedContrast)
        {
            sb.Append(".hw-t-").Append(name).Append('{');
            foreach (var (token, arg) in items) Token(sb, token.Property, format(arg));
            sb.Append('}');
        }
    }

    private static string ContrastXyz(string arg) =>
        $"color(from {arg} xyz calc(max(0,sign(0.17913 - y)) * 0.9505) max(0,sign(0.17913 - y)) calc(max(0,sign(0.17913 - y)) * 1.089))";

    private static void AppendLightColours(StringBuilder sb, ThemeData theme)
    {
        foreach (var (token, (light, dark)) in theme.Colors.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
            Token(sb, token.Property, dark is null && TryContrastArg(light, out _) ? "#fff" : light);
    }

    private static void AppendDarkColours(StringBuilder sb, ThemeData theme)
    {
        foreach (var (token, (light, dark)) in theme.Colors.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
            Token(sb, token.Property, dark ?? (TryContrastArg(light, out _) ? "#000" : light));
    }

    private static void Token(StringBuilder sb, string property, string value) =>
        sb.Append(property).Append(':').Append(Checked(value)).Append(';');

    /// <summary>Theme values go into a stylesheet, so they must not be able to end a rule or the style element.</summary>
    internal static string Checked(string value) =>
        value.AsSpan().IndexOfAny(";{}<>\\\n\r") < 0
            ? value
            : throw new ArgumentException($"The theme value '{value}' contains a character that isn't allowed in a CSS value.");
}
