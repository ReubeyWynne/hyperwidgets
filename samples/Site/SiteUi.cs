using SampleMarketing;
using Hyper.Generated;
using System.Reflection;

namespace Site;

public static class SiteUi
{
    public static string AppVersion { get; } = ResolveVersion();

    private static string ResolveVersion()
    {
        var raw = typeof(Widget).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        if (string.IsNullOrWhiteSpace(raw))
            return "0.1.0-preview.1";
        var plus = raw.IndexOf('+');
        return plus > 0 ? raw[..plus] : raw;
    }

    public static ColorToken TokKeyword { get; } = new("site-tok-kw");
    public static ColorToken TokString { get; } = new("site-tok-str");
    public static ColorToken TokComment { get; } = new("site-tok-cmt");
    public static ColorToken TokType { get; } = new("site-tok-type");
    public static ColorToken TokNum { get; } = new("site-tok-num");
    public static ColorToken TokAttr { get; } = new("site-tok-attr");

    private static readonly StyleContract AppStyles = StyleContract.Adjacent("hyperwidgets.site", new ThemeData(),
        typeof(SiteUi), [KitStyles.Contract]);

    public static ThemeData AppTheme { get; } = Pages.DropHousePalette.AddTo(Pages.ClockworkPalette.AddTo(SiteLayoutTokens.WithDefaults(Drafting.Theme)))
        .With(TokKeyword, "#0b5c56", "#5eead4")
        .With(TokString, "#9a3412", "#fdba74")
        .With(TokComment, "#4b5563", "#9ca3af")
        .With(TokType, "#1d4ed8", "#93c5fd")
        .With(TokNum, "#155e75", "#67e8f9")
        .With(TokAttr, "#0b5c56", "#5eead4")
        .Include(AppStyles);

    // excerpt: scoped-themes
    public static ThemeData WarmScoped { get; } = AppTheme.Named("warm")
        .With(MotionStyles.Relaxed)
        .With(Colors.Accent, "#c2410c", "#fb923c");

    public static ThemeData MonoRuledScoped { get; } = AppTheme.Named("blueprint")
        .With(MotionStyles.Mechanical)
        .With(Colors.Accent, "#1d4ed8", "#93c5fd")
        .With(Tokens.LabelStyle, "mono");
    // end excerpt

    // The settings dialog swaps the whole page between these. Each one only changes token values.
    public static ThemeData SoftScoped { get; } = AppTheme.Named("soft")
        .With(MotionStyles.Fluid)
        .With(Colors.Canvas, "#faf8ff", "#14111c")
        .With(Colors.Surface, "#ffffff", "#1c1828")
        .With(Colors.SurfaceSubtle, "#f2eefc", "#241f33")
        .With(Colors.SurfaceRaised, "#ffffff", "#2a2439")
        .With(Colors.Ink, "#1e1b2e", "#f3f0ff")
        .With(Colors.InkMuted, "#5b5675", "#a9a2c4")
        .With(Colors.InkSubtle, "#7d779a", "#7f78a0")
        .With(Colors.Border, "#e3ddf5", "#352e4a")
        .With(Colors.BorderStrong, "#5b21b6", "#a78bfa")
        .With(Colors.Primary, "#5b21b6", "#a78bfa")
        .With(Colors.OnPrimary, "#ffffff", "#14111c")
        .With(Colors.Accent, "#7c3aed", "#a78bfa")
        .With(CoreTokens.RadiusSm, 8).With(CoreTokens.RadiusMd, 14).With(CoreTokens.RadiusLg, 22)
        .With(Tokens.ControlHeight, 38)
        .With(Tokens.ControlPadding, 16)
        .With(Tokens.CardPadding, 22)
        .With(KitStyles.CardPaddingInline, Tokens.CardPadding)
        .With(Tokens.IndicatorStyle, "fill")
        .With(Tokens.CornerShape, "squircle");

    public static ThemeData TerminalScoped { get; } = AppTheme.Named("terminal")
        .With(MotionStyles.Instant)
        .With(Colors.Canvas, "#f1f5f0", "#040805")
        .With(Colors.Surface, "#f8fbf7", "#0a120b")
        .With(Colors.SurfaceSubtle, "#e4ece2", "#101b11")
        .With(Colors.SurfaceRaised, "#f8fbf7", "#122014")
        .With(Colors.Ink, "#0f1d11", "#b7f5c0")
        .With(Colors.InkMuted, "#3f5a43", "#6fb77c")
        .With(Colors.InkSubtle, "#5f7a63", "#4c8657")
        .With(Colors.Border, "#c5d5c3", "#1e3a22")
        .With(Colors.BorderStrong, "#0f1d11", "#4ade80")
        .With(Colors.Primary, "#14532d", "#4ade80")
        .With(Colors.OnPrimary, "#f1f5f0", "#040805")
        .With(Colors.Accent, "#15803d", "#4ade80")
        .With(Tokens.Sans, "ui-monospace, 'SFMono-Regular', Menlo, monospace")
        .With(CoreTokens.RadiusSm, 0).With(CoreTokens.RadiusMd, 0).With(CoreTokens.RadiusLg, 0)
        .With(Tokens.ControlHeight, 30)
        .With(Tokens.LabelStyle, "mono")
        .With(Tokens.IndicatorStyle, "fill")
        .With(Tokens.CornerShape, "square");

