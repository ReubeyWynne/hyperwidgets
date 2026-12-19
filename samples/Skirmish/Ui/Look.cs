using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// The game's look, called War Table. Dark mode is a campaign tent by candlelight: walnut panels in brass frames, parchment
/// ink and gilt headings. Light mode is the same table by day: parchment panels in walnut frames with sepia ink.
/// The theme sets every kit token itself, so nothing comes from the kit's Drafting defaults, and the app CSS
/// restyles the kit's classes in <c>@layer hw.app</c>. Each colour holds both modes through <c>light-dark()</c>.
/// </summary>
public static class Look
{
    /// <summary>Gilt, the game's accent for headings, the player's own things and highlights.</summary>
    public static ColorToken Gold => Colors.Accent;
    public static ColorToken Danger => Colors.Danger;
    public static ColorToken Win => Colors.Success;

    /// <summary>The red of war banners: the accent button and incoming attacks.</summary>
    public static ColorToken Crimson { get; } = new("sk-crimson");

    /// <summary>The metal or wood around panels, buttons and the map controls.</summary>
    public static ColorToken Frame { get; } = new("sk-frame");

    /// <summary>The faint glint inside a frame.</summary>
    public static ColorToken FrameLight { get; } = new("sk-frame-light");

    /// <summary>Faint paper grain over panels and the page. An image token, so a theme can give it a light and a dark texture.</summary>
    public static ImageToken GrainImage { get; } = new("grain");

    /// <summary>The game's own theme, built on the core defaults rather than the kit's Drafting theme.</summary>
    public static ThemeData Theme { get; } = ThemeData.Default
        // Surfaces and ink: parchment by day, ebony by night.
        .With(Colors.Canvas, "#ddcba5", "#17120d")
        .With(Colors.Surface, "#f3e8cf", "#241c14")
        .With(Colors.SurfaceSubtle, "#e8d9b8", "#2e2419")
        .With(Colors.SurfaceRaised, "#f8f0dc", "#2a2117")
        .With(Colors.Ink, "#2b1d10", "#f1e5ca")
        .With(Colors.InkMuted, "#6a5235", "#c2b190")
        .With(Colors.InkSubtle, "#8d7552", "#927f63")
        .With(Colors.Border, "#c9b083", "#4a3b2b")
        .With(Colors.BorderStrong, "#8a6a3c", "#80653e")
        // Actions: brass buttons, a gilt accent and a crimson banner.
        .With(Colors.Primary, "#c4932f", "#d6a13c")
        .With(Colors.OnPrimary, "#2a1a05", "#1d1205")
        .With(Colors.Accent, "#8f5f0c", "#e9b955")
        .With(Colors.OnAccent, "contrast-color(var(--ui-accent))")
        .With(Colors.AccentSoft, "color-mix(in oklab,var(--ui-accent) 14%,var(--ui-surface))")
        .With(Colors.Focus, "var(--ui-accent)")
        .With(Crimson, "#8e2219", "#a8301f")
        .With(Frame, "#7a5a32", "#8f7040")
        .With(FrameLight, "#b08a52", "#c9a35a")
        .With(GrainImage, Grain)
        // Status.
        .With(Colors.Success, "#3d6b22", "#a5cf6f")
        .With(Colors.Warning, "#9a5a06", "#f0a83a")
        .With(Colors.Danger, "#a5251a", "#ff7a62")
        // Type: Cinzel's carved capitals for headings, Alegreya Sans for reading and numbers.
        .With(Tokens.Sans, "'Alegreya Sans', 'Gill Sans', 'Trebuchet MS', sans-serif")
        .With(Tokens.Mono, "'Alegreya Sans', ui-monospace, monospace")
        .With(Tokens.Heading, "Cinzel, 'Trajan Pro', Georgia, serif")
        .With(TextRoles.Display, Length.Rem(2.5), FontWeight.W700)
        .With(TextRoles.Headline, Length.Rem(1.5), FontWeight.W700)
        .With(TextRoles.Title, Length.Rem(1.0625), FontWeight.W700)
        .With(TextRoles.Body, Length.Rem(0.9375), FontWeight.W400)
        .With(TextRoles.Small, Length.Rem(0.8125), FontWeight.W400)
        // Geometry: chunky controls with small bevelled corners.
        .With(CoreTokens.RadiusSm, 2).With(CoreTokens.RadiusMd, 4).With(CoreTokens.RadiusLg, 6)
        .With(Tokens.ControlHeight, 36)
        .With(Tokens.TouchTarget, 44)
        .With(Tokens.ControlPadding, 14)
        .With(Tokens.CardPadding, 16)
        // Structure. The app CSS draws its own labels and frames, so these pick the kit's plainest forms.
        .With(Tokens.LabelStyle, "plain")
        .With(Tokens.IndicatorStyle, "fill")
        .With(Tokens.PanelStyle, "boxed");

