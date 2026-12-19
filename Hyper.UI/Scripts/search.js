(() => {
  const dialogSelector = 'dialog[data-search-dialog]';
  const inputFor = (dialog) => dialog.querySelector('[data-search-input]');
  const optionsFor = (dialog) => dialog.querySelector('[role="listbox"]');
  const clear = (dialog) => {
    dialog.querySelector('[role="option"][aria-selected="true"]')?.setAttribute('aria-selected', 'false');
    inputFor(dialog)?.removeAttribute('aria-activedescendant');
  };
  const selected = (dialog) => {
    const id = inputFor(dialog)?.getAttribute('aria-activedescendant');
    const hit = id && document.getElementById(id);
    return hit && optionsFor(dialog)?.contains(hit) ? hit : null;
  };
  document.addEventListener(
    'keydown',
    (event) => {
      if (event.isComposing) return;
      const dialog = document.querySelector(dialogSelector + '[open]');
      const input = dialog && inputFor(dialog);
      if (dialog && event.target === input && ['ArrowDown', 'ArrowUp'].includes(event.key)) {
        const hits = [...(optionsFor(dialog)?.querySelectorAll('[role="option"]') ?? [])];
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
      if (!target.open) target.showModal();
      inputFor(target)?.focus();
    },
    true,
  );
  document.addEventListener('input', (event) => {
    const dialog = event.target.closest?.(dialogSelector);
    if (dialog) clear(dialog);
  });
  document.addEventListener('click', (event) => {
    const hit = event.target.closest?.(dialogSelector + ' [role="option"]');
    const dialog = hit?.closest(dialogSelector);
    if (dialog?.open) dialog.close();
  });
  const watch = new MutationObserver((records) => {
    const dialog = records[0].target.closest(dialogSelector);
    if (dialog) clear(dialog);
  });
  document.addEventListener(
    'toggle',
    ({ target }) => {
      if (!target.matches(dialogSelector)) return;
      watch.disconnect();
      if (target.open) watch.observe(target, { childList: true, subtree: true });
      else clear(target);
    },
    true,
  );
})();
