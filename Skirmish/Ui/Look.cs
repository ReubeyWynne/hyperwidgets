using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// The game's look, after Kingslop's: a navy-black ground, parchment ink, hairline panels and antique gold.
/// The light theme turns it into parchment with dark ink. The map keeps its own colours in both.
/// </summary>
public static class Look
{
    public static readonly ColorRole Gold = new("gold");
    public static readonly ColorRole Danger = new("danger");
    public static readonly ColorRole Win = new("win");

    public static ThemeData Theme { get; } = new ThemeData(
        ColorScheme.DefaultLight with
        {
            Primary = "#8a6a12", OnPrimary = "#fffaf0", PrimaryContainer = "#efe0b8", OnPrimaryContainer = "#3b2c06",
            SecondaryContainer = "#e9dfc9", OnSecondaryContainer = "#3a3020",
            Surface = "#f4ecd9", OnSurface = "#2a2116", OnSurfaceVariant = "#6b5d45", SurfaceContainer = "#ebe1c9",
            Outline = "#9c8b6a", OutlineVariant = "#d6c8a8",
        },
        ColorScheme.DefaultDark with
        {
            Primary = "#f5c851", OnPrimary = "#241a02", PrimaryContainer = "#3a2f12", OnPrimaryContainer = "#f8e2a2",
            SecondaryContainer = "#1d2333", OnSecondaryContainer = "#d9cfb8",
            Surface = "#0b0e16", OnSurface = "#e9dfc6", OnSurfaceVariant = "#a49a84", SurfaceContainer = "#121726",
            Outline = "#5c5848", OutlineVariant = "#262b3a",
        })
    {
        FontFamily = "Alegreya, 'Iowan Old Style', Georgia, serif",
        Radii = new Radii(2, 3, 4),
        Text = new TextTheme { Headline = new(24, FontWeight.W700), Title = new(16, FontWeight.W700), Body = new(14, FontWeight.W400) },
    }
    .WithRole(Gold, light: "#8a6a12", dark: "#f5c851")
    .WithRole(Danger, light: "#b3261e", dark: "#ff8a7a")
    .WithRole(Win, light: "#2f6b2a", dark: "#aec878");

    public const string Css = """
        body{margin:0;overflow:hidden}
        .display{font-family:Cinzel,'Trajan Pro',Georgia,serif;letter-spacing:.06em;text-transform:uppercase}
        .map{position:relative;overflow:hidden;background:#070a11;cursor:grab;touch-action:none;user-select:none}
        .map:active{cursor:grabbing}
        .map-world{position:absolute;left:0;top:0;transform-origin:0 0}
        .layer{position:absolute;left:0;top:0;overflow:visible;pointer-events:none}
        .town{cursor:pointer;pointer-events:visiblePainted}
        .town:hover .plate{stroke:#f5c851}
        .plate{fill:#0b0e16;fill-opacity:.82;stroke:#3a3f52;stroke-width:1}
        .plate-text{fill:#e9dfc6;font:600 11px Alegreya,Georgia,serif}
        .plate-own .plate{stroke:#f5c851;stroke-width:1.5}
        .threat{fill:none;stroke:#ff6b57;stroke-width:2;animation:pulse 1.2s ease-out infinite;transform-box:fill-box;transform-origin:center}
        @keyframes pulse{from{opacity:1;transform:scale(.8)}to{opacity:0;transform:scale(1.5)}}
        .march-line{fill:none;stroke-width:2.5;stroke-linecap:round}
        .march-under{fill:none;stroke:#05070c;stroke-opacity:.7;stroke-width:5;stroke-linecap:round}
        .march-back{stroke-dasharray:7 6}
        .march-dot{transition:transform .25s linear}
        .ring{fill:none;stroke:#f5c851;stroke-width:2;stroke-dasharray:6 4;animation:march 1s linear infinite}
        .route{fill:none;stroke:#f5c851;stroke-width:1.5;stroke-dasharray:3 5;opacity:.8}
        @keyframes march{to{stroke-dashoffset:-20}}
        .hairline{border:1px solid var(--hw-outline-variant)}
        .row-button{cursor:pointer;border-radius:3px}
        .row-button:hover{background:var(--hw-secondary-container)}
        .skeleton{background:linear-gradient(90deg,var(--hw-outline-variant),var(--hw-surface-container),var(--hw-outline-variant));background-size:200% 100%;animation:shimmer 1.2s linear infinite;border-radius:2px}
        @keyframes shimmer{to{background-position:-200% 0}}
        .live-dot{width:8px;height:8px;border-radius:50%;background:#aec878;box-shadow:0 0 6px #aec878}
        .tabular{font-variant-numeric:tabular-nums}
        """;

    public static string Number(long n) => n.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("en-GB"));

    public static string Short(long n) => n switch
    {
        >= 1_000_000 => $"{n / 1_000_000.0:0.#}M",
        >= 10_000 => $"{n / 1000.0:0}k",
        >= 1000 => $"{n / 1000.0:0.#}k",
        _ => n.ToString(),
    };

    public static string Percent(double p) => $"{p * 100:0}%";

    public static Widget Panel(string title, Widget child, string? key = null, Widget? trailing = null) =>
        Container(key: key, padding: EdgeInsets.All(14), color: Colors.SurfaceContainer, border: new BorderSide(Colors.OutlineVariant), child:
            Column(crossAxisAlignment: CrossAxisAlignment.Stretch, spacing: 10, children: [
                Row(children: [Expanded(Class("display", Text(title, style: TextStyle.Muted with { Size = 12 }))), trailing]),
                child,
            ]));

    public static Widget Chip(Alliance alliance) =>
        Container(padding: EdgeInsets.Symmetric(horizontal: 6, vertical: 1), border: new BorderSide(Color.Hex(alliance.Colour)), child:
            Text(alliance.Tag, style: new TextStyle { Size = 11, Weight = FontWeight.Bold, Color = Color.Hex(alliance.Colour) }));

    public static Widget Muted(string text) => Text(text, style: TextStyle.Muted);

    public static Widget Stat(string label, string value, string? key = null) =>
        Column(crossAxisAlignment: CrossAxisAlignment.Start, children: [
            Text(label, style: TextStyle.Muted with { Size = 11 }),
            Class("tabular", Text(value, style: TextStyle.Title, key: key)),
        ]);

    public static Widget Skeleton(double width, double height) => Class("skeleton", SizedBox(width: width, height: height));
}
