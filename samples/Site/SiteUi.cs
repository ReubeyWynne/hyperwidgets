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

    public static ThemeData AppTheme { get; } = Drafting.Theme
        .With(TokKeyword, "#0b5c56", "#5eead4")
        .With(TokString, "#9a3412", "#fdba74")
        .With(TokComment, "#4b5563", "#9ca3af")
        .With(TokType, "#1d4ed8", "#93c5fd")
        .With(TokNum, "#155e75", "#67e8f9")
        .With(TokAttr, "#0b5c56", "#5eead4");

    // excerpt: scoped-themes
    public static ThemeData WarmScoped { get; } = AppTheme.Named("warm")
        .With(MotionStyles.Relaxed)
        .With(Colors.Accent, "#c2410c", "#fb923c")
        .With(Tokens.PanelStyle, "ruled");

    public static ThemeData MonoRuledScoped { get; } = AppTheme.Named("blueprint")
        .With(MotionStyles.Mechanical)
        .With(Colors.Accent, "#1d4ed8", "#93c5fd")
        .With(Tokens.LabelStyle, "mono")
        .With(Tokens.PanelStyle, "ruled");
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
        .With(Tokens.PanelStyle, "ruled")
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
        .With(Tokens.PanelStyle, "ruled")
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

    public static string Css { get; } = string.Join("\n", Profiles.Select(profile =>
        "[data-motion=" + profile.Values[MotionStyles.Profile] + "]{" +
        string.Join(";", profile.Values.OrderBy(pair => pair.Key.Name, StringComparer.Ordinal)
            .Select(pair => pair.Key.Property + ":" + pair.Value)) + "}")) + "\n" + """
        .site-brand{color:var(--hw-ink);font-weight:600;text-decoration:none}
        .site-brand-row{gap:8px}
        .site-brand-name{font-size:var(--ui-title-size);font-weight:var(--ui-title-weight)}
        .site-actions-row{gap:8px}
        .site-motion-demo{padding:14px 0;border-top:1px solid var(--ui-border)}
        .site-motion-switch input{appearance:none;width:40px;height:24px;padding:3px;border:0;border-radius:20px;
          background:var(--ui-ink-muted);cursor:pointer}
        .site-motion-switch input:checked{background:var(--ui-accent)}
        .site-motion-switch input::before{content:"";display:block;width:18px;height:18px;border-radius:50%;
          background:var(--ui-surface);translate:0 0}
        .site-motion-switch input:checked::before{translate:16px 0}
        @media(prefers-reduced-motion:no-preference){
          .site-motion-switch input::before{transition:translate var(--hw-motion-reposition,0ms)}
          .site-motion-reduced{display:none}
        }
        @media(forced-colors:active){.site-motion-switch input{appearance:auto}.site-motion-switch input::before{display:none}}
        .site-settings-dialog{transition:none;width:min(620px,calc(100vw - 24px));font-size:var(--hw-body-size);--ui-hit:0px}
        @media(pointer:coarse){.site-settings-dialog{--ui-hit:44px}}
        .site-settings-dialog:has(#site-preview[open]),#site-preview{opacity:0}
        .site-settings-dialog:has(#site-preview[open])::backdrop,#site-preview::backdrop{background:transparent}
        #site-preview{width:100%;height:100%;max-width:none;max-height:none}
        #site-preview>button{width:100%;height:100%;cursor:pointer}
        .site-settings-dialog>div{max-height:calc(100dvh - 36px)}
        .site-settings-dialog .ui-overlay-body{min-height:0;flex:1 1 auto;display:flex;padding:0}
        .site-settings-dialog :is(.ui-overlay-head,.ui-overlay-actions){flex:none}
        .site-settings-dialog .ui-overlay-actions>:first-child{margin-inline-end:auto}
        .site-skin-icon,.site-skin-alternate,.site-skin-tools[hidden]{display:none}
        .site-skin{flex:1 1 auto;min-height:0;min-width:0}
        .site-skin-tools{flex:none;flex-flow:row wrap;gap:8px;align-items:center;padding:12px 16px;border-bottom:1px solid var(--ui-border)}
        .site-skin-tools .site-skin-section{flex:1 1 190px;width:auto;min-width:0}
        .site-mode-btn[aria-pressed=true]{background:var(--ui-primary);color:var(--ui-on-primary)}
        .site-skin-panel{max-height:min(490px,62dvh);flex:0 1 auto;min-height:0;overflow:auto;overscroll-behavior:contain;padding:8px 16px}
        .site-skin-panel[hidden]{display:none}
        .site-skin-panel>*{flex-shrink:0}
        .site-skin-row{display:grid;grid-template-columns:minmax(0,1fr) repeat(2,minmax(0,22%)) max(32px,var(--ui-hit));
          align-items:center;gap:8px;padding:5px 0}
        .site-skin-row+.site-skin-row{border-top:1px solid var(--ui-border)}
        .site-skin-row .ui-field{width:100%;min-width:0}
        .site-skin-single .ui-field{grid-column:2/4}
        .site-skin-pixels{position:relative}
        .site-skin-pixels input{padding-inline-end:36px}
        .site-skin-pixels::after{content:"px";position:absolute;right:calc(max(32px,var(--ui-hit)) + 18px);
          color:var(--ui-ink-muted);pointer-events:none}
        .site-skin-columns{color:var(--ui-ink-muted);font-weight:600}
        .site-skin-clear:disabled{visibility:hidden}
        .site-skin input[type=color]{padding:2px 4px;cursor:pointer}
        .site-skin-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));padding-block:8px}
        .site-skin-card{height:auto;min-height:0;padding:0;white-space:normal;text-align:start;align-items:stretch}
        .site-skin-face{width:100%;padding:14px;background:var(--ui-surface);color:var(--hw-ink);
          font-family:var(--hw-font-family);border-radius:var(--hw-radius-md)}
        .site-skin-card[aria-pressed=true]{outline:2px solid var(--ui-accent);outline-offset:2px}
        .site-skin-code{display:block;white-space:pre-wrap;overflow-wrap:anywhere;padding-block:8px;font-size:var(--ui-small-size)}
        @media(max-width:540px){
          .site-skin-tools,.site-settings-dialog .ui-overlay-actions{padding:8px 10px}
          .site-skin-tools .site-skin-section{flex-basis:100%}
          .site-skin-row{gap:4px;padding:3px 0}
          .site-skin-panel{padding:6px 10px}
          .site-skin-row .ui-select{padding-inline-start:6px;padding-inline-end:24px}
          .site-skin-face{padding:10px}
          .site-skin-face .hw-t:nth-child(2){display:none}
          .site-settings-dialog .ui-overlay-actions{gap:4px;flex-wrap:wrap}
          .site-settings-dialog .ui-overlay-actions .ui-btn{padding:0;min-width:44px;min-height:44px}
          .site-settings-dialog .ui-overlay-actions .hw-t{display:none}
          .site-skin-icon{display:block}
          :is(.site-skin-toggle[aria-expanded=true],.site-skin-copy[data-copied]) .site-skin-icon{display:none}
          :is(.site-skin-toggle[aria-expanded=true],.site-skin-copy[data-copied]) .site-skin-alternate{display:block}
        }
        .site-version{font-family:var(--ui-font-mono);font-size:var(--ui-small-size);color:var(--ui-ink-muted);
          padding:1px 6px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);background:var(--ui-surface-subtle)}
        .site-header-link{flex-direction:row;align-items:center;min-height:max(var(--ui-control-h),var(--ui-hit));
          padding:0 var(--ui-control-px);border-radius:var(--hw-radius-md);color:var(--ui-ink-muted);font-weight:500;
          transition:background-color var(--hw-motion-hover,0ms),color var(--hw-motion-hover,0ms)}
        .site-header-link:hover{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .site-search-trigger{gap:8px}
        .site-kbd{font-family:var(--ui-font-mono);font-size:var(--ui-small-size);color:var(--ui-ink-muted);
          padding:0 5px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);background:var(--ui-surface-subtle)}

        .site-lead{font-size:clamp(1rem,1.5vi,1.125rem);color:var(--ui-ink-muted);max-inline-size:62ch;line-height:1.55}
        .site-breadcrumbs{flex-direction:row;flex-wrap:wrap;align-items:center;gap:6px;font-size:var(--ui-small-size);color:var(--ui-ink-muted)}
        .site-breadcrumbs a{color:var(--ui-ink-muted);text-decoration:none}
        .site-breadcrumbs a:hover,.site-breadcrumbs a:focus-visible{color:var(--hw-ink);text-decoration:underline;text-underline-offset:.2em}

        .site-code-wrap{inline-size:100%;max-inline-size:100%;min-inline-size:0;border:1px solid var(--ui-border);
          border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle);overflow:hidden}
        .site-code-bar{flex-direction:row;flex-wrap:wrap;align-items:center;justify-content:space-between;align-self:stretch;gap:4px 8px;
          padding:5px 12px;border-bottom:1px solid var(--ui-border);background:var(--ui-surface)}
        .site-code-title{overflow-wrap:anywhere;font-family:var(--ui-font-mono);font-size:var(--ui-small-size);font-weight:600;color:var(--hw-ink)}
        .site-code-lang{font-size:var(--ui-small-size);font-weight:500;color:var(--ui-ink-muted)}
        .site-copy-btn{display:inline-flex;flex-direction:row;align-items:center;justify-content:center;gap:5px;
          min-height:max(26px,var(--ui-hit));padding:0 9px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);
          background:transparent;color:var(--hw-ink);font-family:inherit;font-size:var(--ui-small-size);font-weight:500;
          white-space:nowrap;cursor:pointer;transition:background-color var(--hw-motion-hover,0ms),border-color var(--hw-motion-hover,0ms)}
        .site-copy-btn:hover{background:var(--ui-surface-subtle);border-color:var(--ui-border-strong)}
        .site-copy-btn:focus-visible{outline:2px solid var(--hw-focus);outline-offset:2px}
        .site-code{display:block;inline-size:100%;max-inline-size:100%;min-inline-size:0;margin:0;padding:14px 16px;overflow-x:auto;
          background:transparent;border:0;font-family:var(--ui-font-mono);font-size:.8125rem;line-height:1.58;color:var(--hw-ink)}
        .site-code > code{display:block;white-space:pre;font-family:inherit}
        .site-code .hw-t,.site-sig-code .hw-t{display:inline;font-family:inherit;font-size:inherit;line-height:inherit}
        .tok-kw{color:var(--site-tok-kw);font-weight:600}
        .tok-str{color:var(--site-tok-str)}
        .tok-cmt{color:var(--site-tok-cmt)}
        .tok-type{color:var(--site-tok-type)}
        .tok-num{color:var(--site-tok-num)}
        .tok-attr{color:var(--site-tok-attr)}

        .site-metric{padding:12px 0;border-top:1px solid var(--ui-border)}
        .site-metric-value{font-size:clamp(1.25rem,2vi,1.625rem);font-weight:700;letter-spacing:-.02em;color:var(--hw-ink)}
        .site-metric-label{font-size:var(--ui-small-size);font-weight:600;color:var(--ui-ink-muted)}

        .site-guide-item{padding:12px 8px;border-top:1px solid var(--ui-border);
          transition:background-color var(--hw-motion-hover,0ms)}
        .site-guide-item:hover{background:var(--ui-surface-subtle)}
        .site-guide-title{font-weight:600;color:var(--hw-ink)}
        .site-guide-icon{color:var(--ui-accent)}

        .site-heading-row{flex-direction:row;align-items:baseline;gap:8px;scroll-margin-top:20px;margin-top:10px;
          min-inline-size:0;max-inline-size:100%}
        .site-heading-row > .ui-heading{min-inline-size:0;overflow-wrap:anywhere}
        .site-doc-heading{scroll-margin-top:20px;margin-top:10px}
        .site-anchor{color:var(--ui-ink-muted);font-weight:500;text-decoration:none;padding:2px 6px;border-radius:var(--hw-radius-sm)}
        .site-anchor:hover,.site-anchor:focus-visible{color:var(--hw-ink);text-decoration:underline;text-underline-offset:.2em}

        .site-doc-prose{min-inline-size:0;max-inline-size:100%}
        .site-doc-prose > .hw-prose{max-inline-size:70ch;line-height:1.6}
        .hw-prose code{background:var(--ui-surface-subtle);padding:1px 5px;border:1px solid var(--ui-border);
          border-radius:var(--hw-radius-sm);font-size:.875em;overflow-wrap:anywhere}
        .site-doc-list,.site-doc-olist{padding-inline-start:20px;gap:6px;align-self:stretch;max-inline-size:70ch;min-inline-size:0}
        .site-doc-list{list-style:disc}
        .site-doc-olist{list-style:decimal}
        .site-doc-list > li,.site-doc-olist > li{display:list-item;line-height:1.6;min-inline-size:0}
        .site-doc-list > li > .hw-prose,.site-doc-olist > li > .hw-prose{display:inline}
        .site-doc-quote{padding:4px 0;color:var(--ui-ink-muted);font-style:italic}
        .site-table-scroll{align-self:stretch;inline-size:100%;max-inline-size:100%;min-inline-size:0;
          border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:var(--ui-surface)}
        .site-doc-table{display:table;min-inline-size:100%;inline-size:auto;border-collapse:collapse;font-size:var(--ui-small-size);margin:0}
        .site-doc-table > thead{display:table-header-group}
        .site-doc-table > tbody{display:table-row-group}
        .site-doc-table > caption{display:table-caption;padding:10px 12px;text-align:start;font-weight:600;
          color:var(--ui-ink-muted);border-bottom:1px solid var(--ui-border)}
        .site-doc-table tr{display:table-row;border-bottom:1px solid var(--ui-border)}
        .site-doc-table > tbody > tr:last-child{border-bottom:0}
        .site-doc-table > thead > tr{border-bottom:1px solid var(--ui-border-strong);background:var(--ui-surface-subtle)}
        .site-doc-table th,.site-doc-table td{display:table-cell;padding:8px 12px;text-align:start;vertical-align:top}
        .site-doc-table th{font-weight:600;color:var(--hw-ink);white-space:nowrap}
        .site-doc-table td :where(p,span.hw-t){display:inline}
        .site-doc-table code{font-family:var(--ui-font-mono);font-size:.875em}
        .site-doc-img{display:block;max-inline-size:100%;block-size:auto;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md)}

        .site-toc-wrap{position:sticky;top:20px;align-self:start;max-block-size:calc(100dvh - 88px);overflow-y:auto;min-inline-size:0}
        .site-toc{padding-inline-start:12px;border-inline-start:1px solid var(--ui-border)}
        .site-toc-link{padding:4px 0 4px 8px;border-inline-start:2px solid transparent;margin-inline-start:-13px;
          font-size:var(--ui-small-size);color:var(--ui-ink-muted);transition:color var(--hw-motion-hover,0ms),border-color var(--hw-motion-hover,0ms)}
        .site-toc-sub{padding-inline-start:20px}
        .site-toc-link:hover,.site-toc-link:focus-visible{color:var(--hw-ink);text-decoration:underline;text-underline-offset:.2em}
        .site-toc-link[aria-current=location]{color:var(--hw-ink);font-weight:600;border-inline-start-color:var(--ui-accent)}

        .site-search-dialog{width:min(680px,calc(100vw - 24px))}
        .site-search-results{max-block-size:min(44dvh,340px);overflow-y:auto}
        .site-search-hit{padding:10px 8px;border-top:1px solid var(--ui-border);align-self:stretch;
          transition:background-color var(--hw-motion-hover,0ms)}
        .site-search-hit:hover{background:var(--ui-surface-subtle)}
        .site-search-hit-title{font-weight:600;color:var(--hw-ink)}
        .site-search-hit-meta{font-size:var(--ui-small-size);color:var(--ui-ink-muted)}

        .site-api-type{padding-top:14px;border-top:1px solid var(--ui-border);scroll-margin-top:20px;min-inline-size:0;max-inline-size:100%}
        .site-api-cat{padding:3px 0;font-size:var(--ui-small-size);color:var(--ui-ink-muted);text-align:start}
        .site-api-chip{min-height:36px;padding-inline:10px;font-size:var(--ui-small-size)}
        .site-api-cat:hover{color:var(--hw-ink);text-decoration:underline;text-underline-offset:.2em}
        .site-api-cat[aria-pressed=true]{color:var(--hw-ink);font-weight:600}

        .site-doc-meta{flex-direction:row;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px 14px;
          padding-bottom:10px;border-bottom:1px solid var(--ui-border)}
        .site-meta-action{display:inline-flex;flex-direction:row;align-items:center;justify-content:center;gap:5px;min-height:var(--ui-hit);
          padding:0 10px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);
          background:transparent;color:var(--hw-ink);font-family:inherit;font-size:var(--ui-small-size);font-weight:500;
          white-space:nowrap;cursor:pointer;text-decoration:none;transition:background-color var(--hw-motion-hover,0ms),border-color var(--hw-motion-hover,0ms)}
        .site-meta-action:hover{background:var(--ui-surface-subtle);border-color:var(--ui-border-strong)}
        .site-callout{--callout:var(--ui-ink-muted);padding:12px 16px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);
          background:var(--ui-surface-subtle);align-self:stretch;max-inline-size:70ch}
        .site-callout-title{font-size:var(--ui-small-size);font-weight:600;color:var(--hw-ink)}
        .site-callout-title::before{content:"";display:inline-block;inline-size:.5em;block-size:.5em;margin-inline-end:.5em;
          border-radius:50%;background:var(--callout);vertical-align:.05em}
        .site-callout-tip{--callout:var(--ui-success)}
        .site-callout-warning{--callout:var(--ui-warning)}
        .site-callout-important{--callout:var(--ui-accent)}
        .site-doc-sublist{list-style:circle;padding-inline-start:20px;margin-top:4px;gap:4px;align-self:stretch}
        .site-doc-sublist > li{display:list-item;line-height:1.55;min-inline-size:0}
        .site-doc-sublist > li > .hw-prose{display:inline}
        .site-hl,.site-hl .hw-t{display:inline;font-family:inherit;font-size:inherit;line-height:inherit;font-weight:inherit;color:inherit}
        .site-mark{display:inline;background:color-mix(in oklab,var(--ui-accent) 18%,var(--ui-surface));color:var(--hw-ink);
          padding:0 2px;border-radius:3px;font-weight:600}
        .site-search-hit[data-selected="true"]{background:var(--ui-surface-subtle);outline:2px solid var(--hw-focus);outline-offset:-2px}
        .site-search-hit-snippet{color:var(--ui-ink-muted);font-size:var(--ui-body-size);line-height:1.45}
        .site-search-hints{flex-direction:row;flex-wrap:wrap;align-items:center;gap:10px 16px;padding-top:8px;
          border-top:1px solid var(--ui-border);font-size:var(--ui-small-size);color:var(--ui-ink-muted)}
        .site-api-summary{color:var(--hw-ink);line-height:1.55;max-inline-size:70ch}
        .site-api-remarks{color:var(--ui-ink-muted);font-size:var(--ui-small-size);line-height:1.5;max-inline-size:70ch}
        .site-api-members{gap:0;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:var(--ui-surface);overflow:hidden}
        .site-api-member-row{padding:10px 14px;border-bottom:1px solid var(--ui-border);gap:5px}
        .site-api-member-row:last-child{border-bottom:0}
        .site-api-member-row{scroll-margin-top:20px}
        .site-api-member-row:target{background:var(--ui-surface-subtle);box-shadow:inset 3px 0 0 var(--ui-accent)}
        .site-api-member-row .site-anchor{padding-block:0}
        .site-api-member-guide{align-self:flex-start;font-size:var(--ui-small-size);padding-inline-start:0}
        .site-api-lazy{min-block-size:3rem;flex-wrap:wrap;border:1px dashed var(--ui-border);border-radius:var(--hw-radius-md);padding:10px 14px;scroll-margin-top:20px}
        .site-api-kind{display:inline-flex;align-items:center;padding:1px 7px;border:1px solid var(--ui-border);
          border-radius:var(--hw-radius-sm);font-size:var(--ui-small-size);color:var(--ui-ink-muted);background:var(--ui-surface-subtle)}
        .site-sig-code{display:block;flex:1 1 18rem;min-inline-size:0;max-inline-size:100%;font-family:var(--ui-font-mono);
          font-size:var(--ui-small-size);line-height:1.45;white-space:pre-wrap;overflow-wrap:anywhere;background:transparent;padding:0;color:var(--hw-ink)}
        .site-api-member-summary{color:var(--ui-ink-muted);line-height:1.5;max-inline-size:70ch}
        .site-api-details{display:block;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle);padding:8px 12px}
        .site-api-details > summary{display:list-item;cursor:pointer;font-size:var(--ui-small-size);font-weight:500;color:var(--hw-ink);list-style-position:inside}
        .site-api-details > summary > .hw-t{display:inline}
        .site-api-details[open] > summary{margin-bottom:10px}
        .site-toc-group{gap:2px;margin-top:8px}
        .site-toc-group:first-child{margin-top:0}
        .site-toc-group-label{font-size:var(--ui-small-size);font-weight:600;color:var(--ui-ink-muted);padding:4px 8px 2px}
        .site-showcase-card{padding-top:14px;border-top:1px solid var(--ui-border);gap:10px}

        .site-preview-active{border-color:var(--ui-accent);background:var(--ui-accent-soft)}
        .site-lab-box{padding:8px 12px;border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-md);background:var(--ui-surface)}
        .site-lab-accent{padding:8px 12px;border:1px solid var(--ui-accent);border-radius:var(--hw-radius-md);background:var(--ui-accent-soft)}
        .site-lab-badge{padding:4px 10px;border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-sm);
          background:var(--ui-surface);color:var(--hw-ink);font-size:var(--ui-small-size);font-weight:500}
        .site-lab-error{padding:12px 14px;border:1px solid var(--ui-danger);border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle)}
        .site-doc-footer{padding-top:12px}
        .site-doc-footer,.site-doc-footer > *{min-inline-size:0;max-inline-size:100%}
        .site-doc-footer .site-meta-action{white-space:normal;text-align:center}
        .site-footer{margin-top:32px;padding-top:16px;border-top:1px solid var(--ui-border)}
        .site-shot{display:block;inline-size:100%;max-inline-size:100%;block-size:auto;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md)}
        .site-body-pad{padding:var(--hw-space-lg)}
        .site-body-inner:has(.site-doc-wide){max-width:none !important}
        .site-outline-compact{display:none;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle);padding:0 12px}
        .site-outline-compact[open]{padding-block-end:8px}
        .site-outline-compact > summary{display:list-item;align-content:center;cursor:pointer;font-weight:500;color:var(--hw-ink);list-style-position:inside;min-block-size:var(--ui-hit)}
        .site-outline-compact > summary > .hw-t{display:inline}
        .site-outline-compact[open] > summary{margin-bottom:8px}
        .site-outline-compact > .site-toc{max-block-size:min(50dvh,24rem);overflow-y:auto}
        .site-back-outline{display:none}
        .site-sr{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}

        .site-nav-heading{display:block;font-size:.6875rem;font-weight:600;letter-spacing:.08em;text-transform:uppercase;color:var(--ui-ink-muted)}
        .ui-shell-nav :has(> .site-nav-heading){margin-block-start:8px;border-block-start:1px solid var(--ui-border)}
        @container (max-width:899px){
          .ui-shell-nav{width:min(264px,78vw);padding-block:8px}
          .ui-shell-nav .ui-nav-item{min-height:40px;padding-inline:12px}
          .ui-shell-nav .ui-nav-item:is(:hover,[aria-current=page]){border-radius:var(--hw-radius-sm)}
        }

        @container (max-width:640px){
          .site-header-link,.site-version,.site-kbd{display:none}
          .ui-shell-bar{gap:4px;padding-inline:6px}
          .ui-shell-bar .ui-btn{font-size:var(--ui-small-size);padding-inline:6px}
          .site-brand-row{gap:5px}
          .site-brand-name{font-size:var(--ui-small-size);font-weight:600}
          .site-actions-row,.ui-shell-actions{gap:4px}
          .site-body-pad{padding:var(--hw-space-md)}
          .site-toc-wrap{position:static;max-block-size:none}
        }
        @container (max-width:719px){
          .site-outline-compact{display:block}
          .site-doc-wide:has(#doc-outline) .site-back-outline{display:inline-flex}
          .site-toc-wrap{display:none}
        }
        @container (max-width:420px){
          .site-brand-name,.site-search-trigger .hw-t{display:none}
          .ui-shell-bar .ui-btn{padding-inline:4px}
          .site-search-trigger{flex:none;min-inline-size:max(var(--ui-control-h),var(--ui-hit));justify-content:center}
        }

        @media (prefers-reduced-motion:reduce){
          .site-header-link,.site-guide-item,.site-copy-btn,.site-meta-action,.site-toc-link,.site-search-hit{transition:none}
        }
        """;

    public const string Script = """
        (() => {
          // The settings dialog. A theme is a class on <html> that sets every token, and the token editor adds inline
          // custom properties on <html>. The choice lives in localStorage and applies before the first paint.
          const KEY = 'site-skin';
          const html = document.documentElement;
          const themes = ['soft', 'terminal', 'editorial', 'warm', 'blueprint'];
          const load = () => { try { return JSON.parse(localStorage.getItem(KEY)) ?? {}; } catch { return {}; } };
          const save = s => { try { localStorage.setItem(KEY, JSON.stringify(s)); } catch {} };
          let applied = [];
          let state = load();

          const apply = () => {
            for (const c of [...html.classList]) if (c.startsWith('hw-t-')) html.classList.remove(c);
            if (themes.includes(state.theme)) html.classList.add('hw-t-' + state.theme);
            for (const p of applied) html.style.removeProperty(p);
            const profile = state.vars?.['--ui-motion-style'];
            if (profile) html.dataset.motion = profile;
            else delete html.dataset.motion;
            applied = Object.keys(state.vars ?? {});
            for (const [p, v] of Object.entries(state.vars ?? {})) html.style.setProperty(p, Array.isArray(v) ? `light-dark(${v.join(',')})` : v);
          };

          const editor = () => document.getElementById('site-settings');
          const csharp = () => {
            const vars = state.vars ?? {};
            const preset = themes.includes(state.theme) ? state.theme : null;
            const base = preset ?? 'Drafting.Theme';
            const lines = [];
            if (preset) {
              const card = editor().querySelector(`[data-skin="${preset}"]`);
              lines.push(`var ${preset} = ${card.dataset.definition};`);
              if (!Object.keys(vars).length) return lines[0];
              lines.push('');
            }
            lines.push(`var mine = ${base}.Named("mine")`);
            for (const row of editor().querySelectorAll('[data-member]')) {
              const member = row.dataset.member;
              const input = row.querySelector('[data-skin-var]');
              const name = input.dataset.skinVar;
              const value = vars[name];
              if (name === '--ui-motion-style') {
                if (value && [...input.options].some(o => o.value === value)) lines.push(`    .With(MotionStyles.${value})`);
                continue;
              }
              let args;
              if (input.dataset.part) {
                const size = vars[name + '-size'];
                const weight = vars[name + '-weight'];
                if (!size && !weight) continue;
                const original = `${base}.Text[${member}]`;
                args = (size ? `Length.Px(${parseFloat(size)})` : original + '.Size')
                  + ', ' + (weight ? 'FontWeight.W' + weight : original + '.Weight');
              } else if (Array.isArray(value)) {
                args = value.map(v => JSON.stringify(v)).join(', ');
              } else if (value) {
                args = input.type === 'number' ? `Length.Px(${parseFloat(value)})` : JSON.stringify(value);
              } else continue;
              lines.push(`    .With(${member}, ${args})`);
            }
            return lines.join('\n') + ';';
          };

          const token = name => getComputedStyle(html).getPropertyValue(name).trim();
          const property = el => el.dataset.skinVar + (el.dataset.part ?? '');
          const renderPanel = () => {
            const dialog = editor();
            dialog.dataset.motion = token('--ui-motion-style');
            const showingCode = dialog.querySelector('.site-skin-toggle').getAttribute('aria-expanded') === 'true';
            dialog.querySelector('.site-skin-tools').hidden = showingCode;
            const section = showingCode ? 'C#' : dialog.querySelector('.site-skin-section').value;
            const probe = document.createElement('i');
            probe.style.cssText = 'position:fixed;visibility:hidden;pointer-events:none;inset:0 auto auto 0';
            document.body.append(probe);
            const canvas = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
            const colour = (name, scheme) => {
              probe.style.colorScheme = scheme;
              probe.style.color = `var(${name})`;
              canvas.fillStyle = getComputedStyle(probe).color;
              canvas.fillRect(0, 0, 1, 1);
              const rgb = canvas.getImageData(0, 0, 1, 1).data;
              return '#' + [...rgb.slice(0, 3)].map(x => x.toString(16).padStart(2, '0')).join('');
            };
            for (const panel of dialog.querySelectorAll('[data-section]')) {
              panel.hidden = panel.dataset.section !== section;
              if (panel.hidden) continue;
              for (const row of panel.querySelectorAll('[data-member]')) {
                const inputs = [...row.querySelectorAll('[data-skin-var]')];
                const changed = inputs.some(el => state.vars?.[property(el)] != null);
                row.querySelector('.site-skin-clear').disabled = !changed;
                for (const el of inputs) {
                  if (el === document.activeElement && el.type !== 'color') continue;
                  const name = property(el);
                  if (el.type === 'color') {
                    el.value = colour(name, el.dataset.scheme);
                  } else if (el.type === 'number') {
                    probe.style.width = `var(${name})`;
                    el.value = Number(parseFloat(state.vars?.[name] ?? getComputedStyle(probe).width).toFixed(2));
                  } else {
                    el.value = name === '--ui-font-heading' && !state.vars?.[name] && state.theme !== 'editorial'
                      ? 'var(--hw-font-family)' : token(name);
                  }
                }
              }
            }
            probe.remove();
            dialog.querySelector('.site-skin-code').textContent = csharp();
          };

          const sync = () => {
            const dialog = editor();
            if (!dialog?.open) return;
            for (const el of dialog.querySelectorAll('[data-skin]'))
              el.setAttribute('aria-pressed', String((state.theme ?? 'drafting') === el.dataset.skin));
            for (const el of dialog.querySelectorAll('[data-mode]'))
              el.setAttribute('aria-pressed', String(el.dataset.mode === (html.dataset.theme ?? 'system')));
            renderPanel();
          };

          const commit = vars => {
            state = { ...state, vars };
            save(state);
            apply();
            sync();
          };

          document.addEventListener('input', ({ target: el }) => {
            if (el.matches('.site-skin-section')) return renderPanel();
            if (!el.matches('[data-skin-var]') || !el.value || !el.validity.valid) return;
            const name = property(el);
            const vars = { ...state.vars };
            if (el.type === 'color') {
              const row = el.closest('[data-member]');
              const previous = vars[name];
              const pair = [...row.querySelectorAll('input')].map(input =>
                input === el || !row.dataset.auto ? input.value : row.dataset.auto);
              if (Array.isArray(previous)) {
                const other = el.dataset.scheme === 'light' ? 1 : 0;
                pair[other] = previous[other];
              }
              vars[name] = pair;
            } else {
              vars[name] = el.type === 'number' ? el.valueAsNumber + 'px' : el.value;
            }
            commit(vars);
          });
          document.addEventListener('focusout', ({ target }) => {
            if (target.matches('[data-skin-var]') && (!target.value || !target.validity.valid)) sync();
          });
          document.addEventListener('click', ({ target }) => {
            const clear = target.closest('.site-skin-clear');
            if (!clear) return;
            const row = clear.closest('[data-member]');
            const vars = { ...state.vars };
            for (const el of row.querySelectorAll('[data-skin-var]')) delete vars[property(el)];
            commit(vars);
            row.querySelector('[data-skin-var]').focus();
          });

          const setLabel = (button, label) => {
            button.title = label;
            button.setAttribute('aria-label', label);
            button.querySelector('.hw-t').textContent = label;
          };
          let copyTimer;
          window.siteSkin = {
            toggleCode(show) {
              const button = editor().querySelector('.site-skin-toggle');
              show ??= button.getAttribute('aria-expanded') !== 'true';
              button.setAttribute('aria-expanded', String(show));
              setLabel(button, show ? 'Back to editor' : 'Show C#');
              renderPanel();
            },
            choose(name) {
              state = { theme: name === 'drafting' ? undefined : name };
              commit({});
            },
            reset() { this.choose('drafting'); },
            mode(next) {
              const meta = document.querySelector('meta[name=color-scheme]');
              if (next === 'system') {
                delete html.dataset.theme;
                document.cookie = 'hw-theme=; path=/; max-age=0; samesite=lax';
              } else {
                html.dataset.theme = next;
                document.cookie = `hw-theme=${next}; path=/; max-age=31536000; samesite=lax`;
              }
              if (meta) meta.content = next === 'system' ? 'light dark' : next;
              sync();
            },
            async copy() {
              const button = editor().querySelector('.site-skin-copy');
              clearTimeout(copyTimer);
              try {
                await navigator.clipboard.writeText(csharp());
                button.setAttribute('data-copied', '');
                setLabel(button, 'Copied');
              } catch {
                this.toggleCode(true);
                document.getSelection()?.selectAllChildren(editor().querySelector('.site-skin-code'));
                setLabel(button, 'Select code');
              }
              copyTimer = setTimeout(() => {
                button.removeAttribute('data-copied');
                setLabel(button, 'Copy C#');
              }, 1800);
            },
            sync,
          };

          apply();
          document.addEventListener('DOMContentLoaded', () => {
            const dialog = document.getElementById('site-settings');
            if (dialog) new MutationObserver(sync).observe(dialog, { attributes: true, attributeFilter: ['open'] });
            sync();
          });
        })();

        (() => {
          const setCopyFeedback = (btn, label, resetLabel, liveMsg) => {
            const txt = btn.querySelector('.site-copy-txt') ?? btn;
            txt.textContent = label;
            const live = btn.parentElement?.querySelector('.site-sr');
            if (live) live.textContent = liveMsg;
            clearTimeout(btn._t);
            btn._t = setTimeout(() => {
              txt.textContent = resetLabel;
              if (live) live.textContent = '';
            }, 1600);
          };

          // A member link such as #hyper-patch--widgets points inside a section that loads on demand.
          // Scrolling the placeholder into view starts that load, and the watcher then jumps to the member.
          const resolveMemberHash = () => {
            const id = decodeURIComponent(location.hash.slice(1));
            const cut = id.indexOf('--');
            if (cut < 1 || document.getElementById(id)) return;
            const holder = document.getElementById(id.slice(0, cut) + '-details');
            if (!holder?.hasAttribute('data-on-intersect__once')) return;
            const root = holder.parentElement ?? document.body;
            const watch = new MutationObserver(() => {
              const target = document.getElementById(id);
              if (!target) return;
              watch.disconnect();
              target.scrollIntoView();
            });
            watch.observe(root, { childList: true, subtree: true });
            setTimeout(() => watch.disconnect(), 15000);
            holder.scrollIntoView();
          };
          window.addEventListener('hashchange', resolveMemberHash);
          window.addEventListener('load', resolveMemberHash);

          document.addEventListener('click', e => {
            const copyBtn = e.target.closest?.('[data-copy]');
            if (copyBtn) {
              const code = copyBtn.getAttribute('data-copy') ?? '';
              navigator.clipboard?.writeText(code).catch(() => {});
              setCopyFeedback(copyBtn, 'Copied', 'Copy', 'Copied to clipboard');
              return;
            }
            const mdBtn = e.target.closest?.('[data-copy-url]');
            if (mdBtn) {
              const url = mdBtn.getAttribute('data-copy-url');
              if (url) {
                fetch(url)
                  .then(r => (r.ok ? r.text() : ''))
                  .then(text => { if (text) return navigator.clipboard?.writeText(text); })
                  .catch(() => {});
                setCopyFeedback(mdBtn, 'Copied Markdown', 'Copy Markdown', 'Copied Markdown to clipboard');
              }
              return;
            }
            const perm = e.target.closest?.('.site-heading-row a.site-anchor[href^="#"]');
            if (perm) {
              const href = perm.getAttribute('href');
              if (href) {
                const abs = new URL(href, location.href).href;
                navigator.clipboard?.writeText(abs).catch(() => {});
              }
              return;
            }
            const trigger = e.target.closest?.('[commandfor="site-search"]');
            if (trigger) {
              const focusInput = () => {
                const input = document.querySelector('#site-search input');
                if (input && document.getElementById('site-search')?.open) input.focus();
              };
              requestAnimationFrame(focusInput);
              setTimeout(focusInput, 40);
              return;
            }
            const searchLink = e.target.closest?.('#site-search a[href]');
            if (searchLink) {
              document.getElementById('site-search')?.close();
            }
          });

          document.addEventListener('keydown', e => {
            const dlg = document.getElementById('site-search');
            if (!(dlg instanceof HTMLDialogElement) || !dlg.open) return;

            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
              const hits = [...dlg.querySelectorAll('.site-search-hit')];
              if (hits.length > 0) {
                e.preventDefault();
                e.stopPropagation();
                const cur = hits.findIndex(el => el.getAttribute('data-selected') === 'true');
                if (cur >= 0) hits[cur].removeAttribute('data-selected');
                const next = e.key === 'ArrowDown'
                  ? (cur < hits.length - 1 ? cur + 1 : 0)
                  : (cur > 0 ? cur - 1 : hits.length - 1);
                hits[next].setAttribute('data-selected', 'true');
                hits[next].scrollIntoView({ block: 'nearest' });
              }
              return;
            }
            if (e.key === 'Enter' && document.activeElement instanceof HTMLInputElement && dlg.contains(document.activeElement)) {
              const selected = dlg.querySelector('.site-search-hit[data-selected="true"]');
              if (selected instanceof HTMLElement) {
                e.preventDefault();
                e.stopPropagation();
                selected.click();
              }
            }
          }, true);

          document.addEventListener('keydown', e => {
            if (e.defaultPrevented) return;
            const dlg = document.getElementById('site-search');
            const k = e.key.toLowerCase();
            const openShortcut = (e.ctrlKey || e.metaKey) && k === 'k';
            const slashShortcut = !e.ctrlKey && !e.metaKey && !e.altKey && e.key === '/';
            if (!openShortcut && !slashShortcut) return;
            const target = e.target;
            if (slashShortcut && target instanceof HTMLElement &&
                (target.matches('input,textarea,select') || target.isContentEditable)) return;
            if (!(dlg instanceof HTMLDialogElement)) return;
            e.preventDefault();
            if (!dlg.open) dlg.showModal();
            dlg.querySelector('input')?.focus();
          });

          let lastPath = location.pathname;
          const origPush = history.pushState.bind(history);
          history.pushState = (state, title, url) => {
            const res = origPush(state, title, url);
            if (location.pathname !== lastPath) {
              lastPath = location.pathname;
              if (!location.hash) {
                const body = document.querySelector('.ui-shell-body');
                if (body) body.scrollTop = 0;
              }
            }
            requestAnimationFrame(syncToc);
            return res;
          };
          window.addEventListener('popstate', () => {
            lastPath = location.pathname;
            requestAnimationFrame(syncToc);
          });

          let raf = 0;
          const syncToc = () => {
            raf = 0;
            const links = [...document.querySelectorAll('.site-toc a[href^="#"]')];
            if (links.length === 0) return;
            const headings = [...document.querySelectorAll('.site-doc-heading[id], .site-heading-row[id]')];
            if (headings.length === 0) return;
            const bodyTop = document.querySelector('.ui-shell-body')?.getBoundingClientRect().top ?? 0;
            let active = headings[0].id;
            for (const h of headings) {
              if (h.getBoundingClientRect().top <= bodyTop + 96) active = h.id;
              else break;
            }
            for (const a of links) {
              if (a.getAttribute('href') === '#' + active) a.setAttribute('aria-current', 'location');
              else a.removeAttribute('aria-current');
            }
          };

          document.addEventListener('scroll', () => {
            if (!raf) raf = requestAnimationFrame(syncToc);
          }, { capture: true, passive: true });
          if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', syncToc);
          else syncToc();
        })();
        """;
}