    // Icons are SVG masks in custom properties, so a component passes one as a short string and CSS paints it in
    // the current colour. Each is a 24-unit drawing with round strokes.
    private static readonly (string Name, string Body)[] IconShapes =
    [
        ("crest", "<path d='M12 2.5 3.5 6v6c0 5.2 3.7 8.4 8.5 9.5 4.8-1.1 8.5-4.3 8.5-9.5V6z'/><path d='m7.5 9.5 4.5 3.5 4.5-3.5M7.5 13.5l4.5 3.5 4.5-3.5'/>"),
        ("banner", "<path d='M5 22V3M5 4h13l-3 4.5 3 4.5H5'/>"),
        ("march", "<path d='M3 12h14M13 6l6 6-6 6M3 6h5M3 18h5'/>"),
        ("crown", "<path d='M3 19h18M4.5 16 3 7l5 4 4-6 4 6 5-4-1.5 9z'/>"),
        ("swords", "<path d='M14.5 17.5 3 6V3h3l11.5 11.5M13 19l6-6M16 16l4 4M19 21l2-2M9.5 17.5 21 6V3h-3L6.5 14.5M5 13l6 6M8 16l-4 4M3 19l2 2'/>"),
        ("tower", "<path d='M5 21V9h14v12M5 9V4h3v2h2.5V4h3v2H16V4h3v5M10 21v-4a2 2 0 0 1 4 0v4M3 21h18'/>"),
        ("shield", "<path d='M12 3 4 6v6c0 5 3.5 8 8 9 4.5-1 8-4 8-9V6z'/>"),
        ("heraldry", "<path fill='black' stroke='none' d='M12 2 3 5.5V12c0 5.6 4 9 9 10 5-1 9-4.4 9-10V5.5z'/>"),
        ("search", "<circle cx='11' cy='11' r='7'/><path d='m20 20-4-4'/>"),
    ];

    /// <summary>A mask for an icon by name, for <c>--icon</c>.</summary>
    public static string Icon(string name) => $"var(--icon-{name})";

    private static string IconProperties() => string.Concat(IconShapes.Select(i =>
        $"--icon-{i.Name}:url(\"data:image/svg+xml,{Uri.EscapeDataString($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>{i.Body}</svg>")}\");"));

    /// <summary>Faint paper grain over panels and the page, drawn by an SVG turbulence filter.</summary>
    private const string Grain = "url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='220' height='220'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.85' numOctaves='3' stitchTiles='stitch'/%3E%3CfeColorMatrix values='0 0 0 0 .45 0 0 0 0 .32 0 0 0 0 .18 0 0 0 .09 0'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)'/%3E%3C/svg%3E\")";

    public static string Css { get; } = ":root{" + IconProperties() + "}";

    /// <summary>The size of the map's world before zoom. The map plugin scales it with CSS <c>zoom</c>.</summary>
    public static string MapSize =>
        $".map-world{{flex:none;width:{Iso.Width}px;height:{Iso.Height}px;background:var(--terrain) 0 0/{Iso.Width}px {Iso.Height}px no-repeat}}";

    public static string Number(long n) => n.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("en-GB"));

    public static string Short(long n) => n switch
    {
        >= 1_000_000 => $"{n / 1_000_000.0:0.#}M",
        >= 10_000 => $"{n / 1000.0:0}k",
        >= 1000 => $"{n / 1000.0:0.#}k",
        _ => n.ToString(),
    };

    public static string Percent(double p) => $"{p * 100:0}%";
}
