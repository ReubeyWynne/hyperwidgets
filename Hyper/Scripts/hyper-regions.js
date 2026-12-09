import { action, actions, attribute, filtered, startPeeking, stopPeeking } from 'datastar';
const regions = new WeakMap();

action({
  name: 'hyperRegion',
  async apply(ctx, id, method, url, write) {
    const el = document.getElementById(id);
    if (!el?.hasAttribute('data-hyper-region')) return;
    const state = region(el);

    if (write) {
      state.read?.abort();
      startPeeking();
      let payload;
      try {
        payload = JSON.parse(JSON.stringify(filtered({ include: /.*/, exclude: /(^|\.)_/ })));
      } finally {
        stopPeeking();
      }
      el.setAttribute('aria-busy', 'true');
      const run = () => {
        if (regions.get(el) !== state || !el.isConnected) return;
        return actions[method](ctx, url, {
          payload, requestCancellation: 'disabled', retry: 'never',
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
    try {
      await actions[method](ctx, url, { requestCancellation: controller });
    } finally {
      if (state.read === controller) state.read = null;
    }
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
  name: 'hyper-load',
  apply({ el, error }) {
    const host = el.closest('[data-hyper-region]');
    if (host) {
      actions.hyperRegion({ el, error, cleanups: new Map() }, host.id, 'get',
        el.getAttribute('data-hyper-load'), false).catch(console.error);
    }
  },
});
