namespace Hyper.UI;

/// <summary>
/// The kit's component styles, in <c>@layer hw.components</c>. Every colour, size and structural choice is a token,
/// so a scoped theme restyles a subtree without new rules. Components set the bridge properties, such as
/// <c>--hw-bg</c>, instead of the properties themselves, so an explicit widget argument still wins over the kit.
/// </summary>
internal static class KitCss
{
    public const string Components = """
        :where(html){--ui-hit:0px}
        @media (pointer:coarse){:where(html){--ui-hit:var(--ui-touch-target)}}
        .ui-compact{--ui-control-h:28px;--ui-control-px:10px;--ui-card-pad:10px}
        .ui-comfortable{--ui-control-h:40px;--ui-control-px:16px;--ui-card-pad:18px}

        .ui-heading{font-family:var(--ui-font-heading);letter-spacing:-.02em;line-height:1.15}
        .ui-mono{font-family:var(--ui-font-mono);font-variant-numeric:tabular-nums}
        .ui-label{font-size:12px;font-weight:600;color:var(--ui-ink-muted);line-height:1.3}
        @container style(--ui-label: mono){.ui-label{font-family:var(--ui-font-mono);font-size:11px;font-weight:500;
          letter-spacing:.06em;text-transform:uppercase}}
        .ui-rule{align-self:stretch;height:0;border-top:1px solid var(--ui-border)}

        .ui-btn{flex-direction:row;align-items:center;justify-content:center;gap:6px;white-space:nowrap;
          min-height:max(var(--ui-control-h),var(--ui-hit));padding:0 var(--ui-control-px);
          border:1px solid transparent;border-radius:var(--hw-radius-md);font-weight:500;
          --hw-bg:var(--ui-primary);background:var(--hw-bg);color:var(--ui-on-primary);
          transition:background-color 110ms ease,border-color 110ms ease,translate 70ms ease;touch-action:manipulation}
        .ui-btn > *{align-self:center}
        .ui-btn:hover{background:color-mix(in oklab,var(--hw-bg) 86%,var(--hw-canvas))}
        .ui-btn:active:not(:disabled){translate:0 .5px}
        .ui-btn.ui-accent{--hw-bg:var(--ui-accent);color:var(--ui-on-accent)}
        .ui-btn.ui-outline{--hw-bg:var(--ui-surface);color:var(--hw-ink);border-color:var(--ui-border-strong)}
        .ui-btn.ui-outline:hover{background:var(--ui-surface-subtle)}
        .ui-btn.ui-ghost{--hw-bg:transparent;color:var(--ui-ink-muted)}
        .ui-btn.ui-ghost:hover{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .ui-btn.ui-danger{--hw-bg:transparent;color:var(--ui-danger);border-color:color-mix(in oklab,var(--ui-danger) 40%,transparent)}
        .ui-btn.ui-danger:hover{background:color-mix(in oklab,var(--ui-danger) 10%,transparent);border-color:var(--ui-danger)}
        .ui-btn:disabled{opacity:.4}

        .ui-field{min-height:max(var(--ui-control-h),var(--ui-hit));padding:0 10px;border:1px solid var(--ui-border-strong);
          border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle);color:var(--hw-ink);font-size:max(1rem,var(--hw-body-size))}
        @media (pointer:fine){.ui-field{font-size:inherit}}
        .ui-field::placeholder{color:var(--ui-ink-subtle)}
        .ui-field:focus-visible{outline:2px solid var(--ui-accent);outline-offset:-1px;border-color:var(--ui-accent)}
        .ui-field[aria-invalid=true]{border-color:var(--ui-danger)}
        .ui-check{gap:8px;min-height:max(24px,var(--ui-hit));cursor:pointer;accent-color:var(--ui-accent)}
        .ui-check input{width:16px;height:16px;margin:0}
        .ui-hint{font-size:var(--ui-small-size);color:var(--ui-ink-muted)}
        .ui-hint.ui-error{color:var(--ui-danger)}

        .ui-card{--hw-bg:var(--ui-surface);background:var(--hw-bg);border:1px solid var(--ui-border);
          border-radius:var(--hw-radius-lg);padding:var(--ui-card-pad)}
        @container style(--ui-panel: ruled){.ui-card{border-inline:0;border-radius:0;padding-inline:0;--hw-bg:transparent}}
        .ui-panel-head{align-self:stretch;flex-direction:row;align-items:center;gap:8px;
          padding-bottom:10px;margin-bottom:12px;border-bottom:1px solid var(--ui-border)}
        .ui-panel-title{min-inline-size:0;overflow-wrap:anywhere}

        .ui-status{flex-direction:row;align-items:center;gap:6px}
        .ui-dot{width:7px;height:7px;border-radius:50%;background:currentcolor;flex-shrink:0}
        .ui-status.ui-success{color:var(--ui-success)}.ui-status.ui-warning{color:var(--ui-warning)}
        .ui-status.ui-danger{color:var(--ui-danger)}.ui-status.ui-neutral{color:var(--ui-ink-muted)}
        .ui-status > .hw-t{color:var(--hw-ink)}

        .ui-nav-item{flex-direction:row;align-items:center;align-self:stretch;min-height:max(var(--ui-control-h),var(--ui-hit));
          padding:0 10px;color:var(--ui-ink-muted);border-inline-start:2px solid transparent;font-weight:500}
        .ui-nav-item:hover{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .ui-nav-item[aria-current=page]{color:var(--hw-ink);font-weight:600;background:var(--ui-surface-subtle)}
        @container style(--ui-indicator: rule){.ui-nav-item[aria-current=page]{border-inline-start-color:var(--ui-accent);background:var(--ui-accent-soft)}}
        .hw-prose a{color:var(--ui-accent)}

        .ui-popover-trigger{anchor-name:var(--ui-anchor)}
        .ui-popover{position-anchor:var(--ui-anchor);inset:auto;margin:4px 0;position-area:block-end span-inline-end;position-try-fallbacks:flip-block,flip-inline;
          min-width:max(180px,anchor-size(width));max-width:min(360px,100vw - 16px);padding:6px;
          background:var(--ui-surface-raised);border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-md);
          box-shadow:0 8px 24px rgb(0 0 0/.12)}
        .ui-menu-item{flex-direction:row;align-items:center;align-self:stretch;gap:8px;text-align:start;
          min-height:max(30px,var(--ui-hit));padding:0 10px;border-radius:var(--hw-radius-sm)}
        .ui-menu-item:hover,.ui-menu-item:focus-visible{background:var(--ui-accent-soft);outline:0}
        .ui-menu-item.ui-danger{color:var(--ui-danger)}

        .ui-dialog{width:min(520px,calc(100vw - 32px));max-height:calc(100dvh - 32px);padding:0;
          background:var(--ui-surface-raised);border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-lg);
          box-shadow:0 24px 64px rgb(0 0 0/.24);overflow:auto}
        .ui-dialog::backdrop,.ui-sheet::backdrop{background:rgb(0 0 0/.35)}
        .ui-overlay-head{align-self:stretch;flex-direction:row;align-items:center;gap:8px;padding:12px 16px;
          border-bottom:1px solid var(--ui-border)}
        .ui-overlay-body{align-self:stretch;padding:16px}
        .ui-overlay-actions{align-self:stretch;flex-direction:row;justify-content:flex-end;gap:8px;padding:12px 16px;
          border-top:1px solid var(--ui-border)}

        .ui-sheet{inset:0;width:100%;max-width:100%;height:100dvh;max-height:100dvh;margin:0;padding:0;border:0;
          background:transparent;overflow:hidden}
        .ui-sheet::backdrop{background:transparent}
        .ui-sheet-scroller{position:absolute;inset:0;flex-direction:column-reverse;align-items:stretch;
          overflow-y:auto;overscroll-behavior:contain;scroll-snap-type:y mandatory;scrollbar-width:none;
          background:rgb(0 0 0/.35)}
        /* The scroller lays out bottom to top, so the start of its scroll range is the open sheet. */
        @supports (animation-timeline:scroll()){.ui-sheet-scroller{animation:ui-sheet-dim linear both;animation-timeline:scroll(self block)}}
        .ui-sheet-spacer{flex:0 0 100dvh;scroll-snap-align:start}
        .ui-sheet-panel{max-height:88dvh;overflow:auto;scroll-snap-align:end;
          background:var(--ui-surface-raised);border-top:1px solid var(--ui-border-strong);
          border-radius:var(--hw-radius-lg) var(--hw-radius-lg) 0 0;
          padding-bottom:calc(var(--ui-keyboard,0px) + env(safe-area-inset-bottom))}
        .ui-grabber{align-self:center;width:36px;height:4px;margin:8px 0 2px;border-radius:2px;background:var(--ui-border-strong)}
        @keyframes ui-sheet-dim{from{background:rgb(0 0 0/.35)}to{background:transparent}}
        @media (min-width:640px){
          .ui-sheet{inset:0;margin:auto;width:min(520px,calc(100vw - 32px));height:fit-content;max-height:calc(100dvh - 32px);
            overflow:visible}
          .ui-sheet::backdrop{background:rgb(0 0 0/.35)}
          .ui-sheet-scroller{position:static;display:block;overflow:visible;animation:none;background:none;scroll-snap-type:none}
          .ui-sheet-spacer,.ui-grabber{display:none}
          .ui-sheet-panel{max-height:calc(100dvh - 32px);border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-lg);
            box-shadow:0 24px 64px rgb(0 0 0/.24)}
        }

        .ui-shell{display:grid;grid-template-rows:auto minmax(0,1fr);height:100%;width:100%}
        .ui-shell-bar{flex-direction:row;align-items:center;gap:12px;min-height:48px;padding:0 16px;
          border-bottom:1px solid var(--ui-border);background:var(--ui-surface)}
        .ui-shell-actions{margin-inline-start:auto;gap:8px}
        .ui-shell-main{display:grid;grid-template-columns:minmax(0,1fr);min-height:0}
        .ui-shell-body{overflow-y:auto;min-height:0}
        .ui-shell-nav{inset:0 auto 0 0;margin:0;width:min(280px,85vw);height:100dvh;padding:12px 8px;gap:2px;
          align-items:stretch;overflow-y:auto;background:var(--ui-surface);border:0;border-inline-end:1px solid var(--ui-border);
          translate:-100% 0;transition:translate 200ms ease,display 200ms allow-discrete,overlay 200ms allow-discrete}
        .ui-shell-nav:popover-open{translate:0 0}
        @starting-style{.ui-shell-nav:popover-open{translate:-100% 0}}
        .ui-shell-nav::backdrop{background:rgb(0 0 0/.3)}
        @container (min-width:900px){
          .ui-shell-menu{display:none}
          .ui-shell-actions{margin-inline-start:auto;gap:8px}
        .ui-shell-main{grid-template-columns:232px minmax(0,1fr)}
          .ui-shell-nav{display:flex;position:static;inset:auto;width:auto;height:auto;translate:none;transition:none;
            background:transparent;overflow-y:auto}
        }

        #app > :is(.ui-site-header,.ui-site-section,.ui-site-footer,.ui-hero,.ui-media-gallery){flex:none}
        :is(.ui-site-header,.ui-site-section,.ui-site-footer,.ui-hero,.ui-media-gallery){inline-size:100%}
        .ui-site-measure{inline-size:100%;max-inline-size:var(--ui-site-measure);margin-inline:auto;padding-inline:var(--ui-site-gutter)}
        .ui-site-header{border-block-end:1px solid var(--ui-border);background:var(--ui-surface)}
        .ui-site-bar{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:start;
          column-gap:var(--hw-space-md);padding-block:var(--hw-space-sm)}
        .ui-site-brand{justify-content:center;min-block-size:max(var(--ui-control-h),var(--ui-hit));overflow-wrap:anywhere}
        .ui-site-nav-wide{display:none}
        .ui-site-nav-disclosure{display:block;justify-self:end;max-inline-size:50vi;overflow-wrap:anywhere}
        .ui-site-nav-disclosure > summary{display:list-item;cursor:pointer;align-content:center;
          min-block-size:max(var(--ui-control-h),var(--ui-hit));padding-inline:var(--hw-space-sm)}
        .ui-site-nav-disclosure > summary > .hw-t{display:inline}
        .ui-site-nav-disclosure > summary:focus-visible{outline:2px solid var(--hw-focus);outline-offset:2px}
        .ui-site-nav-narrow{align-items:stretch;margin-block-start:var(--hw-space-sm)}
        .ui-site-links{list-style:none;gap:var(--hw-space-xs);align-items:stretch}
        .ui-site-link{justify-content:center;align-self:stretch;min-block-size:max(var(--ui-control-h),var(--ui-hit));
          padding-inline:var(--hw-space-sm);color:var(--ui-ink-muted)}
        .ui-site-link:hover,.ui-site-link[aria-current=page]{color:var(--hw-ink)}
        :is(.ui-site-link:hover,.ui-site-link[aria-current=page]) > .hw-t{text-decoration:underline;text-underline-offset:.25em}
        .ui-site-link[aria-current=page]{font-weight:600}
        .ui-site-section:not(.ui-site-full-bleed),.ui-site-footer{padding-block:var(--ui-site-section-pad)}
        .ui-site-footer{border-block-start:1px solid var(--ui-border);background:var(--ui-surface)}

        .ui-hero{display:grid;grid-template-columns:minmax(0,1fr)}
        .ui-hero-split{gap:var(--ui-site-gap);align-items:center}
        .ui-hero-content,.ui-hero-media{min-inline-size:0}
        :is(.ui-hero-media,.ui-media-gallery) :where(img,picture){display:block;inline-size:100%}
        :is(.ui-hero-media,.ui-media-gallery) img{block-size:auto;object-fit:cover}
        .ui-hero-split .ui-hero-media img{aspect-ratio:var(--ui-site-hero-ratio)}
        .ui-hero-overlay{isolation:isolate;background:#17191a}
        .ui-hero-overlay::before,.ui-hero-overlay > .ui-hero-content{grid-area:1/1}
        .ui-hero-overlay::before{content:"";inline-size:100%;aspect-ratio:var(--ui-site-overlay-ratio)}
        .ui-hero-overlay::after{content:"";position:absolute;inset:0;background:rgb(0 0 0/.68);pointer-events:none}
        .ui-hero-overlay > .ui-hero-media{position:absolute;inset:0}
        .ui-hero-overlay .ui-hero-media :where(a,picture,img){block-size:100%}
        .ui-hero-overlay > .ui-hero-content{z-index:1;align-self:end;inline-size:100%;max-inline-size:var(--ui-site-measure);
          margin-inline:auto;padding:var(--ui-site-section-pad) var(--ui-site-gutter);color:var(--hw-ink);
          --hw-ink:#fff;--ui-ink-muted:#e8eaec;--ui-ink-subtle:#d0d4d8;--ui-accent:#a9f3e8;--hw-focus:#fff}

        .ui-media-gallery{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,var(--ui-site-gallery-min)),1fr));
          align-items:start;gap:var(--ui-site-gap);list-style:none}
        .ui-media-gallery figure{margin:0}
        .ui-media-gallery img{aspect-ratio:var(--ui-site-gallery-ratio)}

        @media (min-width:48rem){
          .ui-site-bar{align-items:center}
          .ui-site-nav-disclosure{display:none}
          .ui-site-nav-wide{display:flex}
          .ui-site-nav-wide > .ui-site-links{flex-flow:row wrap;justify-content:flex-end}
          .ui-hero-split{grid-template-columns:repeat(2,minmax(0,1fr))}
        }

        .ui-dl-wrap{align-self:stretch}
        .ui-dl{display:grid;grid-template-columns:var(--ui-dl-cols);align-self:stretch}
        .ui-dl-row{display:grid;grid-column:1/-1;grid-template-columns:subgrid;align-items:center;
          border-bottom:1px solid var(--ui-border)}
        .ui-dl-row:not(.ui-dl-head):hover{background:var(--ui-surface-subtle)}
        .ui-dl-cell{padding:8px 12px;min-width:0}
        .ui-dl-cell.ui-end{align-items:flex-end;text-align:end}
        .ui-dl-head{border-bottom-color:var(--ui-border-strong)}
        @container (max-width:40rem){
          .ui-dl{grid-template-columns:minmax(0,1fr)}
          .ui-dl-head{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
          .ui-dl-row{grid-template-columns:minmax(7rem,auto) minmax(0,1fr);padding:8px 0}
          .ui-dl-cell{display:grid;grid-column:1/-1;grid-template-columns:subgrid;align-items:baseline;padding:4px 12px}
          .ui-dl-cell.ui-end{align-items:baseline;text-align:start}
          .ui-dl-cell::before{content:attr(data-label);font-size:12px;font-weight:600;color:var(--ui-ink-muted)}
          @container style(--ui-label: mono){.ui-dl-cell::before{font-family:var(--ui-font-mono);font-size:11px;
            font-weight:500;letter-spacing:.06em;text-transform:uppercase}}
        }

        @media (prefers-contrast:more){
          .ui-card,.ui-dl-row,.ui-rule,.ui-panel-head,.ui-overlay-head,.ui-overlay-actions,.ui-shell-bar,.ui-shell-nav{
            border-color:var(--ui-border-strong)}
          .ui-label,.ui-hint{color:var(--hw-ink)}
        }
        @media (forced-colors:active){
          .ui-dot{forced-color-adjust:none;background:CanvasText;border:1px solid Canvas}
          .ui-nav-item[aria-current=page]{border-inline-start-color:Highlight}
        }
        @media (prefers-reduced-motion:reduce){.ui-shell-nav,.ui-btn{transition:none}}

        """;
}

