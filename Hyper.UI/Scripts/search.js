(() => {
  const dialogSelector = 'dialog[data-search-dialog]';
  const inputFor = (dialog) => dialog.querySelector('[data-search-input]');
  const optionsFor = (dialog) => dialog.querySelector('[role="listbox"]');
  const isDisabled = (el) => el.hasAttribute('disabled') || el.getAttribute('aria-disabled') === 'true';
  const isVisible = (el) => !el.hidden && !el.closest('[hidden]');
  const enabledOptions = (dialog) =>
    [...(optionsFor(dialog)?.querySelectorAll('[role="option"]') ?? [])].filter(
      (el) => isVisible(el) && !isDisabled(el),
    );
  const clear = (dialog) => {
    dialog.querySelector('[role="option"][aria-selected="true"]')?.setAttribute('aria-selected', 'false');
    inputFor(dialog)?.removeAttribute('aria-activedescendant');
  };
  const selected = (dialog) => {
    const id = inputFor(dialog)?.getAttribute('aria-activedescendant');
    const hit = id && document.getElementById(id);
    return hit && optionsFor(dialog)?.contains(hit) && isVisible(hit) && !isDisabled(hit) ? hit : null;
  };
  const returnFocus = new WeakMap();
  const saveOpener = (dialog, source) => {
    const opener = source instanceof HTMLElement ? source : document.activeElement;
    if (opener instanceof HTMLElement && !dialog.contains(opener)) returnFocus.set(dialog, opener);
  };
  const restoreOpener = (dialog) => {
    if (!returnFocus.has(dialog)) return;
    const opener = returnFocus.get(dialog);
    returnFocus.delete(dialog);
    const active = document.activeElement;
    if (
      opener.isConnected &&
      !dialog.contains(opener) &&
      (active === null || active === document.body || dialog.contains(active))
    ) {
      opener.focus({ preventScroll: true });
    }
  };
  const watch = new MutationObserver((records) => {
    const dialog = records[0].target.closest(dialogSelector);
    if (dialog) clear(dialog);
  });
  const observe = (dialog) => {
    watch.disconnect();
    if (dialog.open) watch.observe(dialog, { childList: true, subtree: true });
  };
  const filterLocal = (dialog) => {
    const term = (inputFor(dialog)?.value ?? '').trim().toLowerCase();
    const options = [...(optionsFor(dialog)?.querySelectorAll('[role="option"]') ?? [])];
    let visibleCount = 0;
    for (const el of options) {
      const haystack = (el.dataset.commandSearch || el.textContent || '').toLowerCase();
      const matched = term.length === 0 || haystack.includes(term);
      el.hidden = !matched;
      if (matched) visibleCount += 1;
    }
    for (const group of dialog.querySelectorAll('[data-palette-group]')) {
      group.hidden = ![...group.querySelectorAll('[role="option"]')].some((el) => !el.hidden);
    }
    const empty = dialog.querySelector('[data-palette-empty]');
    if (empty) empty.hidden = visibleCount > 0;
    const status = dialog.querySelector('[data-palette-status]');
    if (status) {
      const noun = visibleCount === 1 ? 'command' : 'commands';
      status.textContent = term ? `${visibleCount} matching ${noun}` : `${visibleCount} ${noun}`;
    }
  };
  document.addEventListener(
    'command',
    (event) => {
      const target = event.target;
      if (
        !(target instanceof HTMLDialogElement) ||
        !target.matches(dialogSelector) ||
        event.command !== 'show-modal'
      )
        return;
      saveOpener(target, event.source);
      requestAnimationFrame(() => {
        if (!target.open) return;
        observe(target);
        const input = inputFor(target);
        if (input) {
          input.focus();
          input.select?.();
        }
      });
    },
    true,
  );
  document.addEventListener(
    'keydown',
    (event) => {
      if (event.isComposing) return;
      const dialog = document.querySelector(dialogSelector + '[open]');
      const input = dialog && inputFor(dialog);
      if (dialog && event.target === input && ['ArrowDown', 'ArrowUp'].includes(event.key)) {
        const hits = enabledOptions(dialog);
        if (!hits.length) return;
        event.preventDefault();
        const index = hits.indexOf(selected(dialog));
        const step = event.key === 'ArrowDown' ? 1 : -1;
        const next =
          hits[index < 0 && step < 0 ? hits.length - 1 : (index + step + hits.length) % hits.length];
        clear(dialog);
        next.setAttribute('aria-selected', 'true');
        input.setAttribute('aria-activedescendant', next.id);
        next.scrollIntoView({ block: 'nearest' });
        return;
      }
      if (dialog && event.target === input && event.key === 'Enter') {
        const hit = selected(dialog);
        if (hit) {
          event.preventDefault();
          event.stopPropagation();
          hit.click();
        }
        return;
      }
      const openShortcut = (event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k';
      const slashShortcut = !event.ctrlKey && !event.metaKey && !event.altKey && event.key === '/';
      if (!openShortcut && !slashShortcut) return;
      if (
        slashShortcut &&
        event.target instanceof HTMLElement &&
        (event.target.matches('input, textarea, select') || event.target.isContentEditable)
      )
        return;
      const target = document.querySelector(dialogSelector);
      if (!target) return;
      event.preventDefault();
      if (!target.open) {
        saveOpener(target, document.activeElement);
        target.showModal();
        observe(target);
      }
      const targetInput = inputFor(target);
      if (targetInput) {
        targetInput.focus();
        targetInput.select?.();
      }
    },
    true,
  );
  document.addEventListener('input', (event) => {
    const dialog = event.target.closest?.(dialogSelector);
    if (!dialog) return;
    if (dialog.dataset.paletteFilter === 'local') filterLocal(dialog);
    clear(dialog);
  });
  document.addEventListener(
    'click',
    (event) => {
      const hit = event.target.closest?.(dialogSelector + ' [role="option"]');
      if (!hit) return;
      if (isDisabled(hit)) {
        event.preventDefault();
        event.stopPropagation();
        return;
      }
      const dialog = hit.closest(dialogSelector);
      if (dialog?.open) dialog.close();
    },
    true,
  );
  document.addEventListener(
    'close',
    ({ target }) => {
      if (!(target instanceof HTMLDialogElement) || !target.matches(dialogSelector)) return;
      watch.disconnect();
      clear(target);
      restoreOpener(target);
    },
    true,
  );
  document.addEventListener(
    'toggle',
    ({ target }) => {
      if (!target.matches(dialogSelector)) return;
      if (target.open) observe(target);
      else {
        watch.disconnect();
        clear(target);
      }
    },
    true,
  );
})();
