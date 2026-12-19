(() => {
  const regionSelector = '[data-toast-region]';
  const toastSelector = '[data-toast]';
  const observed = new WeakSet();
  const announced = new WeakSet();
  const timers = new WeakMap();

  const toastsOf = (region) => [...region.querySelectorAll(':scope > ' + toastSelector)];

  const getState = (toast) => {
    let state = timers.get(toast);
    if (state) return state;
    const duration = Math.max(0, Number(toast.dataset.toastDuration) || 0);
    state = { id: null, startedAt: 0, remaining: duration, duration, hovered: false };
    timers.set(toast, state);
    return state;
  };

  const pauseToast = (toast) => {
    const state = timers.get(toast);
    if (!state || state.id === null) return;
    window.clearTimeout(state.id);
    state.id = null;
    state.remaining = Math.max(0, state.remaining - (Date.now() - state.startedAt));
  };

  const pauseRegion = (region) => {
    for (const toast of toastsOf(region)) pauseToast(toast);
  };

  const announce = (region, toast) => {
    if (announced.has(toast)) return;
    announced.add(toast);
    const title = toast.querySelector('[data-hw-part="toast-title"]')?.textContent?.trim();
    const message = toast.querySelector('[data-hw-part="toast-message"]')?.textContent?.trim();
    const text = [title, message].filter(Boolean).join('. ') || toast.textContent?.trim() || '';
    if (!text) return;
    const mode = toast.dataset.toastLiveMode === 'assertive' ? 'assertive' : 'polite';
    const live = region.querySelector(`[data-toast-live="${mode}"]`);
    if (!live) return;
    const seq = (Number(live.dataset.toastAnnounceSeq) || 0) + 1;
    live.dataset.toastAnnounceSeq = String(seq);
    live.textContent = '';
    window.setTimeout(() => {
      if (live.dataset.toastAnnounceSeq === String(seq)) live.textContent = text;
    }, 25);
  };

  const startTimer = (region, toast) => {
    if (toast.hidden || !toast.isConnected) return;
    const state = getState(toast);
    if (state.duration <= 0 || state.id !== null || state.hovered || region.contains(document.activeElement))
      return;
    if (state.remaining <= 0) {
      dismissToast(toast, false);
      return;
    }
    state.startedAt = Date.now();
    state.id = window.setTimeout(() => {
      state.id = null;
      state.remaining = 0;
      dismissToast(toast, false);
    }, state.remaining);
  };

  const resumeRegion = (region) => {
    if (region.contains(document.activeElement)) return;
    for (const toast of toastsOf(region)) {
      if (!toast.hidden) startTimer(region, toast);
    }
  };

  const syncQueue = (region) => {
    const max = Math.max(1, Number(region.dataset.toastMax) || 5);
    const list = toastsOf(region);
    for (let i = 0; i < list.length; i += 1) {
      const toast = list[i];
      const visible = i < max;
      toast.hidden = !visible;
      if (visible) {
        announce(region, toast);
        startTimer(region, toast);
      } else {
        pauseToast(toast);
      }
    }
  };

  const dismissToast = (toast, moveFocus) => {
    const region = toast.closest(regionSelector);
    const hadFocus = toast.contains(document.activeElement);
    pauseToast(toast);
    timers.delete(toast);
    toast.remove();
    if (!region) return;
    syncQueue(region);
    if (hadFocus || moveFocus) {
      const next = region.querySelector(
        `${toastSelector}:not([hidden]) [data-toast-dismiss], ${toastSelector}:not([hidden]) [data-toast-action], ${toastSelector}:not([hidden]) button, ${toastSelector}:not([hidden]) a[href]`,
      );
      next?.focus({ preventScroll: true });
    }
  };

  const watchRegion = (region) => {
    if (observed.has(region)) return;
    observed.add(region);
    new MutationObserver(() => syncQueue(region)).observe(region, { childList: true });
    syncQueue(region);
  };

  const init = () => {
    for (const region of document.querySelectorAll(regionSelector)) watchRegion(region);
    if (!document.body) return;
    new MutationObserver((records) => {
      for (const record of records) {
        for (const node of record.addedNodes) {
          if (!(node instanceof Element)) continue;
          if (node.matches(regionSelector)) watchRegion(node);
          for (const region of node.querySelectorAll(regionSelector)) watchRegion(region);
        }
      }
    }).observe(document.body, { childList: true, subtree: true });
  };

  document.addEventListener('click', (event) => {
    const target = event.target;
    if (!(target instanceof Element)) return;
    const dismiss = target.closest(toastSelector + ' [data-toast-dismiss]');
    if (dismiss) {
      const toast = dismiss.closest(toastSelector);
      if (toast) dismissToast(toast, toast.contains(document.activeElement));
      return;
    }
    const action = target.closest(toastSelector + ' [data-toast-action]');
    if (action) {
      const toast = action.closest(toastSelector);
      if (toast) {
        queueMicrotask(() => {
          if (toast.isConnected) dismissToast(toast, toast.contains(document.activeElement));
        });
      }
    }
  });

  document.addEventListener('keydown', (event) => {
    if (event.key !== 'Escape' || event.defaultPrevented) return;
    const toast =
      document.activeElement instanceof Element ? document.activeElement.closest(toastSelector) : null;
    if (!toast) return;
    event.preventDefault();
    dismissToast(toast, true);
  });

  document.addEventListener('focusin', (event) => {
    const region = event.target instanceof Element ? event.target.closest(regionSelector) : null;
    if (region) pauseRegion(region);
  });

  document.addEventListener('focusout', (event) => {
    const region = event.target instanceof Element ? event.target.closest(regionSelector) : null;
    if (!region) return;
    queueMicrotask(() => {
      if (!region.contains(document.activeElement)) resumeRegion(region);
    });
  });

  document.addEventListener(
    'pointerenter',
    (event) => {
      if (event.pointerType === 'touch' || !(event.target instanceof Element)) return;
      if (!event.target.matches(toastSelector)) return;
      const state = getState(event.target);
      state.hovered = true;
      pauseToast(event.target);
    },
    true,
  );

  document.addEventListener(
    'pointerleave',
    (event) => {
      if (event.pointerType === 'touch' || !(event.target instanceof Element)) return;
      if (!event.target.matches(toastSelector)) return;
      const state = getState(event.target);
      state.hovered = false;
      const region = event.target.closest(regionSelector);
      if (region) startTimer(region, event.target);
    },
    true,
  );

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
