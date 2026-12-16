namespace Hyper.UI;

internal static class VirtualScript
{
    public const string Source = """
        (() => {
          const lists = new Map();
          let sequence = 0;
          function mount(el) {
            const top = el.querySelector(':scope > [data-vtop]');
            const bottom = el.querySelector(':scope > [data-vbottom]');
            const { uiVirtual: prefix, uiVirtualUrl: url } = el.dataset;
            const total = Number(el.dataset.uiVirtualTotal);
            const height = Number(el.dataset.uiVirtualRow);
            const over = Number(el.dataset.uiVirtualOverscan);
            if (!top || !bottom || !total) return;
            let scroller = el.parentElement;
            while (scroller && !/auto|scroll/.test(getComputedStyle(scroller).overflowY)) scroller = scroller.parentElement;
            const target = scroller || window;
            const cache = new Map();
            const mounted = new Map();
            for (const row of el.querySelectorAll(':scope > [data-vi]')) {
              const i = Number(row.dataset.vi);
              mounted.set(i, row);
              cache.set(i, row);
            }
            let lastMove = performance.now(), lead = over, latency = 100;
            let frame = 0, pending = null, failed = null, previous = 0, direction = 1;
            const retry = document.createElement('button');
            retry.type = 'button';
            retry.className = 'ui-btn ui-outline ui-virtual-retry';
            retry.textContent = 'Retry loading rows';
            retry.hidden = true;
            retry.onclick = () => {
              failed = null;
              el.focus({ preventScroll: true });
              schedule();
            };
            el.append(retry);

            function schedule() {
              if (!frame) frame = requestAnimationFrame(update);
            }
            function cancel() {
              if (!pending) return;
              const job = pending;
              pending = null;
              job.abort.abort();
              job.slot.remove();
              el.removeAttribute('aria-busy');
            }
            function request(first, end) {
              const id = ++sequence;
              const started = performance.now();
              const slot = document.createElement('div');
              slot.hidden = true;
              slot.id = prefix + '-request-' + id;
              el.append(slot);
              const abort = new AbortController();
              const job = pending = { first, end, slot, abort };
              const range = new URL(url, location.href);
              range.searchParams.set('first', first);
              range.searchParams.set('count', end - first);
              range.searchParams.set('request', id);
              el.setAttribute('aria-busy', 'true');
              const done = () => {
                if (pending !== job) return;
                pending = null;
                el.removeAttribute('aria-busy');
                const result = document.getElementById(slot.id);
                const rows = result?.parentElement === el ? [...result.children] : [];
                if (rows.length === end - first && rows.every((r, k) => r.dataset.vi === String(first + k))) {
                  latency = (latency + performance.now() - started) / 2;
                  rows.forEach((row, k) => {
                    row.remove();
                    cache.set(first + k, row);
                  });
                } else failed = { first, end };
                if (result?.parentElement === el) result.remove();
                schedule();
              };
              el.dispatchEvent(new CustomEvent('hw-range', { detail: { url: range.pathname + range.search, abort, done } }));
            }
            function render(lo, hi) {
              for (const [i, row] of mounted) {
                if (i >= lo && i < hi) continue;
                if (row.contains(document.activeElement)) el.focus({ preventScroll: true });
                row.remove();
                mounted.delete(i);
              }
              let before = bottom;
              for (let i = hi - 1; i >= lo; i--) {
                const row = cache.get(i);
                if (!mounted.has(i)) {
                  el.insertBefore(row, before);
                  mounted.set(i, row);
                }
                before = row;
              }
              top.style.height = lo * height + 'px';
              bottom.style.height = (total - hi) * height + 'px';
            }
            function update() {
              frame = 0;
              if (!el.isConnected || !el.getClientRects().length) return;
              const offset = (scroller ? scroller.getBoundingClientRect().top + scroller.clientTop : 0) - el.getBoundingClientRect().top;
              const extent = scroller ? scroller.clientHeight : innerHeight;
              if (extent <= 0 || offset >= total * height || offset + extent <= 0) return;
              const first = Math.max(0, Math.floor(offset / height));
              const end = Math.min(total, Math.ceil((offset + extent) / height));
              if (first !== previous) {
                const now = performance.now();
                const distance = Math.abs(first - previous);
                const speed = distance / Math.max(16, now - lastMove);
                direction = Math.sign(first - previous);
                lead = distance * height > extent ? over : Math.min(120, Math.max(over, Math.ceil(speed * latency) + 8));
                previous = first;
                lastMove = now;
              }
              let lo = Math.max(0, first - over), hi = Math.min(total, end + over);
              const focus = document.activeElement?.closest('[data-vi]');
              if (focus?.parentElement === el) {
                const i = Number(focus.dataset.vi);
                if (i >= lo - 32 && i < hi + 32) { lo = Math.min(i, lo); hi = Math.max(i + 1, hi); }
              }
              for (const i of cache.keys()) {
                if (i < lo - 160 || i >= hi + 160) cache.delete(i);
              }
              let start = first;
              while (start < end && !cache.has(start)) start++;
              if (start < end) {
                let stop = start + 1;
                while (start > lo && cache.has(start - 1)) start--;
                while (stop < hi && cache.has(stop)) stop++;
                render(start, stop);
              } else render(first, first);

              const min = Math.max(0, Math.min(lo, first - (direction < 0 ? lead : over)));
              const max = Math.min(total, Math.max(hi, end + (direction > 0 ? lead : over)));
              const relevant = job => job && job.first < max && job.end > min;
              if (!relevant(failed)) failed = null;
              retry.hidden = !failed;
              if (failed) { retry.style.top = Math.max(0, offset) + 'px'; return; }
              if (pending && relevant(pending) && (start < end || (pending.first < end && pending.end > first))) return;
              cancel();
              let missing = first;
              while (missing < max && cache.has(missing)) missing++;
              if (missing === max) {
                missing = first - 1;
                while (missing >= min && cache.has(missing)) missing--;
                if (missing < min) return;
              }
              let left = missing, right = missing + 1;
              const back = missing < first ? 127 : Math.min(over, 32);
              while (left > 0 && missing - left < back && !cache.has(left - 1)) left--;
              while (right < total && right - left < 128 && !cache.has(right)) right++;
              request(left, right);
            }
            const resize = new ResizeObserver(schedule);
            resize.observe(scroller || document.documentElement);
            resize.observe(el);
            target.addEventListener('scroll', schedule, { passive: true });
            window.addEventListener('resize', schedule);
            el.addEventListener('focusout', schedule);
            lists.set(el, { bottom, prefix, retry, stop() {
              cancel();
              cancelAnimationFrame(frame);
              resize.disconnect();
              target.removeEventListener('scroll', schedule);
              window.removeEventListener('resize', schedule);
              el.removeEventListener('focusout', schedule);
              retry.remove();
              lists.delete(el);
            } });
            schedule();
          }
          function scan(node) {
            if (node.nodeType !== 1 || !node.isConnected) return;
            if (node.matches('[data-ui-virtual]') && !lists.has(node)) mount(node);
            for (const el of node.querySelectorAll('[data-ui-virtual]')) if (!lists.has(el)) mount(el);
          }
          function start() {
            new MutationObserver(records => {
              for (const [el, state] of lists) {
                if (!el.isConnected || state.bottom.parentElement !== el || el.dataset.uiVirtual !== state.prefix || !state.retry.isConnected) {
                  state.stop();
                  if (el.isConnected) mount(el);
                }
              }
              for (const record of records) for (const node of record.addedNodes) scan(node);
            }).observe(document, { childList: true, subtree: true, attributeFilter: ['data-ui-virtual'] });
            scan(document.documentElement);
          }
          if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
          else start();
        })();
        """;
}
