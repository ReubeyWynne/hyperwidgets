namespace Site;

public static class SiteUi
{
    public static ColorToken TokKeyword { get; } = new("site-tok-kw");
    public static ColorToken TokString { get; } = new("site-tok-str");
    public static ColorToken TokComment { get; } = new("site-tok-cmt");
    public static ColorToken TokType { get; } = new("site-tok-type");

    public static ThemeData AppTheme { get; } = Drafting.Theme
        .With(TokKeyword, "#0b5c56", "#5eead4")
        .With(TokString, "#9a3412", "#fdba74")
        .With(TokComment, "#4b5563", "#9ca3af")
        .With(TokType, "#1d4ed8", "#93c5fd");

    public static ThemeData WarmScoped { get; } = (AppTheme with { Name = "warm" })
        .With(Colors.Accent, "#c2410c", "#fb923c")
        .With(Tokens.PanelStyle, "ruled");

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

    public const string Css = """
        .site-brand{color:var(--hw-ink);font-weight:600;text-decoration:none}
        .site-header-link{flex-direction:row;align-items:center;min-height:max(var(--ui-control-h),var(--ui-hit));
          padding:0 var(--ui-control-px);border-radius:var(--hw-radius-md);color:var(--ui-ink-muted);font-weight:500;
          transition:background-color 110ms ease,color 110ms ease}
        .site-header-link:hover{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .site-lead{font-size:clamp(1rem,1.5vi,1.125rem);color:var(--ui-ink-muted);max-inline-size:62ch;line-height:1.55}
        .site-nav-group{padding:14px 10px 4px}
        .site-code{display:block;inline-size:100%;max-inline-size:100%;margin:0;padding:14px 16px;overflow-x:auto;
          background:var(--ui-surface-subtle);border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);
          font-family:var(--ui-font-mono);font-size:.8125rem;line-height:1.58;color:var(--hw-ink)}
        .site-code > code{display:block;white-space:pre;font-family:inherit}
        .site-code .hw-t{display:inline;font-family:inherit;font-size:inherit;line-height:inherit}
        .tok-kw{color:var(--site-tok-kw);font-weight:600}
        .tok-str{color:var(--site-tok-str)}
        .tok-cmt{color:var(--site-tok-cmt)}
        .tok-type{color:var(--site-tok-type)}

        .site-metric{padding:12px 0;border-top:1px solid var(--ui-border)}
        .site-metric-value{font-size:clamp(1.25rem,2vi,1.625rem);font-weight:700;letter-spacing:-.02em;color:var(--hw-ink)}
        .site-metric-label{font-size:var(--ui-small-size);font-weight:600;color:var(--ui-ink-muted)}

        .site-guide-item{padding:12px 8px;border-top:1px solid var(--ui-border);
          transition:background-color 110ms ease}
        .site-guide-item:hover{background:var(--ui-surface-subtle)}
        .site-guide-title{font-weight:600;color:var(--hw-ink)}

        .site-doc-heading{scroll-margin-top:20px;margin-top:8px}
        .site-doc-prose > .hw-prose{max-inline-size:70ch;line-height:1.6}
        .hw-prose code{background:var(--ui-surface-subtle);padding:1px 5px;border:1px solid var(--ui-border);
          border-radius:var(--hw-radius-sm);font-size:.875em}
        .site-doc-list{padding-inline-start:20px;list-style:disc;gap:6px;align-self:stretch;max-inline-size:70ch}
        .site-doc-olist{padding-inline-start:20px;list-style:decimal;gap:6px;align-self:stretch;max-inline-size:70ch}
        .site-doc-list > li,.site-doc-olist > li{display:list-item;line-height:1.6}
        .site-doc-list > li > .hw-prose,.site-doc-olist > li > .hw-prose{display:inline}
        .site-doc-quote{border-inline-start:2px solid var(--ui-accent);padding:4px 0 4px 14px;color:var(--ui-ink-muted)}
        .site-table-scroll{border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:var(--ui-surface)}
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

        .site-toc{padding-inline-start:14px;border-inline-start:1px solid var(--ui-border)}
        .site-toc-link{padding:3px 0;font-size:var(--ui-small-size);color:var(--ui-ink-muted)}
        .site-toc-link:hover{color:var(--hw-ink);text-decoration:underline;text-underline-offset:.2em}

        .site-shot{display:block;inline-size:100%;max-inline-size:100%;block-size:auto;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md)}

        @container (max-width:540px){
          .site-header-link{display:none}
          .ui-shell-bar{gap:8px;padding-inline:10px}
        }

        @media (prefers-reduced-motion:reduce){
          .site-header-link,.site-guide-item{transition:none}
        }
        """;
}
