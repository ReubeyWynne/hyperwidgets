import { action, actions, attribute, effect, filtered, root, startPeeking, stopPeeking } from 'datastar';
const regions = new WeakMap();

action({
  name: 'hyperRegion',
  async apply(ctx, id, method, url, write, remember, options) {
    const el = document.getElementById(id);
    if (!el?.hasAttribute('data-hyper-region')) return;
    const state = region(el);
    const alert = errorAlert(el);
    if (alert) alert.hidden = true;
    state.failed = null;

    if (write) {
      state.read?.abort();
      startPeeking();
      let payload;
      try {
        payload = JSON.parse(
          JSON.stringify(
            filtered({ include: options?.filterSignals?.include ?? /(?!)/, exclude: /(^|\.)_/ }),
          ),
        );
      } finally {
        stopPeeking();
      }
      el.setAttribute('aria-busy', 'true');
      const run = () => {
        if (regions.get(el) !== state || !el.isConnected) return;
        return actions[method](ctx, url, {
          payload,
          requestCancellation: 'disabled',
          retry: 'never',
          retryMaxCount: 0,
        });
      };
      const pending = state.write ? state.write.then(run, run) : Promise.resolve().then(run);
      state.write = pending;
      try {
        await pending;
      } finally {
        if (state.write === pending) {
          state.write = null;
          el.removeAttribute('aria-busy');
        }
      }
      return;
    }

    if (state.write) return;
    state.read?.abort();
    const controller = new AbortController();
    state.read = controller;
    let failed = false;
    const onFetch = (e) => {
      if (e.detail?.el === ctx.el && (e.detail.type === 'error' || e.detail.type === 'retries-failed')) {
        failed = true;
      }
    };
    document.addEventListener?.('datastar-fetch', onFetch);
    try {
      await actions[method](ctx, url, {
        filterSignals: { include: /(?!)/ },
        requestCancellation: controller,
        retry: 'never',
        retryMaxCount: 0,
      });
    } catch {
      failed = true;
    } finally {
      document.removeEventListener?.('datastar-fetch', onFetch);
    }
    const current = state.read === controller && !controller.signal.aborted;
    if (current) state.read = null;
    if (!current || regions.get(el) !== state || !el.isConnected) return;
    if (failed) {
      renderReadError(el, id, state, { method, url, remember });
      return;
    }
    // The refresh URL's query string becomes the page's, so a reload or a shared link restores this state.
    if (remember) {
      const next = location.pathname + new URL(url, location.href).search + location.hash;
      if (next !== location.pathname + location.search + location.hash)
        history.replaceState(history.state, '', next);
    }
  },
});

// The server renders the alert inside the region, in a hidden element with its own Retry button, so the script builds
// no markup. A failed read shows it below the content, and the next request hides it again.
function errorAlert(el) {
  return el.querySelector?.(':scope > [data-hyper-error]') ?? null;
}

function renderReadError(el, id, state, request) {
  state.failed = request;
  (document.getElementById(`${id}-content`) ?? el).removeAttribute?.('aria-busy');
  const alert = errorAlert(el);
  if (alert) alert.hidden = false;
}

// The alert's Retry button runs this, so the server-rendered button repeats the request that failed, with its query string.
action({
  name: 'hyperRetry',
  async apply(ctx, id) {
    const failed = regions.get(document.getElementById(id))?.failed;
    if (failed) await actions.hyperRegion(ctx, id, failed.method, failed.url, false, failed.remember);
  },
});

function region(el) {
  let state = regions.get(el);
  if (!state) {
    state = { read: null, write: null };
    regions.set(el, state);
  }
  return state;
}

attribute({
  name: 'hyper-region',
  apply({ el }) {
    const state = region(el);
    return () => {
      state.read?.abort();
      regions.delete(el);
    };
  },
});

attribute({
  name: 'hyper-persist',
  apply({ value }) {
    const { name, key } = JSON.parse(value);
    return effect(() => {
      const current = root[name];
      if (current !== undefined) window.hyperStorage.save(key, current);
    });
  },
});
