namespace Hyper.UI;

internal static class VirtualScript
{
    public const string Source = """
        (() => {
          const lists = new Map();
          let sequence = 0;
          // Sparse Fenwick tree of differences from the estimate. Prefixes exclude the row at index.
          function measuredHeights(total, estimate) {
            const values = new Map(), sums = new Map();
            const stride = 2 ** Math.floor(Math.log2(total));
            function prefix(index) {
              let pixels = index * estimate;
              for (let i = index; i > 0; i -= i & -i) pixels += sums.get(i) ?? 0;
              return pixels;
            }
            function indexAt(pixels) {
              let index = 0;
              for (let bit = stride; bit >= 1; bit /= 2) {
                const next = index + bit;
                if (next > total) continue;
                const size = bit * estimate + (sums.get(next) ?? 0);
                if (pixels >= size) { pixels -= size; index = next; }
              }
              return index;
            }
            function set(index, size) {
              const delta = size - (values.get(index) ?? estimate);
              if (!delta) return;
              if (size === estimate) values.delete(index);
              else values.set(index, size);
              for (let i = index + 1; i <= total; i += i & -i) {
                const sum = (sums.get(i) ?? 0) + delta;
                if (sum) sums.set(i, sum);
                else sums.delete(i);
              }
            }
            return { prefix, indexAt, set, clear() { values.clear(); sums.clear(); } };
          }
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
            const sizes = el.dataset.uiVirtualSizing === 'measured' ? measuredHeights(total, height) : null;
            const prefixHeight = sizes ? sizes.prefix : i => i * height;
            const indexAt = sizes ? sizes.indexAt : y => Math.floor(y / height);
            const offsetY = () => (scroller ? scroller.getBoundingClientRect().top + scroller.clientTop : 0) - el.getBoundingClientRect().top;
            let from = 0, until = 0, width = el.getBoundingClientRect().width;
            function spacers() {
              top.style.height = prefixHeight(from) + 'px';
              bottom.style.height = (prefixHeight(total) - prefixHeight(until)) + 'px';
            }
            const measure = sizes && new ResizeObserver(entries => {
              if (!el.isConnected || !el.getClientRects().length) return;
              const offset = offsetY();
              const anchor = Math.max(0, Math.min(total, indexAt(offset)));
              const before = prefixHeight(anchor);
              const currentWidth = el.getBoundingClientRect().width;
              if (currentWidth !== width) {
                width = currentWidth;
                sizes.clear();
                for (const [i, row] of mounted) sizes.set(i, row.getBoundingClientRect().height);
              } else {
                for (const entry of entries) {
                  const i = Number(entry.target.dataset.vi);
                  if (mounted.get(i) === entry.target)
                    sizes.set(i, entry.borderBoxSize[0].blockSize);
                }
              }
              const delta = prefixHeight(anchor) - before;
              spacers();
              if (delta) target.scrollBy({ top: delta, behavior: 'instant' });
              schedule();
            });
            const cache = new Map();
            const mounted = new Map();
            for (const row of el.querySelectorAll(':scope > [data-vi]')) {
              const i = Number(row.dataset.vi);
              mounted.set(i, row);
              until = i + 1;
              measure?.observe(row, { box: 'border-box' });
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
                measure?.unobserve(row);
                row.remove();
                mounted.delete(i);
              }
              let before = bottom;
              for (let i = hi - 1; i >= lo; i--) {
                const row = cache.get(i);
                if (!mounted.has(i)) {
                  el.insertBefore(row, before);
                  mounted.set(i, row);
                  measure?.observe(row, { box: 'border-box' });
                }
                before = row;
              }
              from = lo;
              until = hi;
              spacers();
            }
            function update() {
              frame = 0;
              if (!el.isConnected || !el.getClientRects().length) return;
              const offset = offsetY();
              const extent = scroller ? scroller.clientHeight : innerHeight;
              if (extent <= 0 || offset >= prefixHeight(total) || offset + extent <= 0) return;
              const first = Math.max(0, indexAt(offset));
              const end = Math.min(total, sizes ? indexAt(offset + extent) + 1 : Math.ceil((offset + extent) / height));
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
              measure?.disconnect();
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
