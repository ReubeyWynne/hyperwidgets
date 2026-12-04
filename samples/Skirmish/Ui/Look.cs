using Skirmish.Game;

namespace Skirmish.Ui;

/// <summary>
/// The game's look: a navy-black ground, parchment ink, hairline panels and antique gold.
/// The light theme turns it into parchment with dark ink. The map keeps its own colours in both.
/// </summary>
public static class Look
{
    /// <summary>Antique gold, the game's accent.</summary>
    public static ColorToken Gold => Colors.Accent;
    public static ColorToken Danger => Colors.Danger;
    public static ColorToken Win => Colors.Success;

    /// <summary>The kit's Drafting geometry with the game's colours and serif type.</summary>
    public static ThemeData Theme { get; } = Drafting.Theme
        .With(Colors.Canvas, "#f4ecd9", "#0b0e16")
        .With(Colors.Surface, "#ebe1c9", "#121726")
        .With(Colors.SurfaceSubtle, "#e3d7bb", "#1d2333")
        .With(Colors.SurfaceRaised, "#f4ecd9", "#161b2b")
        .With(Colors.Ink, "#2a2116", "#e9dfc6")
        .With(Colors.InkMuted, "#6b5d45", "#a49a84")
        .With(Colors.InkSubtle, "#8a7a5c", "#7d7563")
        .With(Colors.Border, "#d6c8a8", "#262b3a")
        .With(Colors.BorderStrong, "#9c8b6a", "#5c5848")
        .With(Colors.Primary, "#8a6a12", "#f5c851")
        .With(Colors.OnPrimary, "#fffaf0", "#241a02")
        .With(Colors.Accent, "#8a6a12", "#f5c851")
        .With(Colors.Success, "#2f6b2a", "#aec878")
        .With(Colors.Danger, "#b3261e", "#ff8a7a")
        .With(Tokens.Sans, "Alegreya, 'Iowan Old Style', Georgia, serif")
        .With(Tokens.Heading, "Cinzel, 'Trajan Pro', Georgia, serif")
        .With(Tokens.LabelStyle, "plain")
        .With(Tokens.IndicatorStyle, "fill")
        .With(CoreTokens.RadiusSm, 2).With(CoreTokens.RadiusMd, 3).With(CoreTokens.RadiusLg, 4)
        .With(TextRoles.Headline, 24, FontWeight.W700)
        .With(TextRoles.Title, 16, FontWeight.W700)
        .With(TextRoles.Body, 14, FontWeight.W400);

