namespace Hyper.UI;

/// <summary>
/// The kit's look: architectural geometry with corners of 0 to 2 px, hairline rules, plain labels,
/// ink-coloured primary actions and one deep teal accent. Derive an app's theme from <see cref="Theme"/> with the
/// <c>With</c> methods, and a scoped theme with <c>Drafting.Theme.Named("promo")</c>.
/// </summary>
public static class Drafting
{
    public static ThemeData Theme { get; } = ThemeData.Default
        .With(MotionStyles.Precise)
        // Surfaces and ink.
        .With(Colors.Canvas, "#f7f7f5", "#0e0f10")
        .With(Colors.Surface, "#ffffff", "#141618")
        .With(Colors.SurfaceSubtle, "#f0f0ec", "#1b1e21")
        .With(Colors.SurfaceRaised, "#ffffff", "#1d2024")
        .With(Colors.Ink, "#111213", "#f1f2f0")
        .With(Colors.InkMuted, "#55585c", "#92979e")
        .With(Colors.InkSubtle, "#7a7e84", "#6f747b")
        .With(Colors.Border, "#dcdcd6", "#282b30")
        .With(Colors.BorderStrong, "#111213", "#5c626b")
        // Actions. The browser derives the text on the accent, the soft tint and the focus ring from the accent,
        // so a scoped theme only needs to change the accent itself.
        .With(Colors.Primary, "#111213", "#f1f2f0")
        .With(Colors.OnPrimary, "#ffffff", "#0e0f10")
        .With(Colors.Accent, "#0f766e", "#2dd4bf")
        .With(Colors.OnAccent, "contrast-color(var(--ui-accent))")
        .With(Colors.AccentSoft, "color-mix(in oklab,var(--ui-accent) 10%,var(--ui-surface))")
        .With(Colors.Focus, "var(--ui-accent)")
        // Status.
        .With(Colors.Success, "#15803d", "#4ade80")
        .With(Colors.Warning, "#a16207", "#facc15")
        .With(Colors.Danger, "#dc2626", "#f87171")
        // Type. Headings scale with the viewport between a phone and a desktop, and rem keeps browser zoom working.
        .With(Tokens.Sans, "ui-sans-serif, system-ui, -apple-system, sans-serif")
        .With(Tokens.Mono, "ui-monospace, 'SFMono-Regular', Menlo, monospace")
        .With(Tokens.Heading, "var(--hw-font-family)")
        .With(TextRoles.Display, Length.Clamp(Length.Rem(1.75), Length.Rem(1.3) + Length.Vi(2), Length.Rem(2.5)), FontWeight.W700)
        .With(TextRoles.Headline, Length.Clamp(Length.Rem(1.375), Length.Rem(1.1) + Length.Vi(1.2), Length.Rem(1.875)), FontWeight.W700)
        .With(TextRoles.Title, Length.Rem(1), FontWeight.W600)
        .With(TextRoles.Body, Length.Rem(0.875), FontWeight.W400)
        .With(TextRoles.Small, Length.Rem(0.8125), FontWeight.W400)
        // Geometry.
        .With(CoreTokens.RadiusSm, 0).With(CoreTokens.RadiusMd, 2).With(CoreTokens.RadiusLg, 2)
        .With(Tokens.ControlHeight, 32)
        .With(Tokens.TouchTarget, 44)
        .With(Tokens.ControlPadding, 12)
        .With(Tokens.CardPadding, 14)
        .With(Tokens.SiteMeasure, Length.Rem(72))
        .With(Tokens.SiteGutter, Length.Clamp(Length.Rem(1), Length.Vi(4), Length.Rem(3)))
        .With(Tokens.SiteSectionPadding, Length.Clamp(Length.Rem(2), Length.Vi(5), Length.Rem(5)))
        .With(Tokens.SiteGap, Length.Clamp(Length.Rem(1), Length.Vi(3), Length.Rem(2)))
        .With(Tokens.SiteGalleryMinimum, Length.Rem(15))
        .With(Tokens.SiteHeroRatio, "4 / 3")
        .With(Tokens.SiteOverlayRatio, "21 / 9")
        .With(Tokens.SiteGalleryRatio, "4 / 3")
        // Structure.
        .With(Tokens.LabelStyle, "plain")
        .With(Tokens.IndicatorStyle, "rule")
        .With(Tokens.PanelStyle, "boxed")
        .With(Tokens.CornerShape, "round");
}

/// <summary>Registers the kit with a host.</summary>
public static class HyperUIOptions
{
    internal static readonly Lazy<string> ComponentStyles = new(() =>
    {
        const string resource = "Hyper.UI.Styles.kit.css";
        using var stream = typeof(Kit).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded asset '{resource}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().TrimEnd();
    });

    /// <summary>
    /// Adds the kit's component styles and script to every page, and makes <paramref name="theme"/> the root theme.
    /// Without a theme, the page uses <see cref="Drafting.Theme"/>.
    /// </summary>
    public static HyperOptions UseHyperUI(this HyperOptions options, ThemeData? theme = null)
    {
        if (theme is not null && theme.Includes(HyperStyles.Contract) && !theme.Includes(StageAStyles.Contract))
            throw new InvalidOperationException("A contract theme used with Kit must include StageAStyles.Contract.");
        options.Theme = theme ?? Drafting.Theme;
        if (!options.Theme.Includes(StageAStyles.Contract))
            options.AddComponentCss(ComponentStyles.Value);
        options.AddAssets(typeof(Kit), "Scripts.kit.js");
        return options;
    }

    /// <summary>Registers the browser runtime for fixed-height virtual columns.</summary>
    public static HyperOptions UseVirtualColumns(this HyperOptions options) =>
        options.AddAssets(typeof(Kit), "Scripts.virtual-columns.js");

    /// <summary>Registers the browser script for <see cref="Kit.CommandPalette"/> and search dialogs.</summary>
    public static HyperOptions UseCommandPalette(this HyperOptions options) =>
        options.AddAssets(typeof(Kit), "Scripts.search.js");

    /// <summary>Registers the browser script for keyboard navigation in <see cref="Kit.Tree"/>.</summary>
    public static HyperOptions UseTree(this HyperOptions options) =>
        options.AddAssets(typeof(Kit), "Scripts.tree.js");

    /// <summary>Registers the browser script for <see cref="Kit.ToastRegion"/> and <see cref="Kit.Toast"/>.</summary>
    public static HyperOptions UseToasts(this HyperOptions options) =>
        options.AddAssets(typeof(Kit), "Scripts.toasts.js");

    /// <summary>Registers the browser script for local and remote <c>Kit.SearchChoice</c> comboboxes.</summary>
    public static HyperOptions UseCombobox(this HyperOptions options) =>
        options.AddAssets(typeof(Kit), "Scripts.combobox.js");
}
