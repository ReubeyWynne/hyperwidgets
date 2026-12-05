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
        // Status.
        .With(Colors.Success, "#3d6b22", "#a5cf6f")
        .With(Colors.Warning, "#9a5a06", "#f0a83a")
        .With(Colors.Danger, "#a5251a", "#ff7a62")
        // Type: Cinzel's carved capitals for headings, Alegreya Sans for reading and numbers.
        .With(Tokens.Sans, "'Alegreya Sans', 'Gill Sans', 'Trebuchet MS', sans-serif")
        .With(Tokens.Mono, "'Alegreya Sans', ui-monospace, monospace")
        .With(Tokens.Heading, "Cinzel, 'Trajan Pro', Georgia, serif")
        .With(TextRoles.Display, 40, FontWeight.W700)
        .With(TextRoles.Headline, 24, FontWeight.W700)
        .With(TextRoles.Title, 17, FontWeight.W700)
        .With(TextRoles.Body, 15, FontWeight.W400)
        .With(TextRoles.Small, 13, FontWeight.W400)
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
        ("scroll", "<path d='M8 21h10a2 2 0 0 0 2-2V5a2 2 0 0 0-2-2H6M8 21a2 2 0 0 1-2-2V5a2 2 0 0 0-4 0v2h4M8 21a2 2 0 0 0 2-2v-1H6M11 8h6M11 12h6'/>"),
        ("trophy", "<path d='M8 21h8M12 16v5M7 4h10v5a5 5 0 0 1-10 0zM7 6H4a3 3 0 0 0 3 4M17 6h3a3 3 0 0 1-3 4'/>"),
        ("diamond", "<path fill='black' stroke='none' d='M12 5l7 7-7 7-7-7z'/>"),
    ];

    /// <summary>A mask for an icon by name, for <c>--icon</c>.</summary>
    public static string Icon(string name) => $"var(--icon-{name})";

    private static string IconProperties() => string.Concat(IconShapes.Select(i =>
        $"--icon-{i.Name}:url(\"data:image/svg+xml,{Uri.EscapeDataString($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>{i.Body}</svg>")}\");"));

    /// <summary>Faint paper grain over panels and the page, drawn by an SVG turbulence filter.</summary>
    private const string Grain = "url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='220' height='220'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.85' numOctaves='3' stitchTiles='stitch'/%3E%3CfeColorMatrix values='0 0 0 0 .45 0 0 0 0 .32 0 0 0 0 .18 0 0 0 .09 0'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)'/%3E%3C/svg%3E\")";

    public static string Css { get; } = Fonts + ":root{" + IconProperties() + "--grain:" + Grain + "}\n" + Kit + Game;

    private const string Fonts = """
        @font-face{font-family:Cinzel;src:url(/fonts/cinzel.woff2) format('woff2');font-weight:400 900;font-display:swap}
        @font-face{font-family:'Alegreya Sans';src:url(/fonts/alegreya-sans-400.woff2) format('woff2');font-weight:400;font-display:swap}
        @font-face{font-family:'Alegreya Sans';src:url(/fonts/alegreya-sans-500.woff2) format('woff2');font-weight:500 600;font-display:swap}
        @font-face{font-family:'Alegreya Sans';src:url(/fonts/alegreya-sans-700.woff2) format('woff2');font-weight:700 900;font-display:swap}

        """;

    /// <summary>The kit's widgets in the game's style: framed panels, carved labels and brass buttons.</summary>
    private const string Kit = """
        body{margin:0;overflow:hidden;background:var(--ui-canvas)}
        .icon{flex-shrink:0;background:currentcolor;mask:var(--icon) center/contain no-repeat}

        .ui-heading,.display{font-family:var(--ui-font-heading);letter-spacing:.06em}
        .display{text-transform:uppercase;font-weight:800}
        .ui-label{font-family:var(--ui-font-heading);font-size:11px;font-weight:700;letter-spacing:.12em;text-transform:uppercase;color:var(--ui-ink-muted)}

        .ui-card{position:relative;border:1px solid var(--sk-frame);border-radius:var(--hw-radius-lg);
          background:var(--grain),linear-gradient(180deg,var(--ui-surface-raised),var(--ui-surface));
          box-shadow:inset 0 0 0 3px var(--ui-surface),inset 0 0 0 4px color-mix(in oklab,var(--sk-frame) 55%,transparent),
            0 1px 0 color-mix(in oklab,var(--sk-frame-light) 30%,transparent),0 8px 20px rgb(0 0 0/.28)}
        .ui-card::before{content:"";position:absolute;inset:5px;pointer-events:none;--c:var(--sk-frame-light);
          background:linear-gradient(var(--c),var(--c)) top left/12px 2px,linear-gradient(var(--c),var(--c)) top left/2px 12px,
            linear-gradient(var(--c),var(--c)) top right/12px 2px,linear-gradient(var(--c),var(--c)) top right/2px 12px,
            linear-gradient(var(--c),var(--c)) bottom left/12px 2px,linear-gradient(var(--c),var(--c)) bottom left/2px 12px,
            linear-gradient(var(--c),var(--c)) bottom right/12px 2px,linear-gradient(var(--c),var(--c)) bottom right/2px 12px;
          background-repeat:no-repeat}
        .ui-panel-head{gap:10px;border:0;padding-bottom:10px;margin-bottom:12px;
          background:linear-gradient(90deg,transparent,var(--sk-frame) 12%,var(--sk-frame) 88%,transparent) bottom/100% 1px no-repeat}
        .ui-panel-head::before{content:"";width:18px;height:18px;flex-shrink:0;background:var(--ui-accent);mask:var(--head-icon,var(--icon-diamond)) center/contain no-repeat}
        .ui-panel-head > .ui-label{font-size:14px;letter-spacing:.1em;color:var(--ui-accent);text-shadow:0 1px 0 rgb(0 0 0/.25)}
        #marches{--head-icon:var(--icon-march)}
        #reports{--head-icon:var(--icon-scroll)}
        #leaderboard{--head-icon:var(--icon-trophy)}
        #plans{--head-icon:var(--icon-banner)}

        .ui-btn{--fill:var(--hw-bg);--edge:color-mix(in oklab,var(--hw-bg) 62%,black);--cut:9px;position:relative;isolation:isolate;
          padding:0 calc(var(--ui-control-px) + 6px);border:0;border-radius:0;background:var(--edge);
          clip-path:polygon(var(--cut) 0,calc(100% - var(--cut)) 0,100% 50%,calc(100% - var(--cut)) 100%,var(--cut) 100%,0 50%);
          font-family:var(--hw-font-family);font-weight:700;font-size:13.5px;letter-spacing:.09em;text-transform:uppercase;
          transition:translate 70ms ease}
        /* The core registers --hw-bg without inheritance, so the label's backing reads it through --fill. */
        .ui-btn::before{content:"";position:absolute;inset:1px;z-index:-1;background:var(--fill);clip-path:inherit;transition:background-color .12s ease}
        .ui-btn:hover{background:var(--edge)}
        .ui-btn:hover::before{background:color-mix(in oklab,var(--fill) 86%,white)}
        .ui-btn:active:not(:disabled){translate:0 1px}
        .ui-btn.ui-accent{--hw-bg:var(--sk-crimson);color:#fbefd9}
        .ui-btn.ui-outline{--hw-bg:var(--ui-surface-subtle);--edge:var(--sk-frame-light);color:var(--ui-ink)}
        .ui-btn.ui-outline:hover::before{background:color-mix(in oklab,var(--ui-surface-subtle) 80%,var(--sk-frame-light))}
        .ui-btn.ui-ghost{--hw-bg:transparent;--edge:transparent;color:var(--ui-accent)}
        .ui-btn.ui-ghost:hover::before{background:var(--ui-accent-soft)}
        .ui-btn.ui-danger{--hw-bg:var(--ui-surface);--edge:var(--ui-danger);color:var(--ui-danger)}
        .ui-btn:disabled{opacity:.4;filter:saturate(.25);cursor:not-allowed}
        .ui-btn:focus-visible{outline:0;--edge:var(--ui-accent)}
        .ui-btn:focus-visible::before{inset:2px}
        .selected.ui-btn{--hw-bg:var(--ui-accent);color:var(--ui-on-accent)}

        .ui-field{border-color:var(--sk-frame);background:var(--ui-surface-subtle);box-shadow:inset 0 2px 4px rgb(0 0 0/.2)}
        .ui-dialog{border:1px solid var(--sk-frame);background:var(--grain),var(--ui-surface-raised);
          box-shadow:inset 0 0 0 3px var(--ui-surface-raised),inset 0 0 0 4px color-mix(in oklab,var(--sk-frame) 55%,transparent),0 24px 64px rgb(0 0 0/.5)}
        .ui-dialog::backdrop{background:rgb(8 6 4/.55);backdrop-filter:blur(2px)}
        .ui-overlay-head .ui-heading{font-size:18px;color:var(--ui-accent);text-transform:uppercase}
        .ui-status{font-weight:600}

        """;

    /// <summary>The game's own pieces: the top bar, stats, chips, the map and its markers.</summary>
    private const string Game = """
        .topbar{position:relative;z-index:3;border-bottom:1px solid var(--sk-frame);
          background:var(--grain),linear-gradient(180deg,var(--ui-surface-raised),var(--ui-surface));
          box-shadow:0 1px 0 color-mix(in oklab,var(--sk-frame-light) 40%,transparent),0 6px 16px rgb(0 0 0/.35)}
        .brand{color:var(--ui-accent);text-shadow:0 1px 0 rgb(0 0 0/.35),0 0 18px color-mix(in oklab,var(--ui-accent) 30%,transparent)}
        .crest{width:30px;height:30px;color:var(--ui-accent);--icon:var(--icon-crest)}
        .town-name{font-family:var(--ui-font-heading);font-weight:700;letter-spacing:.04em}
        .stat{align-items:center}
        .stat > .icon{width:20px;height:20px;color:var(--ui-accent);opacity:.9}
        .stat .ui-label{font-size:10px}
        .kbd{padding:0 5px;border:1px solid var(--ui-border-strong);border-bottom-width:2px;border-radius:3px;font:600 11px/16px var(--hw-font-family);color:var(--ui-ink-muted);letter-spacing:0;text-shadow:none}
        .find-button > .icon{width:16px;height:16px;--icon:var(--icon-search)}
        .side{background:var(--grain),radial-gradient(120% 60% at 50% 0,color-mix(in oklab,var(--ui-surface) 55%,var(--ui-canvas)),var(--ui-canvas))}
        .side-scroll{scrollbar-width:thin;scrollbar-color:var(--sk-frame) transparent}

        .chip{position:relative;padding:1px 7px 1px 18px;border:1px solid var(--tint);border-radius:2px;
          background:color-mix(in oklab,var(--tint) 16%,transparent);color:color-mix(in oklab,var(--tint) 70%,var(--ui-ink));
          font:700 11px/16px var(--ui-font-heading);letter-spacing:.08em;white-space:nowrap}
        .chip::before{content:"";position:absolute;left:5px;top:50%;translate:0 -50%;width:9px;height:11px;background:var(--tint);
          mask:var(--icon-heraldry) center/contain no-repeat}

        .map{position:relative;overflow:auto;overscroll-behavior:contain;cursor:grab;touch-action:pan-x pan-y;outline:none;
          scrollbar-width:thin;scrollbar-color:#5a4a30 transparent;
          background:radial-gradient(ellipse 70% 60% at 50% 45%,light-dark(#cfb98c,#13283a),light-dark(#9c7f50,#05080d) 85%)}
        .map.dragging{cursor:grabbing;user-select:none}
        .map:focus-visible{box-shadow:inset 0 0 0 2px var(--ui-accent)}
        .map-world{position:relative;isolation:isolate}
        .map-frame{pointer-events:none;box-shadow:inset 0 0 60px 10px rgb(0 0 0/.55),inset 0 0 0 1px var(--sk-frame)}
        .map-controls{z-index:2;padding:6px;border:1px solid var(--sk-frame);border-radius:999px;background:color-mix(in oklab,var(--ui-surface) 85%,transparent);
          box-shadow:0 6px 16px rgb(0 0 0/.4);backdrop-filter:blur(4px)}
        .map-controls .ui-btn{--cut:7px;min-width:40px;padding:0 14px;font-size:15px}
        .hud{z-index:2;pointer-events:none;padding:6px 12px;border:1px solid var(--sk-frame);border-radius:999px;color:var(--ui-ink-muted);font-size:12px;
          background:color-mix(in oklab,var(--ui-surface) 85%,transparent);box-shadow:0 6px 16px rgb(0 0 0/.4);backdrop-filter:blur(4px)}
        .layer{position:absolute;left:0;top:0;overflow:visible;pointer-events:none}
        .towns,.marches,.marks{display:block;width:100%;height:100%}
        .town{position:absolute;left:0;top:0;translate:calc(var(--x) * 1px) calc(var(--y) * 1px);z-index:var(--depth);display:block;padding:0;border:0;background:none;font:inherit;color:inherit;pointer-events:none;outline:none}
        .town .sprite{overflow:visible;filter:drop-shadow(0 3px 2px rgb(0 0 0/.45))}
        .town use{pointer-events:visiblePainted;cursor:pointer}
        .town.bot{--flag:#cbbd9c}
        .town:hover .sprite{filter:drop-shadow(0 3px 2px rgb(0 0 0/.45)) brightness(1.15)}
        .town:focus-visible{--edge:#f3cf74;--edge-width:2;--edge-opacity:1}
        #town-sprite .footprint{fill:var(--tint);fill-opacity:.22;stroke:var(--edge,var(--tint));stroke-width:var(--edge-width,1.2);stroke-opacity:var(--edge-opacity,.8)}
        #town-sprite .castle{scale:var(--size)}
        #town-sprite .stone-lit{fill:#ddd0b2}
        #town-sprite .stone-shade{fill:#a3926f}
        #town-sprite .stone-top{fill:#c9b993}
        #town-sprite .courtyard{fill:#8c7d5e}
        #town-sprite .merlons{fill:none;stroke:#ece2c9;stroke-width:3;stroke-dasharray:3 2.5}
        #town-sprite .gate{fill:#3a2c1c}
        #town-sprite .roof{fill:var(--tint)}
        #town-sprite .roof-shade{fill:color-mix(in oklab,var(--tint) 62%,black)}
        #town-sprite .pole{stroke:#3a2c1c;stroke-width:1.4}
        #town-sprite .flag{fill:var(--flag,#f3cf74)}
        .plate{position:absolute;left:50%;top:72px;translate:-50% 0;max-width:16ch;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;
          padding:1px 8px;border:1px solid #6b5634;border-radius:2px;background:linear-gradient(180deg,#2a2117,#17120c);color:#efe3c8;
          font:700 10.5px/15px Cinzel,Georgia,serif;letter-spacing:.05em;box-shadow:0 2px 4px rgb(0 0 0/.5);pointer-events:auto;cursor:pointer}
        .town.own .plate{border-color:#f3cf74;color:#f3cf74;box-shadow:0 0 0 1px #3a2c1c,0 0 10px rgb(243 207 116/.45)}
        .town:hover .plate,.town:focus-visible .plate{border-color:#f3cf74}
        .threat{fill:none;stroke:#ff6b57;stroke-width:2;animation:pulse 1.2s ease-out infinite;transform-box:fill-box;transform-origin:center}
        @keyframes pulse{from{opacity:1;transform:scale(.8)}to{opacity:0;transform:scale(1.5)}}
        .march{width:100%;height:100%}
        .rows:not(:empty)+.empty-note{display:none}
        .march-line{fill:none;stroke-width:2.5;stroke-linecap:round}
        .march-under{fill:none;stroke:#05070c;stroke-opacity:.7;stroke-width:5;stroke-linecap:round}
        .march-back{stroke-dasharray:7 6}
        .march-dot{position:absolute;left:-5px;top:-5px;width:10px;height:10px;transition:transform .25s linear;z-index:100000}
        .march-dot::before{content:"";position:absolute;inset:0;rotate:45deg;background:var(--tint);box-shadow:0 0 0 1.5px #1a120a,0 2px 4px rgb(0 0 0/.5)}
        .march-dot.mine{left:-7px;top:-7px;width:14px;height:14px}
        .march-dot.mine::before{box-shadow:0 0 0 1.5px #1a120a,0 0 0 3px #f3cf74,0 2px 6px rgb(0 0 0/.5)}
        .ring{fill:none;stroke:#f3cf74;stroke-width:2;stroke-dasharray:6 4;animation:march 1s linear infinite}
        .route{fill:none;stroke:#f3cf74;stroke-width:1.5;stroke-dasharray:3 5;opacity:.8}
        @keyframes march{to{stroke-dashoffset:-20}}
        @media (prefers-reduced-motion:reduce){.threat,.ring{animation:none}.march-dot{transition:none}}
        .plan-target{fill:none;stroke-width:2.5;stroke-dasharray:2 5;stroke-linecap:round}

        .step-bar{background:var(--ui-border);border-radius:1px}
        .step-bar.reached{background:linear-gradient(180deg,var(--sk-frame-light),var(--ui-accent));box-shadow:0 0 6px color-mix(in oklab,var(--ui-accent) 50%,transparent)}
        .own-name{color:var(--ui-accent);font-weight:700}
        .launch-countdown{color:var(--ui-warning);font-weight:700}
        .good{color:var(--ui-success);font-weight:700}
        .bad{color:var(--ui-danger)}
        .tabular.good,.tabular.bad{font-weight:700}
        .incoming{color:var(--ui-danger);font-weight:700}
        .won{color:var(--ui-success)}
        .held{color:var(--ui-danger)}
        .row-button{cursor:pointer;border-radius:3px;padding:2px 6px;margin-inline:-6px}
        .row-button:hover{background:var(--ui-accent-soft)}
        .row-button.own{background:color-mix(in oklab,var(--ui-accent) 14%,transparent);box-shadow:inset 2px 0 0 var(--ui-accent)}
        .chart{width:100%;height:auto}
        .chart-frame{fill:none;stroke:var(--ui-border)}
        .chart-line{fill:none;stroke-width:2}
        .chart-line.dashed{stroke-dasharray:5 3}
        .odds{border-radius:3px;background:linear-gradient(90deg,var(--ui-success) var(--odds),color-mix(in oklab,var(--ui-danger) 35%,var(--ui-border)) var(--odds))}
        .forecast{border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:color-mix(in oklab,var(--ui-canvas) 35%,transparent);box-shadow:inset 0 2px 6px rgb(0 0 0/.18)}
        .skeleton{background:linear-gradient(90deg,var(--ui-border),var(--ui-surface),var(--ui-border));background-size:200% 100%;animation:shimmer 1.2s linear infinite;border-radius:2px}
        .skeleton.short{width:70%}
        @keyframes shimmer{to{background-position:-200% 0}}
        .find-list{max-height:min(60vh,480px);overflow:auto;overscroll-behavior:contain}
        .find-row{justify-content:stretch;text-align:start;text-transform:none;clip-path:none;padding:0 10px;font-family:var(--hw-font-family);font-weight:500;letter-spacing:0}
        .find-row > *{flex:1}
        @media (width < 900px){.hide-narrow{display:none}}
        .topbar-row > .player-strip{flex:1;justify-content:flex-end}
        .sheet-handle{display:none}

        .stat-row{flex-wrap:wrap;row-gap:10px;column-gap:12px}

        /* Tablets and phones: the top bar wraps onto two lines. */
        @media (width < 1100px){
          .topbar-row{flex-wrap:wrap;row-gap:6px;column-gap:10px}
          .topbar-row > .player-strip{order:3;flex-basis:100%;justify-content:space-between;gap:10px}
          .find-open{margin-inline-start:auto}
        }

        /* Phones: the side column becomes a bottom sheet under the map. */
        @media (width < 720px){
          .topbar{padding:6px 12px}
          .topbar .brand{font-size:20px}
          .topbar .crest{width:24px;height:24px}
          .topbar .town-name{display:none}
          .topbar .stat .ui-label{display:none}
          .topbar .stat > .icon{width:16px;height:16px}
          .topbar .stat .hw-t{font-size:15px}
          .find-label,.kbd,.theme-toggle{display:none}
          .game-split > .hw-split{grid-template-rows:minmax(0,1fr) minmax(0,42%);overflow:hidden;transition:grid-template-rows .25s ease}
          .game-split.sheet-open > .hw-split{grid-template-rows:minmax(0,22%) minmax(0,1fr)}
          .side{position:relative;z-index:2;background:var(--grain),var(--ui-canvas);border-top:1px solid var(--sk-frame);border-radius:14px 14px 0 0;
            box-shadow:0 -8px 24px rgb(0 0 0/.45);overflow:hidden}
          .sheet-handle{display:flex;justify-content:center;align-items:center;align-self:stretch;height:22px;padding:0;border:0;background:none;cursor:pointer}
          .grip{width:44px;flex:none;align-self:center;border-radius:3px;background:var(--sk-frame-light);opacity:.7}
          .side-scroll > *{padding-top:2px}
          .map-controls{padding:4px}
          .ui-card{--ui-card-pad:12px}
        }
        @media (pointer:coarse){.kbd{display:none}}
        .live-dot{width:8px;height:8px;border-radius:50%;background:var(--ui-success);box-shadow:0 0 6px var(--ui-success);animation:breathe 2.4s ease-in-out infinite}
        @keyframes breathe{50%{opacity:.45}}
        @media (prefers-reduced-motion:reduce){.live-dot{animation:none}}
        .tabular{font-variant-numeric:tabular-nums lining-nums}

        .title-screen{background:var(--grain),radial-gradient(ellipse 80% 70% at 50% 40%,light-dark(#efe2c4,#1d2a33),light-dark(#b89a68,#07090c) 80%)}
        .title-card .crest{width:64px;height:64px;align-self:center}
        .title-card .display{text-align:center;font-size:clamp(36px,11vw,48px);line-height:1}
        .tagline{text-align:center}
        .title-wrap{width:min(480px,calc(100vw - 24px));margin-inline:auto}
        .alliance-pick{flex:1;padding-inline:10px}
        .shield{color:var(--tint);--icon:var(--icon-heraldry)}
        .alliance-pick.selected{--hw-bg:color-mix(in oklab,var(--tint) 30%,var(--ui-surface-subtle));--edge:var(--tint);color:var(--ui-ink)}
        .alliance-pick.selected::before{inset:2px}
        """;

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