/// <summary>
/// The kit's only script. Invoker commands, popovers and CSS do everything else.
/// A sheet closes when a swipe moves its panel out of view, and a reopened sheet starts at its open position.
/// The keyboard on a phone covers the page without changing <c>dvh</c>, so an open sheet pads itself by its height.
/// A link in the narrow navigation drawer closes the drawer, because the page patches in place instead of reloading.
/// </summary>
internal static class KitScript
{
    public const string Source = """
        (() => {
          const watched = new WeakSet();
          const scroller = d => d.querySelector(':scope > .ui-sheet-scroller');
          const watch = d => {
            if (watched.has(d)) return;
            watched.add(d);
            const s = scroller(d), panel = s?.querySelector(':scope > .ui-sheet-panel');
            if (!panel) return;
            new IntersectionObserver(es => {
              for (const e of es) if (d.open && e.intersectionRatio < 0.02 && matchMedia('(max-width: 639.98px)').matches) d.close();
            }, { root: s, threshold: [0, 0.02] }).observe(panel);
          };
          document.addEventListener('command', e => {
            const d = e.target;
            if (!(d instanceof HTMLDialogElement) || !d.classList.contains('ui-sheet') || e.command !== 'show-modal') return;
            watch(d);
            // The scroller keeps its last snap target, the spacer, while the dialog is closed, and snaps back to it when
            // the dialog opens. Scrolling to the panel before the first frame paints makes the sheet open at its panel.
            requestAnimationFrame(() => { const s = scroller(d); if (s) s.scrollTop = 0; });
          }, true);
          const vv = window.visualViewport;
          vv?.addEventListener('resize', () => {
            const covered = Math.max(0, window.innerHeight - vv.height - vv.offsetTop);
            for (const d of document.querySelectorAll('dialog.ui-sheet[open]')) d.style.setProperty('--ui-keyboard', covered + 'px');
          });
          document.addEventListener('click', e => {
            const nav = e.target.closest?.('a')?.closest('.ui-shell-nav');
            if (nav?.matches(':popover-open')) nav.hidePopover();
          });
        })();
        """;
}
