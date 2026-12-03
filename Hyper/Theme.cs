using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Hyper;

/// <summary>
/// A colour as CSS text. Theme roles such as <see cref="Colors.Surface"/> render as <c>var(--hw-surface)</c>,
/// so the browser picks the light or dark value. A fixed colour must go through <see cref="Hex"/>,
/// which keeps fixed colours rare and easy to find.
/// </summary>
public readonly partial record struct Color
{
    private readonly string? css;

    internal Color(string css, string? on = null)
    {
        this.css = css;
        On = on;
    }

    /// <summary>The CSS value, such as <c>var(--hw-primary)</c> or <c>#4f46e5</c>.</summary>
    public string Css => css ?? "transparent";

    /// <summary>The text colour that belongs on this colour, for roles that have one, such as OnPrimary for Primary.</summary>
    internal string? On { get; }

    public static Color Transparent { get; } = new("transparent");

    /// <summary>A fixed colour such as <c>#4f46e5</c>. It doesn't change between light and dark mode.</summary>
    public static Color Hex(string hex) =>
        HexPattern().IsMatch(hex) ? new(hex.ToLowerInvariant()) : throw new ArgumentException($"'{hex}' isn't a hex colour such as #4f46e5.", nameof(hex));

    /// <summary>
    /// Mixes two colours in the browser with <c>color-mix()</c>. It works on theme roles, so a tint of
    /// <see cref="Colors.Primary"/> follows the mode.
    /// </summary>
    public static Color Mix(Color a, Color b, int percentOfA)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percentOfA);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percentOfA, 100);
        return new($"color-mix(in oklab, {a.Css} {percentOfA.ToString(CultureInfo.InvariantCulture)}%, {b.Css})");
    }

    public override string ToString() => Css;

    [GeneratedRegex("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex HexPattern();
}

/// <summary>The colour roles of the current theme. Each one renders as a CSS custom property.</summary>
public static class Colors
{
    public static Color Primary { get; } = Role("primary", "on-primary");
    public static Color OnPrimary { get; } = Role("on-primary");
    public static Color PrimaryContainer { get; } = Role("primary-container", "on-primary-container");
    public static Color OnPrimaryContainer { get; } = Role("on-primary-container");
    public static Color SecondaryContainer { get; } = Role("secondary-container", "on-secondary-container");
    public static Color OnSecondaryContainer { get; } = Role("on-secondary-container");
    public static Color Surface { get; } = Role("surface", "on-surface");
    public static Color OnSurface { get; } = Role("on-surface");
    public static Color OnSurfaceVariant { get; } = Role("on-surface-variant");
    public static Color SurfaceContainer { get; } = Role("surface-container", "on-surface");
    public static Color Outline { get; } = Role("outline");
    public static Color OutlineVariant { get; } = Role("outline-variant");
    public static Color InverseSurface { get; } = Role("inverse-surface", "on-inverse-surface");
    public static Color OnInverseSurface { get; } = Role("on-inverse-surface");
    public static Color Error { get; } = Role("error", "on-error");
    public static Color OnError { get; } = Role("on-error");

    private static Color Role(string name, string? on = null) =>
        new($"var(--hw-{name})", on is null ? null : $"var(--hw-{on})");
}

/// <summary>
/// A colour role that an app adds to the theme, such as success or warning. Declare it once as a static field,
/// give it values with <see cref="ThemeData.WithRole"/>, and pass it wherever a <see cref="Color"/> goes.
/// </summary>
public sealed partial record ColorRole
{
    public ColorRole(string name)
    {
        if (!NamePattern().IsMatch(name))
            throw new ArgumentException($"'{name}' isn't a valid role name. Use lower-case letters, digits and hyphens.", nameof(name));
        Name = name;
    }

    public string Name { get; }

    internal string Property => $"--hw-x-{Name}";

    public Color Color => new($"var({Property})");

    public static implicit operator Color(ColorRole role) => role.Color;

    [GeneratedRegex("^[a-z][a-z0-9-]*$")]
    private static partial Regex NamePattern();
}

/// <summary>
/// The raw colour of every role in one mode. The values are CSS colours, and only the theme's stylesheet uses them.
/// The roles follow Material 3.
/// </summary>
public sealed record ColorScheme
{
    public required string Primary { get; init; }
    public required string OnPrimary { get; init; }
    public required string PrimaryContainer { get; init; }
    public required string OnPrimaryContainer { get; init; }
    public required string SecondaryContainer { get; init; }
    public required string OnSecondaryContainer { get; init; }
    public required string Surface { get; init; }
    public required string OnSurface { get; init; }
    public required string OnSurfaceVariant { get; init; }
    public required string SurfaceContainer { get; init; }
    public required string Outline { get; init; }
    public required string OutlineVariant { get; init; }
    public required string InverseSurface { get; init; }
    public required string OnInverseSurface { get; init; }
    public required string Error { get; init; }
    public required string OnError { get; init; }

    internal IEnumerable<(string Name, string Value)> Roles()
    {
        yield return ("primary", Primary);
        yield return ("on-primary", OnPrimary);
        yield return ("primary-container", PrimaryContainer);
        yield return ("on-primary-container", OnPrimaryContainer);
        yield return ("secondary-container", SecondaryContainer);
        yield return ("on-secondary-container", OnSecondaryContainer);
        yield return ("surface", Surface);
        yield return ("on-surface", OnSurface);
        yield return ("on-surface-variant", OnSurfaceVariant);
        yield return ("surface-container", SurfaceContainer);
        yield return ("outline", Outline);
        yield return ("outline-variant", OutlineVariant);
        yield return ("inverse-surface", InverseSurface);
        yield return ("on-inverse-surface", OnInverseSurface);
        yield return ("error", Error);
        yield return ("on-error", OnError);
    }

    public static ColorScheme DefaultLight { get; } = new()
    {
        Primary = "#4f46e5",
        OnPrimary = "#ffffff",
        PrimaryContainer = "#e0e7ff",
        OnPrimaryContainer = "#312e81",
        SecondaryContainer = "#e2e8f0",
        OnSecondaryContainer = "#334155",
        Surface = "#f8fafc",
        OnSurface = "#1f2937",
        OnSurfaceVariant = "#64748b",
        SurfaceContainer = "#ffffff",
        Outline = "#cbd5e1",
        OutlineVariant = "#e2e8f0",
        InverseSurface = "#1e1b4b",
        OnInverseSurface = "#ffffff",
        Error = "#dc2626",
        OnError = "#ffffff",
    };

    public static ColorScheme DefaultDark { get; } = new()
    {
        Primary = "#a5b4fc",
        OnPrimary = "#1e1b4b",
        PrimaryContainer = "#312e81",
        OnPrimaryContainer = "#e0e7ff",
        SecondaryContainer = "#1e293b",
        OnSecondaryContainer = "#cbd5e1",
        Surface = "#0b1020",
        OnSurface = "#e2e8f0",
        OnSurfaceVariant = "#94a3b8",
        SurfaceContainer = "#161b33",
        Outline = "#475569",
        OutlineVariant = "#26304a",
        InverseSurface = "#e2e8f0",
        OnInverseSurface = "#0f172a",
        Error = "#f87171",
        OnError = "#450a0a",
    };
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

/// <summary>The size and weight of one text role.</summary>
public sealed record TextToken(double Size, FontWeight Weight);

/// <summary>The text roles of a theme. Each one renders as a pair of custom properties, such as <c>--hw-title-size</c>.</summary>
public sealed record TextTheme
{
    public TextToken Headline { get; init; } = new(28, FontWeight.W700);
    public TextToken Title { get; init; } = new(18, FontWeight.W600);
    public TextToken Body { get; init; } = new(15, FontWeight.W400);

    public static TextTheme Default { get; } = new();

    internal IEnumerable<(string Name, TextToken Token)> Roles()
    {
        yield return ("headline", Headline);
        yield return ("title", Title);
        yield return ("body", Body);
    }
}

/// <summary>The corner radius scale that themes expose as <c>--hw-radius-*</c> tokens.</summary>
public sealed record Radii(double Small = 4, double Medium = 8, double Large = 12)
{
    public static Radii Default { get; } = new();
}

/// <summary>The spacing scale that themes expose as <c>--hw-space-*</c> tokens.</summary>
public sealed record SpacingScale(double Xs = 4, double Sm = 8, double Md = 16, double Lg = 24, double Xl = 32)
{
    public static SpacingScale Default { get; } = new();
}

/// <summary>A border on every side of a box.</summary>
public sealed record BorderSide(Color Color, Length Width)
{
    public BorderSide(Color color) : this(color, Length.Px(1)) { }

    internal string Css => $"{Width.Css} solid {Color.Css}";
}

/// <summary>How much a button stands out, from Filled (the main action) to Text (the least).</summary>
public enum ButtonVariant { Filled, Tonal, Outlined, Text }

public enum Brightness { Light, Dark }

/// <summary>The mode that the user picked with <see cref="Widgets.ThemeToggle"/>. System follows the operating system.</summary>
public enum ThemeMode { System, Light, Dark }

/// <summary>
/// The design tokens of an app: a light and a dark colour scheme, text roles, radius and spacing scales and a font.
/// The stylesheet defines them once. Widgets refer to them by name, and the browser picks the light or dark value,
/// so the server never needs to know the mode.
/// </summary>
public sealed partial record ThemeData(ColorScheme Light, ColorScheme Dark)
{
    /// <summary>The name of a scoped theme, which becomes its CSS class. The root theme needs none.</summary>
    public string? Name
    {
        get;
        init => field = value is null || NamePattern().IsMatch(value)
            ? value
            : throw new ArgumentException($"'{value}' isn't a valid theme name. Use lower-case letters, digits and hyphens.");
    }

    public TextTheme Text { get; init; } = TextTheme.Default;
    public Radii Radii { get; init; } = Radii.Default;
    public SpacingScale Spacing { get; init; } = SpacingScale.Default;
    public string FontFamily { get; init; } = "system-ui, sans-serif";

    /// <summary>Roles that the app adds, such as success and warning.</summary>
    public ImmutableDictionary<ColorRole, (string Light, string Dark)> Extra { get; init; } =
        ImmutableDictionary<ColorRole, (string Light, string Dark)>.Empty;

    public ThemeData WithRole(ColorRole role, string light, string dark) =>
        this with { Extra = Extra.SetItem(role, (light, dark)) };

    public static ThemeData Default { get; } = new(ColorScheme.DefaultLight, ColorScheme.DefaultDark);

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
        string? appCss = null)
    {
        var sb = new StringBuilder();
        sb.Append(Css.LayerOrder);

        sb.Append("@layer hw.reset{\n");
        sb.Append(Css.Reset);
        sb.Append("}\n");

        sb.Append("@layer hw.tokens{\n");
        sb.Append(":root{color-scheme:light dark;");
        AppendTokens(sb, root);
        sb.Append("}\n");
        sb.Append("html[data-theme=light]{color-scheme:light}\nhtml[data-theme=dark]{color-scheme:dark}\n");

        // A scope changes tokens or the colour scheme further down the tree, but `color` was already resolved
        // at the body and is inherited as a fixed colour. Each scope therefore sets it again.
        sb.Append(".hw-light{color-scheme:light;color:var(--hw-on-surface)}\n");
        sb.Append(".hw-dark{color-scheme:dark;color:var(--hw-on-surface)}\n");
        foreach (var theme in scoped)
        {
            sb.Append(".hw-t-").Append(theme.Name).Append('{');
            AppendTokens(sb, theme);
            sb.Append("color:var(--hw-on-surface);font-family:var(--hw-font-family)}\n");
        }

        // Browsers before May 2024 don't know light-dark(). Every declaration that used a token would then be invalid,
        // so these browsers get the light values instead.
        // The block comes after the scoped themes, because their rules set the same properties.
        sb.Append("@supports not (color:light-dark(#000,#fff)){:root{");
        foreach (var (name, value) in root.Light.Roles()) Token(sb, $"--hw-{name}", value);
        foreach (var (role, values) in root.Extra.OrderBy(e => e.Key.Name, StringComparer.Ordinal)) Token(sb, role.Property, values.Light);
        foreach (var theme in scoped)
        {
            sb.Append("}.hw-t-").Append(theme.Name).Append('{');
            foreach (var (name, value) in theme.Light.Roles()) Token(sb, $"--hw-{name}", value);
            foreach (var (role, values) in theme.Extra.OrderBy(e => e.Key.Name, StringComparer.Ordinal)) Token(sb, role.Property, values.Light);
        }
        sb.Append("}}\n");
        sb.Append("}\n");

        sb.Append("@layer hw.layout{\n");
        sb.Append(Css.Layout);
        if (breakpoints is { Count: > 0 })
        {
            foreach (var bp in breakpoints)
            {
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

        if (!string.IsNullOrWhiteSpace(appCss))
        {
            sb.Append("@layer hw.app{\n");
            sb.Append(appCss);
            sb.Append("}\n");
        }

        return sb.ToString();
    }

    private static void AppendTokens(StringBuilder sb, ThemeData theme)
    {
        var dark = theme.Dark.Roles().ToDictionary(r => r.Name, r => r.Value);
        foreach (var (name, light) in theme.Light.Roles())
            Token(sb, $"--hw-{name}", $"light-dark({Checked(light)},{Checked(dark[name])})");
        foreach (var (role, values) in theme.Extra.OrderBy(e => e.Key.Name, StringComparer.Ordinal))
            Token(sb, role.Property, $"light-dark({Checked(values.Light)},{Checked(values.Dark)})");
        foreach (var (name, token) in theme.Text.Roles())
        {
            Token(sb, $"--hw-{name}-size", Css.Px(token.Size));
            Token(sb, $"--hw-{name}-weight", token.Weight.Css);
        }
        Token(sb, "--hw-radius-sm", Css.Px(theme.Radii.Small));
        Token(sb, "--hw-radius-md", Css.Px(theme.Radii.Medium));
        Token(sb, "--hw-radius-lg", Css.Px(theme.Radii.Large));
        Token(sb, "--hw-space-xs", Css.Px(theme.Spacing.Xs));
        Token(sb, "--hw-space-sm", Css.Px(theme.Spacing.Sm));
        Token(sb, "--hw-space-md", Css.Px(theme.Spacing.Md));
        Token(sb, "--hw-space-lg", Css.Px(theme.Spacing.Lg));
        Token(sb, "--hw-space-xl", Css.Px(theme.Spacing.Xl));
        Token(sb, "--hw-font-family", Checked(theme.FontFamily));
    }

    private static void Token(StringBuilder sb, string property, string value) =>
        sb.Append(property).Append(':').Append(Checked(value)).Append(';');

    /// <summary>Theme values go into a stylesheet, so they must not be able to end a rule or the style element.</summary>
    private static string Checked(string value) =>
        value.AsSpan().IndexOfAny(";{}<>\\\n\r") < 0
            ? value
            : throw new ArgumentException($"The theme value '{value}' contains a character that isn't allowed in a CSS value.");
}
