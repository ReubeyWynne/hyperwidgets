namespace Hyper.UI;

/// <summary>
/// The kit's component styles, in <c>@layer hw.components</c>. Every colour, size and structural choice is a token,
/// so a scoped theme restyles a subtree without new rules. Components set the bridge properties, such as
/// <c>--hw-bg</c>, instead of the properties themselves, so an explicit widget argument still wins over the kit.
/// </summary>
internal static class KitCss
{
    public const string Components = """
        .ui-field-affix{display:flex;align-items:stretch;min-width:0;width:100%;gap:6px}
        .ui-field-affix [data-hw-part="field-input"]{flex:1 1 auto;width:auto;min-width:0}
        .ui-field-affix [data-hw-part="field-prefix"],.ui-field-affix [data-hw-part="field-suffix"]{display:flex;align-items:center;flex:none;color:var(--ui-ink-muted);pointer-events:none}
        
        [data-hw="prose"]{min-inline-size:0;max-inline-size:100%}
        [data-hw="prose"] .hw-prose{max-inline-size:70ch;line-height:1.6}
        [data-hw="prose"] :where(code:not([data-hw-part="code-block-code"])){background:var(--ui-surface-subtle);padding:1px 5px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);font-size:.875em;overflow-wrap:anywhere}
        [data-hw="prose"] :where(ul,ol){padding-inline-start:20px;gap:6px;align-self:stretch;max-inline-size:70ch;min-inline-size:0}
        [data-hw="prose"] ul{list-style:disc}
        [data-hw="prose"] ol{list-style:decimal}
        [data-hw="prose"] li{display:list-item;line-height:1.6;min-inline-size:0}
        [data-hw="prose"] li > .hw-prose{display:inline}
        [data-hw="prose"] li > ul{list-style:circle;margin-top:4px;gap:4px}
        [data-hw="prose"] blockquote{padding-block:4px;color:var(--ui-ink-muted);font-style:italic}
        [data-hw-part="code-block-toolbar"] [aria-live]{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
        @media(prefers-reduced-motion:reduce){[data-hw-part="code-block-copy"]{transition:none}}
        [data-hw="prose"] table{display:table;min-inline-size:100%;inline-size:auto;border-collapse:collapse;font-size:var(--ui-small-size);margin:0}
        [data-hw="prose"] table > thead{display:table-header-group}
        [data-hw="prose"] table > tbody{display:table-row-group}
        [data-hw="prose"] table > caption{display:table-caption;padding:10px 12px;text-align:start;font-weight:600;
          color:var(--ui-ink-muted);border-bottom:1px solid var(--ui-border)}
        [data-hw="prose"] table tr{display:table-row;border-bottom:1px solid var(--ui-border)}
        [data-hw="prose"] table > tbody > tr:last-child{border-bottom:0}
        [data-hw="prose"] table > thead > tr{border-bottom:1px solid var(--ui-border-strong);background:var(--ui-surface-subtle)}
        [data-hw="prose"] table th,[data-hw="prose"] table td{display:table-cell;padding:8px 12px;text-align:start;vertical-align:top}
        [data-hw="prose"] table th{font-weight:600;color:var(--hw-ink);white-space:nowrap}
        [data-hw="prose"] table td :where(p,span){display:inline}
        [data-hw="prose"] table code{font-family:var(--ui-font-mono);font-size:.875em}
        [data-hw="code-block"]{inline-size:100%;max-inline-size:100%;min-inline-size:0;border:1px solid var(--ui-border);border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle);overflow:hidden}
        [data-hw-part="code-block-toolbar"]{display:flex;flex-direction:row;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:4px 8px;padding:5px 12px;border-bottom:1px solid var(--ui-border);background:var(--ui-surface)}
        [data-hw-part="code-block-meta"]{display:flex;flex-direction:row;align-items:center;gap:8px;min-inline-size:0}
        [data-hw-part="code-block-title"]{overflow-wrap:anywhere;font-family:var(--ui-font-mono);font-size:var(--ui-small-size);font-weight:600;color:var(--hw-ink)}
        [data-hw-part="code-block-language"]{font-size:var(--ui-small-size);font-weight:500;color:var(--ui-ink-muted)}
        [data-hw-part="code-block-copy"]{display:inline-flex;flex-direction:row;align-items:center;justify-content:center;gap:5px;min-height:max(26px,var(--ui-hit));padding:0 9px;border:1px solid var(--ui-border);border-radius:var(--hw-radius-sm);background:transparent;color:var(--hw-ink);font-family:inherit;font-size:var(--ui-small-size);font-weight:500;white-space:nowrap;cursor:pointer;transition:background-color var(--hw-motion-hover,0ms),border-color var(--hw-motion-hover,0ms)}
        [data-hw-part="code-block-copy"]:hover{background:var(--ui-surface-subtle);border-color:var(--ui-border-strong)}
        [data-hw-part="code-block-copy"]:focus-visible{outline:2px solid var(--hw-focus);outline-offset:2px}
        [data-hw-part="code-block-pre"]{display:block;inline-size:100%;max-inline-size:100%;min-inline-size:0;margin:0;padding:14px 16px;overflow-x:auto;background:transparent;border:0;font-family:var(--ui-font-mono);font-size:.8125rem;line-height:1.58;color:var(--hw-ink)}
        [data-hw-part="code-block-code"]{display:block;white-space:pre;font-family:inherit}
        [data-hw-part="code-block-code"] .hw-t{display:inline;font-family:inherit;font-size:inherit;line-height:inherit}
        :where(html){--ui-hit:0px}
        @media (pointer:coarse){:where(html){--ui-hit:var(--ui-touch-target)}}
        .ui-compact{--ui-control-h:28px;--ui-control-px:10px;--ui-card-pad:10px}
        .ui-comfortable{--ui-control-h:40px;--ui-control-px:16px;--ui-card-pad:18px}

        .ui-heading{font-family:var(--ui-font-heading);letter-spacing:-.02em;line-height:1.15;text-wrap:balance}
        .ui-mono{font-family:var(--ui-font-mono);font-variant-numeric:tabular-nums}
        .ui-tabular{font-variant-numeric:tabular-nums}
        .ui-label{font-size:var(--ui-small-size);font-weight:600;color:var(--ui-ink-muted);line-height:1.3}
        @container style(--ui-label: mono){.ui-label{font-family:var(--ui-font-mono);font-size:var(--ui-small-size);font-weight:500;
          letter-spacing:.06em;text-transform:uppercase}}
        .ui-rule{align-self:stretch;height:0;border-top:1px solid var(--ui-border)}

        .ui-icon{flex:none;fill:none;stroke:currentColor;stroke-width:var(--ui-icon-stroke,1.75);stroke-linecap:round;stroke-linejoin:round}
        .ui-icon-btn{padding:0;aspect-ratio:1;min-inline-size:max(var(--ui-control-h),var(--ui-hit))}

        .ui-btn{flex-direction:row;align-items:center;justify-content:center;gap:6px;white-space:nowrap;
          min-height:max(var(--ui-control-h),var(--ui-hit));padding:0 var(--ui-control-px);
          border:1px solid transparent;border-radius:var(--hw-radius-md);font-weight:500;
          --hw-bg:var(--ui-primary);background:var(--hw-bg);color:var(--ui-on-primary);
          touch-action:manipulation}
        .ui-btn > *{align-self:center}
        .ui-btn>.hw-t,.ui-status>.hw-t{text-box:trim-both cap alphabetic}
        .ui-btn:hover{background:color-mix(in oklab,var(--hw-bg) 86%,var(--hw-canvas))}
        .ui-btn:active:not(:disabled){filter:brightness(.9)}
        @media(prefers-reduced-motion:no-preference){
          :is(.ui-nav-item,.ui-menu-item,.ui-field):not(.hw-motion){
            transition:background-color var(--hw-motion-hover,0ms),border-color var(--hw-motion-hover,0ms)}
          :is(.ui-btn,.ui-check input,.ui-radios input):not(.hw-motion){
            --ui-response:var(--hw-motion-release,0ms);
            transition:background-color var(--hw-motion-hover,0ms),border-color var(--hw-motion-hover,0ms),
              color var(--hw-motion-hover,0ms),translate var(--ui-response),scale var(--ui-response)}
          :is(.ui-btn:active,.ui-check:active input,.ui-radios label:active input):not(:disabled,.hw-motion){
            --ui-response:var(--hw-motion-press,0ms);translate:var(--ui-press-offset,none);scale:var(--ui-press-scale,none)}
          .ui-popover:not(.hw-motion){
            opacity:0;scale:var(--ui-entry-scale,none);
            transition:opacity var(--hw-motion-exit,0ms),scale var(--hw-motion-exit,0ms),
              display var(--hw-motion-exit,0ms),overlay var(--hw-motion-exit,0ms);transition-behavior:allow-discrete}
          .ui-popover:not(:popover-open){pointer-events:none}
          :is(.ui-dialog[open],.ui-popover:popover-open):not(.hw-motion){
            opacity:1;scale:none;transition:opacity var(--hw-motion-enter,0ms),scale var(--hw-motion-enter,0ms)}
          @starting-style{
            :is(.ui-dialog[open],.ui-popover:popover-open):not(.hw-motion){opacity:0;scale:var(--ui-entry-scale,none)}
          }
        }
        .ui-btn.ui-accent{--hw-bg:var(--ui-accent);color:var(--ui-on-accent)}
        .ui-btn.ui-outline{--hw-bg:var(--ui-surface);color:var(--hw-ink);border-color:var(--ui-border-strong)}
        .ui-btn.ui-outline:hover{background:var(--ui-surface-subtle)}
        .ui-btn.ui-ghost{--hw-bg:transparent;color:var(--ui-ink-muted)}
        .ui-btn.ui-ghost:hover{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .ui-btn.ui-danger{--hw-bg:transparent;color:var(--ui-danger);border-color:color-mix(in oklab,var(--ui-danger) 40%,transparent);border-color:alpha(from var(--ui-danger) / .4)}
        .ui-btn.ui-danger:hover{background:color-mix(in oklab,var(--ui-danger) 10%,transparent);background:alpha(from var(--ui-danger) / .1);border-color:var(--ui-danger)}
        .ui-btn:disabled{opacity:.4}
        .ui-adaptive-icon-primary{display:none}
        .ui-adaptive-icon-alternate{display:none}
        @media(max-width:540px){
          .ui-adaptive-btn{width:max(44px,var(--ui-hit));min-width:max(44px,var(--ui-hit));min-height:max(44px,var(--ui-hit));padding:0}
          .ui-adaptive-icon-primary{display:block}
          .ui-adaptive-label{display:none}
          .ui-adaptive-btn[data-alternate=true].ui-adaptive-has-alt .ui-adaptive-icon-primary{display:none}
          .ui-adaptive-btn[data-alternate=true].ui-adaptive-has-alt .ui-adaptive-icon-alternate{display:block}
        }

        .ui-field{min-height:max(var(--ui-control-h),var(--ui-hit));padding:0 10px;border:1px solid var(--ui-border-strong);
          border-radius:var(--hw-radius-md);background:var(--ui-surface-subtle);color:var(--hw-ink);font-size:max(1rem,var(--hw-body-size))}
        @media (pointer:fine){.ui-field{font-size:inherit}}
        .ui-field::placeholder{color:var(--ui-ink-subtle)}
        .ui-field:focus-visible{outline:2px solid var(--ui-accent);outline-offset:-1px;border-color:var(--ui-accent)}
        .ui-field:is([aria-invalid=true],:user-invalid){border-color:var(--ui-danger)}
        .ui-area{padding-block:8px;resize:vertical;field-sizing:content;min-height:calc(var(--ui-control-h) * 2)}
        .ui-select{display:block;appearance:none;padding-block:calc((max(var(--ui-control-h),var(--ui-hit)) - 1lh - 2px) / 2);padding-inline-end:32px;background-repeat:no-repeat;background-size:5px 5px,5px 5px;
          background-position:calc(100% - 17px) 50%,calc(100% - 12px) 50%;
          background-image:linear-gradient(45deg,transparent 50%,var(--ui-ink-muted) 50%),linear-gradient(135deg,var(--ui-ink-muted) 50%,transparent 50%)}
        .ui-select:dir(rtl){background-position:17px 50%,12px 50%}
        .ui-file{padding-inline-start:4px;font-size:var(--ui-small-size)}
        .ui-file::file-selector-button{margin-inline-end:10px;padding:3px 10px;border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-sm);background:var(--ui-surface-subtle);color:inherit;font:inherit;cursor:pointer}
        .ui-field:disabled{opacity:.5;cursor:not-allowed}
        .ui-radios{gap:2px}
        .ui-radios label{gap:8px;min-height:max(24px,var(--ui-hit));cursor:pointer;accent-color:var(--ui-accent)}
        .ui-radios input{width:16px;height:16px;margin:0}
        .ui-check{gap:8px;min-height:max(24px,var(--ui-hit));cursor:pointer;accent-color:var(--ui-accent)}
        .ui-check input{width:16px;height:16px;margin:0}
        .ui-switch{flex-direction:row;align-items:center;gap:10px;min-height:max(32px,var(--ui-hit));cursor:pointer}
        .ui-switch input{appearance:none;position:relative;flex:none;width:38px;height:22px;margin:0;border:1px solid var(--ui-border-strong);
          border-radius:999px;background:var(--ui-surface-subtle);color:var(--ui-on-primary);cursor:pointer}
        .ui-switch input::before{content:"";position:absolute;top:2px;left:2px;width:16px;height:16px;border-radius:50%;background:var(--ui-ink-muted)}
        .ui-switch input:checked{background:var(--ui-primary);border-color:var(--ui-primary)}
        .ui-switch input:checked::before{background:var(--ui-on-primary)}
        .ui-switch:dir(rtl) input::before{left:auto;right:2px}
        .ui-switch:dir(rtl) input:checked::before{translate:-16px 0}
        .ui-switch input:focus-visible{outline:2px solid var(--ui-accent);outline-offset:2px}
        .ui-switch input:disabled{opacity:.5;cursor:not-allowed}
        .ui-switch input:checked::before{translate:16px 0}
        @media(prefers-reduced-motion:no-preference){.ui-switch input::before{transition:translate var(--hw-motion-reposition,0ms)}}
        @media(prefers-reduced-motion:reduce){.ui-switch input::before{transition:none}}
        @media(forced-colors:active){.ui-switch input{appearance:auto;width:20px;height:20px}.ui-switch input::before{display:none}}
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

        .ui-nav-item{flex-direction:row;align-items:center;align-self:stretch;gap:8px;min-height:max(var(--ui-control-h),var(--ui-hit));
          padding:0 10px;color:var(--ui-ink-muted);border-inline-start:2px solid transparent;font-weight:500}
        .ui-nav-item.w>.hw-t.hw-fw{align-self:center}
        .ui-nav-item:hover{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .ui-nav-item[aria-current=page]{color:var(--hw-ink);font-weight:600;background:var(--ui-surface-subtle)}
        @container style(--ui-indicator: rule){.ui-nav-item[aria-current=page]{border-inline-start-color:var(--ui-accent);background:var(--ui-accent-soft)}}
        .hw-prose a{color:var(--ui-accent)}

        .ui-popover-trigger{anchor-name:var(--ui-anchor)}
        .ui-popover-trigger[aria-expanded=true]{background:var(--ui-surface-subtle);color:var(--hw-ink)}
        .ui-popover{min-width:180px;max-width:min(360px,100vw - 16px);padding:6px;
          background:var(--ui-surface-raised);border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-md);
          box-shadow:0 8px 24px rgb(0 0 0/.12)}
        @supports (position-area:block-end){
          .ui-popover{position-anchor:var(--ui-anchor);inset:auto;margin:4px 0;position-area:block-end span-inline-end;
            position-try-fallbacks:flip-block,flip-inline,flip-block flip-inline;min-width:max(180px,anchor-size(width))}
        }
        .ui-tip-trigger{anchor-name:var(--ui-anchor)}
        .ui-tip{max-width:min(280px,100vw - 16px);padding:4px 8px;font-size:var(--ui-small-size);line-height:1.35;
          background:var(--ui-surface-raised);color:var(--hw-ink);border:1px solid var(--ui-border-strong);
          border-radius:var(--hw-radius-sm);box-shadow:0 4px 12px rgb(0 0 0/.12);pointer-events:none}
        @supports (position-area:block-end){
          .ui-tip{position-anchor:var(--ui-anchor);inset:auto;margin:4px 0;position-area:block-end;justify-self:anchor-center;
            position-try-fallbacks:flip-block,flip-inline}
        }
        @supports (corner-shape:bevel){
          .ui-btn,.ui-card,.ui-popover,.ui-tip,.ui-dialog,.ui-sheet-panel,.ui-menu-item{corner-shape:var(--ui-corner-shape,round)}
        }
        .ui-menu-item{flex-direction:row;align-items:center;align-self:stretch;gap:8px;text-align:start;
          min-height:max(30px,var(--ui-hit));padding:0 10px;border-radius:var(--hw-radius-sm)}
        .ui-menu-item:hover,.ui-menu-item:focus-visible{background:var(--ui-accent-soft);outline:0}
        .ui-menu-item.ui-danger{color:var(--ui-danger)}

        .ui-dialog{width:min(var(--hw-dialog-width,520px),calc(100vw - 32px));max-height:calc(100dvh - 32px);padding:0;
          background:var(--ui-surface-raised);border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-lg);
          box-shadow:0 24px 64px rgb(0 0 0/.24);overflow:auto}
        .ui-dialog-compact{width:min(var(--hw-dialog-width,620px),calc(100vw - 24px));max-height:calc(100dvh - 32px);overflow:hidden}
        .ui-dialog-compact>div{max-height:calc(100dvh - 36px);min-height:0}
        @media(max-width:540px){.ui-dialog-compact .ui-overlay-actions{gap:4px;padding:8px 10px;flex-wrap:wrap}}
        .ui-dialog-compact .ui-overlay-head,.ui-dialog-compact .ui-overlay-actions{flex:none}
        .ui-dialog-compact .ui-overlay-body{min-height:0;flex:1 1 auto;display:flex;padding:var(--hw-dialog-padding,0);overflow:auto;overscroll-behavior:contain}
        .ui-dialog::backdrop,.ui-sheet::backdrop{background:rgb(0 0 0/.35)}
        .ui-overlay-head{align-self:stretch;flex-direction:row;align-items:center;gap:8px;padding:12px 16px;
          border-bottom:1px solid var(--ui-border)}
        .ui-overlay-body{align-self:stretch;padding:16px}
        .ui-dialog :where([data-hw-part="dialog-body"]){padding:var(--hw-dialog-padding,16px)}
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
          .ui-sheet{inset:0;margin:auto;width:min(var(--hw-dialog-width,520px),calc(100vw - 32px));height:fit-content;max-height:calc(100dvh - 32px);
            overflow:visible}
          .ui-sheet::backdrop{background:rgb(0 0 0/.35)}
          .ui-sheet-scroller{position:static;display:block;overflow:visible;animation:none;background:none;scroll-snap-type:none}
          .ui-sheet-spacer,.ui-grabber{display:none}
          .ui-sheet-panel{max-height:calc(100dvh - 32px);border:1px solid var(--ui-border-strong);border-radius:var(--hw-radius-lg);
            box-shadow:0 24px 64px rgb(0 0 0/.24)}
        }

        .ui-shell{display:grid;grid-template-rows:auto minmax(0,1fr);height:100%;width:100%}
        .ui-shell-bar{flex-direction:row;align-items:center;gap:var(--hw-shell-bar-gap,12px);min-height:48px;padding:0 var(--hw-shell-bar-padding,16px);
          border-bottom:1px solid var(--ui-border);background:var(--ui-surface)}
        .ui-shell-actions{margin-inline-start:auto;gap:var(--hw-shell-actions-gap,8px)}
        .ui-shell-main{display:grid;grid-template-columns:minmax(0,1fr);min-height:0}
        .ui-shell-body{overflow-y:auto;min-height:0}
        .ui-shell-nav{inset:0 auto 0 0;margin:0;width:min(var(--hw-shell-drawer-width,280px),85vw);height:100dvh;padding:12px 8px;gap:2px;
          align-items:stretch;overflow-y:auto;scrollbar-width:thin;scrollbar-gutter:stable;
          scrollbar-color:color-mix(in srgb,var(--ui-ink-muted) 55%,transparent) transparent;background:var(--ui-surface);border:0;border-inline-end:1px solid var(--ui-border);
          translate:-100% 0;transition:translate var(--hw-motion-exit,0ms),display var(--hw-motion-exit,0ms),overlay var(--hw-motion-exit,0ms);transition-behavior:allow-discrete}
        .ui-shell-nav:popover-open{translate:0 0;transition:translate var(--hw-motion-enter,0ms)}
        @starting-style{.ui-shell-nav:popover-open{translate:-100% 0}}
        .ui-shell-nav::backdrop{background:rgb(0 0 0/.3)}
        @container (min-width:900px){
          .ui-shell-menu{display:none}
          .ui-shell-actions{margin-inline-start:auto;gap:var(--hw-shell-actions-gap,8px)}
        .ui-shell-main{grid-template-columns:var(--hw-shell-nav-width,232px) minmax(0,1fr)}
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
        .ui-hero-overlay::after{content:"";position:absolute;inset:0;
          background:linear-gradient(to top,rgb(0 0 0/.78) 0%,rgb(0 0 0/.58) 55%,rgb(0 0 0/.18) 100%);pointer-events:none}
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
          @supports (flex-wrap:balance){.ui-site-nav-wide > .ui-site-links{flex-wrap:balance}}
          .ui-hero-split{grid-template-columns:repeat(2,minmax(0,1fr))}
        }

        .ui-dl-wrap{align-self:stretch}
        .ui-dl{display:grid;grid-template-columns:var(--ui-dl-cols);align-self:stretch;width:100%;border-collapse:collapse}
        .ui-dl-group{display:contents}
        .ui-lazy-slot{display:contents}
        .ui-virtual-row{overflow:hidden}
        [data-ui-virtual]{position:relative;overflow-anchor:none}
        [data-ui-virtual]>[hidden]{display:none}
        .ui-virtual-retry{position:absolute;inset-inline-start:0;z-index:1}
        .ui-dl-row{display:grid;grid-column:1/-1;grid-template-columns:subgrid;align-items:center;
          border-bottom:1px solid var(--ui-border)}
        .ui-dl-row:not(.ui-dl-head):hover{background:var(--ui-surface-subtle)}
        .ui-dl-cell{padding:8px 12px;min-width:0;text-align:start;font-weight:inherit;vertical-align:baseline}
        .ui-dl-cell.ui-end{align-items:flex-end;text-align:end}
        .ui-dl-head{border-bottom-color:var(--ui-border-strong)}
        .ui-dl-scroll{overflow:auto;overscroll-behavior:contain}
        @container (min-width:40rem){
          .ui-dl-scroll .ui-dl{min-width:max-content}
          .ui-dl-scroll .ui-dl-head{position:sticky;top:0;z-index:2;background:var(--ui-surface)}
          .ui-dl-cell.ui-sticky{position:sticky;inset-inline-start:0;z-index:1;background:var(--ui-surface)}
          .ui-dl-row:not(.ui-dl-head):hover > .ui-dl-cell.ui-sticky{background:var(--ui-surface-subtle)}
          .ui-dl-head > .ui-dl-cell.ui-sticky{z-index:3}
        }
        @container (max-width:40rem){
          .ui-dl{grid-template-columns:minmax(0,1fr)}
          .ui-dl-head{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
          .ui-dl-row{grid-template-columns:minmax(7rem,auto) minmax(0,1fr);padding:8px 0}
          .ui-dl-cell{display:grid;grid-column:1/-1;grid-template-columns:subgrid;align-items:baseline;padding:4px 12px}
          .ui-dl-cell.ui-end{align-items:baseline;text-align:start}
          .ui-dl-cell::before{content:attr(data-label);content:attr(data-label)/"";font-size:var(--ui-small-size);font-weight:600;color:var(--ui-ink-muted)}
          @container style(--ui-label: mono){.ui-dl-cell::before{font-family:var(--ui-font-mono);font-size:var(--ui-small-size);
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
          .ui-shell-nav{scrollbar-color:auto}
        }
        @media (prefers-reduced-motion:reduce){.ui-shell-nav,.ui-shell-nav:popover-open,.ui-btn{transition:none}}

        """;
}

