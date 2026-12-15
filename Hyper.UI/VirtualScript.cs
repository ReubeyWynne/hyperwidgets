namespace Hyper.UI;

/// <summary>
/// The browser half of <see cref="VirtualColumn{T}"/>. It starts on every <c>[data-ui-virtual]</c> element, including
/// those that a patch adds later. The element holds a top spacer, the mounted rows and a bottom spacer. The script keeps
/// the scroll geometry: it reads the scroll position, sets the spacer heights from the first and last mounted row, removes
/// rows that are far outside the view, and dispatches an <c>hw-range</c> event when the mounted rows stop covering the
/// view. The widget turns that event into a Datastar request, and this script cancels the earlier request with an
/// <c>AbortController</c>, because Datastar's own cancellation applies only to a request with the same URL.
/// The script reads the mounted range from the document each time, so a response that was cancelled half way, or that
/// found nothing to attach to, leaves nothing wrong behind: the next check asks for what is missing.
/// </summary>
internal static class VirtualScript
{
    public const string Source = """
        (() => {
          const states = new WeakMap();
          const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
          const scrollParent = el => {
            for (let p = el.parentElement; p; p = p.parentElement)
              if (/auto|scroll/.test(getComputedStyle(p).overflowY) && p.scrollHeight > p.clientHeight) return p;
            return document.scrollingElement;
          };
          const attach = el => {
            if (states.has(el)) return;
            const st = { frame: 0, asked: null, retry: 0, scroller: null, controller: null };
            states.set(el, st);
            const num = (key, fallback) => Number(el.dataset[key] ?? fallback);
            const rowHeight = () => num('uiVirtualRow', 48);
            const overscan = () => num('uiVirtualOverscan', 20);
            const total = () => num('uiVirtualTotal', 0);
            const rows = () => [...el.children].filter(c => c.hasAttribute('data-vi'));
            const index = row => Number(row.dataset.vi);
            const layout = () => {
              const rs = rows();
              const top = el.querySelector(':scope > [data-vtop]'), bottom = el.querySelector(':scope > [data-vbottom]');
              if (!rs.length || !top || !bottom) return;
              top.style.height = index(rs[0]) * rowHeight() + 'px';
              bottom.style.height = (total() - 1 - index(rs.at(-1))) * rowHeight() + 'px';
            };
            // The rows that the view shows, from the scroll position alone.
            const needed = () => {
              const s = st.scroller, root = s === document.scrollingElement;
              const offset = el.getBoundingClientRect().top - (root ? 0 : s.getBoundingClientRect().top);
              const height = root ? innerHeight : s.clientHeight;
              const t = total(), rh = rowHeight();
              const first = clamp(Math.floor(-offset / rh), 0, t - 1);
              return { first, last: clamp(Math.ceil((-offset + height) / rh) - 1, first, t - 1) };
            };
            const focusedIndex = () => {
              const row = document.activeElement?.closest?.('[data-vi]');
              return row && row.parentElement === el ? index(row) : null;
            };
            const ask = (first, last, from, have) => {
              const key = `${first}:${last}:${from}:${have}`;
              if (st.asked === key) return;
              st.asked = key;
              const url = new URL(el.dataset.uiVirtualUrl, location.href);
              url.searchParams.set('first', first);
              url.searchParams.set('count', last - first + 1);
              url.searchParams.set('from', from);
              url.searchParams.set('have', have);
              // Datastar cancels an earlier request only when its URL is the same, and every range has its own URL, so this
              // script cancels the earlier request itself. A stale response then can't add rows that a newer one also adds.
              st.controller?.abort();
              st.controller = new AbortController();
              el.dispatchEvent(new CustomEvent('hw-range', { detail: { url: url.pathname + url.search, abort: st.controller } }));
              // A response that changes nothing leaves no trace, so ask again after a while if the view is still short of rows.
              clearTimeout(st.retry);
              st.retry = setTimeout(() => { st.asked = null; schedule(); }, 1500);
            };
            const check = () => {
              st.frame = 0;
              if (!el.isConnected) { stop(); return; }
              const t = total();
              if (!t) return;
              st.scroller ??= scrollParent(el);
              const n = needed(), over = overscan(), margin = Math.max(1, over >> 1);
              let lo = Math.max(0, n.first - over), hi = Math.min(t - 1, n.last + over);
              // A focused row stays mounted while it is within 100 rows of the view, so that focus isn't lost.
              const f = focusedIndex();
              if (f !== null && f >= lo - 100 && f <= hi + 100) { lo = Math.min(lo, f); hi = Math.max(hi, f); }
              // A repeated row can only come from a response that was applied twice. Keep the first of each.
              const seen = new Set();
              for (const row of rows()) { const i = index(row); if (seen.has(i)) row.remove(); else seen.add(i); }
              const rs = rows();
              if (!rs.length || rs.some((row, k) => k > 0 && index(row) !== index(rs[k - 1]) + 1)) { ask(lo, hi, 0, 0); return; }
              const first = index(rs[0]), last = index(rs.at(-1));
              const lowOk = first === 0 || n.first - first >= margin, highOk = last === t - 1 || last - n.last >= margin;
              if (!lowOk || !highOk) { ask(lo, hi, first, last - first + 1); return; }
              st.asked = null;
              clearTimeout(st.retry);
              let trimmed = false;
              for (const row of rs) {
                const i = index(row);
                if (i < lo - margin || i > hi + margin) { row.remove(); trimmed = true; }
              }
              if (trimmed) layout();
            };
            const schedule = () => { if (!st.frame) st.frame = requestAnimationFrame(check); };
            const onScroll = () => schedule();
            const target = () => (st.scroller === document.scrollingElement ? window : st.scroller);
            const observer = new MutationObserver(() => { st.asked = null; layout(); schedule(); });
            const stop = () => {
              observer.disconnect();
              clearTimeout(st.retry);
              target()?.removeEventListener('scroll', onScroll);
              states.delete(el);
            };
            st.scroller = scrollParent(el);
            target().addEventListener('scroll', onScroll, { passive: true });
            observer.observe(el, { childList: true });
            layout();
            schedule();
          };
          const scan = node => {
            if (node.nodeType !== 1) return;
            if (node.hasAttribute('data-ui-virtual')) attach(node);
            if (node.firstElementChild) for (const el of node.querySelectorAll('[data-ui-virtual]')) attach(el);
          };
          new MutationObserver(records => { for (const r of records) for (const n of r.addedNodes) scan(n); })
            .observe(document, { childList: true, subtree: true });
          if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => scan(document.documentElement));
          else scan(document.documentElement);
        })();
        """;
}
