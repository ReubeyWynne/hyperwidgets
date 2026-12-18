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
        .With(Colors.Accent, "#c2410c", "#fb923c")
        .With(Tokens.PanelStyle, "ruled");

    public static ThemeData MonoRuledScoped { get; } = AppTheme.Named("blueprint")
        .With(Colors.Accent, "#1d4ed8", "#93c5fd")
        .With(Tokens.LabelStyle, "mono")
        .With(Tokens.PanelStyle, "ruled");
    // end excerpt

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
        .site-brand-row{gap:8px}
        .site-brand-name{font-size:var(--ui-title-size);font-weight:var(--ui-title-weight)}
        .site-actions-row{gap:8px}
        .site-version{font-family:var(--ui-font-mono);font-size:var(--ui-small-size);color:var(--ui-ink-muted);
          padding:1px 6px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);background:var(--ui-surface-subtle)}
        .site-header-link{flex-direction:row;align-items:center;min-height:max(var(--ui-control-h),var(--ui-hit));
          padding:0 var(--ui-control-px);border-radius:var(--hw-radius-md);color:var(--ui-ink-muted);font-weight:500;
          transition:background-color 110ms ease,color 110ms ease}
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
          white-space:nowrap;cursor:pointer;transition:background-color 110ms ease,border-color 110ms ease}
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
          transition:background-color 110ms ease}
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
          font-size:var(--ui-small-size);color:var(--ui-ink-muted);transition:color 110ms ease,border-color 110ms ease}
        .site-toc-sub{padding-inline-start:20px}
        .site-toc-link:hover,.site-toc-link:focus-visible{color:var(--hw-ink);text-decoration:underline;text-underline-offset:.2em}
        .site-toc-link[aria-current=location]{color:var(--hw-ink);font-weight:600;border-inline-start-color:var(--ui-accent)}

        .site-search-dialog{width:min(680px,calc(100vw - 24px))}
        .site-search-results{max-block-size:min(44dvh,340px);overflow-y:auto}
        .site-search-hit{padding:10px 8px;border-top:1px solid var(--ui-border);align-self:stretch;
          transition:background-color 110ms ease}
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
          white-space:nowrap;cursor:pointer;text-decoration:none;transition:background-color 110ms ease,border-color 110ms ease}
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