/// <summary>
/// The kit's only script. Invoker commands, popovers and CSS do everything else.
/// A sheet closes when a swipe moves its panel out of view, and a reopened sheet starts at its open position.
/// The keyboard on a phone covers the page without changing <c>dvh</c>, so an open sheet pads itself by its height.
/// A narrow drawer locks the rest of the shell with <c>inert</c>, menus add fallback arrow-key navigation when
/// <c>focusgroup</c> is absent, and dialogs fall back to bounding-box light dismiss when <c>closedBy</c> is absent.
/// A tooltip is a hint popover that opens on hover and keyboard focus of its trigger. Hint popovers leave open menus alone.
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
          const hasFocusGroup = 'focusGroup' in HTMLElement.prototype;
          const menuTrigger = p => p.id ? document.getElementById(p.id + '-trigger') || document.querySelector(`[commandfor="${CSS.escape(p.id)}"]`) : null;
          const menuItems = g => [...g.querySelectorAll('button, a[href]')].filter(el => el.closest('[focusgroup]') === g && !el.disabled && el.getAttribute('aria-disabled') !== 'true');
          const applyMenuRoles = g => {
            g.setAttribute('role', 'menu');
            for (const el of g.querySelectorAll('button:not([role]), a[href]:not([role])')) {
              if (el.closest('[focusgroup]') === g) el.setAttribute('role', 'menuitem');
            }
          };
          const setDrawerModal = (nav, open, moveFocus = true) => {
            const shell = nav.closest('.ui-shell');
            const narrow = Boolean(shell && shell.clientWidth < 900);
            const modal = open && narrow;
            for (const part of shell?.querySelectorAll(':scope > .ui-shell-bar, :scope > .ui-shell-main > .ui-shell-body') ?? []) part.inert = modal;
            const btn = shell?.querySelector(':scope > .ui-shell-bar .ui-shell-menu');
            btn?.setAttribute('aria-expanded', String(modal));
            if (modal) {
              nav.setAttribute('role', 'dialog');
              nav.setAttribute('aria-modal', 'true');
              if (moveFocus && !nav.contains(document.activeElement)) {
                nav.querySelector('a[href], button:not(:disabled), [tabindex]:not([tabindex="-1"])')?.focus({ preventScroll: true });
              }
            } else {
              nav.removeAttribute('role');
              nav.removeAttribute('aria-modal');
              if (!open && narrow && btn && (nav.contains(document.activeElement) || document.activeElement === document.body)) {
                btn.focus({ preventScroll: true });
              }
            }
          };
          const menuGroup = t => (t.matches('[popover]') ? t.querySelector(':scope > [focusgroup~="menu"]') : null);
          window.addEventListener('hyper:navigate', e => {
            if (e.detail?.type !== 'push') return;
            const previous = new URL(e.detail.previousUrl, location.href);
            const next = new URL(e.detail.url, location.href);
            if (previous.pathname === next.pathname && previous.search === next.search) return;
            if (next.hash) return;
            const body = document.querySelector('.ui-shell-body');
            if (body) body.scrollTop = 0;
          });
          document.addEventListener('beforetoggle', e => {
            const t = e.target;
            if (!(t instanceof HTMLElement)) return;
            const opening = e.newState === 'open';
            if (t.classList.contains('ui-shell-nav')) {
              if (opening) {
                setDrawerModal(t, true, false);
                requestAnimationFrame(() => { if (t.matches(':popover-open')) setDrawerModal(t, true, true); });
              } else {
                setDrawerModal(t, false);
              }
              return;
            }
            const group = menuGroup(t);
            if (!group) return;
            const trigger = menuTrigger(t);
            trigger?.setAttribute('aria-expanded', String(opening));
            if (opening) {
              if (!hasFocusGroup) applyMenuRoles(group);
              requestAnimationFrame(() => {
                if (t.matches(':popover-open') && !group.contains(document.activeElement)) {
                  menuItems(group)[0]?.focus({ preventScroll: true });
                }
              });
            } else if (trigger && t.contains(document.activeElement)) {
              trigger.focus({ preventScroll: true });
            }
          }, true);
          document.addEventListener('toggle', e => {
            const t = e.target;
            if (!(t instanceof HTMLElement)) return;
            const open = t.matches(':popover-open');
            if (t.classList.contains('ui-shell-nav')) {
              setDrawerModal(t, open);
              return;
            }
            const group = menuGroup(t);
            if (!group) return;
            const trigger = menuTrigger(t);
            trigger?.setAttribute('aria-expanded', String(open));
            if (open) {
              if (!hasFocusGroup) applyMenuRoles(group);
              if (!group.contains(document.activeElement)) menuItems(group)[0]?.focus({ preventScroll: true });
            } else if (trigger && (t.contains(document.activeElement) || document.activeElement === document.body)) {
              trigger.focus({ preventScroll: true });
            }
          }, true);
          window.addEventListener('resize', () => {
            for (const nav of document.querySelectorAll('.ui-shell-nav:popover-open')) {
              const shell = nav.closest('.ui-shell');
              if (shell && shell.clientWidth >= 900) nav.hidePopover();
            }
          });
          document.addEventListener('click', e => {
            const link = e.target.closest?.('a');
            if (!link) return;
            const nav = link.closest('.ui-shell-nav');
            if (nav?.matches(':popover-open')) nav.hidePopover();
            const menu = link.closest('[focusgroup~="menu"]')?.closest('[popover]');
            if (menu?.matches(':popover-open')) menu.hidePopover();
          });
          const tipOf = e => { const t = e.target.closest?.('[data-ui-tip]'); return t && document.getElementById(t.dataset.uiTip); };
          const showTip = e => { const p = tipOf(e); if (p && !p.matches(':popover-open')) p.showPopover(); };
          const hideTip = e => { const p = tipOf(e); if (p?.matches(':popover-open')) p.hidePopover(); };
          document.addEventListener('pointerover', e => { if (e.pointerType !== 'touch') showTip(e); });
          document.addEventListener('pointerout', e => { if (!e.target.closest?.('[data-ui-tip]')?.contains(e.relatedTarget)) hideTip(e); });
          document.addEventListener('focusin', e => { if (e.target.matches?.(':focus-visible')) showTip(e); });
          document.addEventListener('focusout', hideTip);
          if (!('closedBy' in HTMLDialogElement.prototype)) {
            document.addEventListener('click', e => {
              const d = e.target;
              if (!(d instanceof HTMLDialogElement) || !d.open || d.getAttribute('closedby') !== 'any') return;
              const r = d.getBoundingClientRect();
              if (r.top <= e.clientY && e.clientY <= r.top + r.height && r.left <= e.clientX && e.clientX <= r.left + r.width) return;
              d.close();
            });
          }
          if (!hasFocusGroup) {
            const initMenus = () => {
              for (const g of document.querySelectorAll('[focusgroup~="menu"]')) applyMenuRoles(g);
            };
            if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initMenus);
            else initMenus();
            document.addEventListener('keydown', e => {
              if (!['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(e.key)) return;
              const group = document.activeElement?.closest?.('[focusgroup]');
              if (!group) return;
              const isMenu = group.getAttribute('focusgroup').split(/\s+/).includes('menu');
              if (isMenu && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) return;
              const items = menuItems(group);
              const cur = items.indexOf(document.activeElement);
              if (cur < 0 || items.length === 0) return;
              const back = e.key === 'ArrowUp' || e.key === 'ArrowLeft';
              const next = e.key === 'Home' ? 0 : e.key === 'End' ? items.length - 1
                : (cur + (back ? -1 : 1) + items.length) % items.length;
              e.preventDefault();
              e.stopImmediatePropagation();
              items[next].focus({ preventScroll: true });
            }, true);
          }
        })();
        """;
}