    public const string Css = """
        body{margin:0;overflow:hidden}
        .display,.ui-label{font-family:var(--ui-font-heading);letter-spacing:.06em;text-transform:uppercase}
        .map{position:relative;overflow:auto;overscroll-behavior:contain;background:#070a11;cursor:grab;touch-action:pan-x pan-y;scrollbar-width:thin;scrollbar-color:#3a3f52 transparent;outline:none}
        .map.dragging{cursor:grabbing;user-select:none}
        .map:focus-visible{box-shadow:inset 0 0 0 2px var(--ui-accent)}
        .map-world{position:relative;isolation:isolate}
        .map-controls{z-index:2}
        .layer{position:absolute;left:0;top:0;overflow:visible;pointer-events:none}
        .towns,.marches{display:block;width:100%;height:100%}
        .town{position:absolute;left:0;top:0;translate:calc(var(--x) * 1px) calc(var(--y) * 1px);z-index:var(--depth);display:block;padding:0;border:0;background:none;font:inherit;color:inherit;pointer-events:none;outline:none}
        .town .sprite{overflow:visible}
        .town use{pointer-events:visiblePainted;cursor:pointer}
        .town.bot{--flag:#a49a84}
        .town:focus-visible{--edge:#f5c851;--edge-width:2;--edge-opacity:1}
        #town-sprite .footprint{fill:var(--tint);fill-opacity:.28;stroke:var(--edge,var(--tint));stroke-width:var(--edge-width,1);stroke-opacity:var(--edge-opacity,.7)}
        #town-sprite .keep{scale:var(--size)}
        #town-sprite .wall-lit{fill:#b9a47a}
        #town-sprite .wall-shade{fill:#8f7c58}
        #town-sprite .roof{fill:var(--tint)}
        #town-sprite .pole{stroke:#e9dfc6;stroke-width:1.2}
        #town-sprite .flag{fill:var(--flag,#f5c851)}
        .plate{position:absolute;left:50%;top:72px;translate:-50% 0;max-width:16ch;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;padding:1px 7px;border:1px solid #3a3f52;border-radius:2px;background:rgb(11 14 22 / .82);color:#e9dfc6;font:600 11px/15px Alegreya,Georgia,serif;pointer-events:auto;cursor:pointer}
        .town.own .plate{border-color:#f5c851;border-width:1.5px}
        .town:hover .plate,.town:focus-visible .plate{border-color:#f5c851}
        .threat{fill:none;stroke:#ff6b57;stroke-width:2;animation:pulse 1.2s ease-out infinite;transform-box:fill-box;transform-origin:center}
        @keyframes pulse{from{opacity:1;transform:scale(.8)}to{opacity:0;transform:scale(1.5)}}
        .march-line{fill:none;stroke-width:2.5;stroke-linecap:round}
        .march-under{fill:none;stroke:#05070c;stroke-opacity:.7;stroke-width:5;stroke-linecap:round}
        .march-back{stroke-dasharray:7 6}
        .march-dot{position:absolute;left:-4.5px;top:-4.5px;width:9px;height:9px;border-radius:50%;background:var(--tint);box-shadow:0 0 0 1.5px #05070c;transition:transform .25s linear;z-index:100000}
        .march-dot.mine{left:-6px;top:-6px;width:12px;height:12px}
        .ring{fill:none;stroke:#f5c851;stroke-width:2;stroke-dasharray:6 4;animation:march 1s linear infinite}
        .route{fill:none;stroke:#f5c851;stroke-width:1.5;stroke-dasharray:3 5;opacity:.8}
        @keyframes march{to{stroke-dashoffset:-20}}
        @media (prefers-reduced-motion:reduce){.threat,.ring{animation:none}.march-dot{transition:none}}
        .brand{color:var(--ui-accent)}
        .plan-target{fill:none;stroke-width:2.5;stroke-dasharray:2 5;stroke-linecap:round}
        .step-bar{background:var(--ui-border)}
        .step-bar.reached{background:var(--ui-accent)}
        .own-name{color:var(--ui-accent);font-weight:700}
        .launch-countdown{color:var(--ui-warning, var(--ui-accent));font-weight:700}
        .selected.ui-btn{background:var(--ui-accent);color:var(--ui-on-accent);border-color:var(--ui-accent)}
        .chip{padding:1px 6px;border:1px solid var(--tint);color:color-mix(in oklab,var(--tint) 65%,var(--ui-ink));font-size:11px;font-weight:700;letter-spacing:.04em;white-space:nowrap}
        .good{color:var(--ui-success);font-weight:700}
        .bad{color:var(--ui-danger)}
        .tabular.good,.tabular.bad{font-weight:700}
        .incoming{color:var(--ui-danger);font-weight:700}
        .won{color:var(--ui-success)}
        .held{color:var(--ui-danger)}
        .row-button.own{background:color-mix(in srgb,var(--ui-accent) 10%,transparent)}
        .chart{width:100%;height:auto}
        .chart-frame{fill:none;stroke:var(--ui-border)}
        .chart-line{fill:none;stroke-width:2}
        .chart-line.dashed{stroke-dasharray:5 3}
        .skeleton.short{width:70%}
        .find-list{max-height:min(60vh,480px);overflow:auto;overscroll-behavior:contain}
        .find-row{justify-content:stretch;text-align:start}
        .find-row > *{flex:1}
        @media (width < 900px){.hide-narrow{display:none}}
        .row-button{cursor:pointer;border-radius:3px}
        .row-button:hover{background:var(--ui-surface-subtle)}
        .skeleton{background:linear-gradient(90deg,var(--ui-border),var(--ui-surface),var(--ui-border));background-size:200% 100%;animation:shimmer 1.2s linear infinite;border-radius:2px}
        @keyframes shimmer{to{background-position:-200% 0}}
        .live-dot{width:8px;height:8px;border-radius:50%;background:#aec878;box-shadow:0 0 6px #aec878}
        .tabular{font-variant-numeric:tabular-nums}
        """;

    /// <summary>The size of the map's world before zoom. The map plugin scales it with CSS <c>zoom</c>.</summary>
    public static string MapSize => $".map-world{{width:{Iso.Width}px;height:{Iso.Height}px}}";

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