    public static ThemeData EditorialScoped { get; } = AppTheme.Named("editorial")
        .With(MotionStyles.Gentle)
        .With(Colors.Canvas, "#fbf7ef", "#17140f")
        .With(Colors.Surface, "#fffdf8", "#1e1a14")
        .With(Colors.SurfaceSubtle, "#f3ecdd", "#272218")
        .With(Colors.SurfaceRaised, "#fffdf8", "#2b261b")
        .With(Colors.Ink, "#241c10", "#f5ecd9")
        .With(Colors.InkMuted, "#665a45", "#b3a68b")
        .With(Colors.InkSubtle, "#8a7d65", "#8d806a")
        .With(Colors.Border, "#e2d6bd", "#3a3225")
        .With(Colors.BorderStrong, "#241c10", "#d9c89e")
        .With(Colors.Primary, "#241c10", "#f5ecd9")
        .With(Colors.OnPrimary, "#fbf7ef", "#17140f")
        .With(Colors.Accent, "#9f1239", "#fb7185")
        .With(Tokens.Heading, "Georgia, 'Times New Roman', serif")
        .With(TextRoles.Display, Length.Clamp(Length.Rem(2), Length.Rem(1.5) + Length.Vi(2.4), Length.Rem(3.25)), FontWeight.W700)
        .With(CoreTokens.RadiusSm, 0).With(CoreTokens.RadiusMd, 0).With(CoreTokens.RadiusLg, 0)
        .With(Tokens.CardPadding, 20)
        .With(Tokens.CornerShape, "square");

    /// <summary>One entry of the settings dialog's theme picker. A null theme is the root Drafting look.</summary>
    public sealed record SkinChoice(string Name, string Label, string Blurb, ThemeData? Theme)
    {
        public string Definition { get; } = Theme is null ? "Drafting.Theme" : Pages.SourceExcerpts.ThemeDefinition(Name);
    }

    public static IReadOnlyList<SkinChoice> Skins { get; } = [
        new("drafting", "Drafting", "Hairline rules and a teal accent. The default.", null),
        new("soft", "Soft", "Violet, big squircle corners and roomy controls.", SoftScoped),
        new("terminal", "Terminal", "Monospace, square corners and phosphor green.", TerminalScoped),
        new("editorial", "Editorial", "Warm paper, a serif heading font and ruled panels.", EditorialScoped),
        new("warm", "Warm", "Drafting with an orange accent and ruled panels.", WarmScoped),
        new("blueprint", "Blueprint", "Mono labels, ruled panels and a blue accent.", MonoRuledScoped),
    ];

    public static Widget BrandMark(double size = 20) =>
        Svg(size, size, [
            SvgNode.Rect(1, 1, 62, 62, ("rx", "4"), ("fill", "#111213"), ("stroke", "#282b30"), ("stroke-width", "2")),
            SvgNode.Rect(7, 7, 50, 50, ("fill", "none"), ("stroke", "#282b30"), ("stroke-width", "1")),
            SvgNode.Rect(16, 15, 8, 34, ("fill", "#f7f7f5")),
            SvgNode.Rect(40, 15, 8, 34, ("fill", "#f7f7f5")),
            SvgNode.Rect(24, 28, 16, 8, ("fill", "#2dd4bf")),
        ], viewBox: "0 0 64 64").Attr("aria-hidden", "true");

    public static PageMetadata MetadataFor(SiteOrigin origin, string path, string description) =>
        new(description, origin.Url(path), origin.Url("/og-image.png"));

    public static IReadOnlyList<ThemeData> Profiles { get; } = [
        MotionStyles.Precise, MotionStyles.Fluid, MotionStyles.Instant,
        MotionStyles.Gentle, MotionStyles.Relaxed, MotionStyles.Mechanical,
    ];

    public static void Configure(HyperOptions options)
    {
        options.UseHyperUI(AppTheme);
        options.AddAssets(typeof(Marketing), "Marketing.css");
        options.AddDeclaredMotions();
        foreach (var skin in Skins)
            options.AddTheme(skin.Theme ?? AppTheme.Named(skin.Name));
        foreach (var theme in Pages.DropHousePalette.Themes)
            options.AddTheme(theme);

        options.AddCss(string.Join("\n", Profiles.Select(profile =>
            "[data-motion=" + profile.Values[MotionStyles.Profile] + "]{" +
            string.Join(";", profile.Values.OrderBy(pair => pair.Key.Name, StringComparer.Ordinal)
                .Select(pair => pair.Key.Property + ":" + pair.Value)) + "}")));
        options.UseClipboard();
        options.UseCommandPalette();
        options.AddAssets(typeof(SiteUi), "Layouts.Shell.css", "Layouts.Settings.css", "Docs.Docs.css",
            "Pages.Search.css", "Pages.Workbench.css",
            "Layouts.Settings.js", "Docs.Contents.js", "Pages.Clockwork.js");
        // A small loader. It imports the Drop House plugins only on a page that has the house.
        options.AddModule("/drophouse.js");
    }
}
