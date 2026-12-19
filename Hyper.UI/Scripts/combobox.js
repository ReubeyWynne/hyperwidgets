(() => {
  const rootSelector = '[data-combobox]';
  const inputFor = (root) => root.querySelector('[data-combobox-input]');
  const valueFor = (root) => root.querySelector('[data-combobox-value]');
  const listFor = (root) => root.querySelector('[data-combobox-list]');
  const statusFor = (root) => root.querySelector('[data-combobox-status]');
  const emptyFor = (root) => root.querySelector('[data-combobox-empty]');
  const allOptions = (root) => [...(listFor(root)?.querySelectorAll('[role="option"]') ?? [])];
  const isDisabled = (el) => el.hasAttribute('disabled') || el.getAttribute('aria-disabled') === 'true';
  const isOpen = (root) => {
    const list = listFor(root);
    return Boolean(list && !list.hidden);
  };
  const enabledVisible = (root) => allOptions(root).filter((el) => !el.hidden && !isDisabled(el));

  const setActive = (root, option) => {
    for (const el of allOptions(root)) {
      if (el === option) el.setAttribute('data-active', 'true');
      else el.removeAttribute('data-active');
    }
    const input = inputFor(root);
    if (!input) return;
    if (option && option.id) {
      input.setAttribute('aria-activedescendant', option.id);
      option.scrollIntoView({ block: 'nearest' });
    } else {
      input.removeAttribute('aria-activedescendant');
    }
  };

  const activeOption = (root) => {
    const id = inputFor(root)?.getAttribute('aria-activedescendant');
    if (!id) return null;
    const hit = document.getElementById(id);
    return hit && listFor(root)?.contains(hit) && !hit.hidden && !isDisabled(hit) ? hit : null;
  };

  const notifyValue = (hidden, value) => {
    if (!hidden || hidden.value === value) return;
    hidden.value = value;
    hidden.dispatchEvent(new Event('input', { bubbles: true }));
    hidden.dispatchEvent(new Event('change', { bubbles: true }));
  };

  const filter = (root, rawTerm) => {
    const term = (rawTerm ?? '').trim().toLowerCase();
    const options = allOptions(root);
    let visibleCount = 0;
    for (const el of options) {
      const haystack = (el.dataset.choiceSearch || el.textContent || '').toLowerCase();
      const matched = term.length === 0 || haystack.includes(term);
      el.hidden = !matched;
      if (matched) visibleCount += 1;
    }
    const empty = emptyFor(root);
    if (empty) empty.hidden = visibleCount > 0;
    const status = statusFor(root);
    if (status) {
      if (visibleCount === 0) {
        status.textContent = empty?.textContent?.trim() || 'No matching options.';
      } else {
        const noun = visibleCount === 1 ? 'option' : 'options';
        status.textContent = term ? `${visibleCount} matching ${noun}` : `${visibleCount} ${noun}`;
      }
    }
    return enabledVisible(root);
  };

  const openList = (root, filterTerm) => {
    const list = listFor(root);
    const input = inputFor(root);
    if (!list || !input) return [];
    list.hidden = false;
    input.setAttribute('aria-expanded', 'true');
    return filter(root, filterTerm);
  };

  const closeList = (root) => {
    const list = listFor(root);
    const input = inputFor(root);
    if (list) list.hidden = true;
    if (input) input.setAttribute('aria-expanded', 'false');
    setActive(root, null);
  };

  const clearSelection = (root) => {
    root.dataset.selectedValue = '';
    root.dataset.selectedLabel = '';
    const input = inputFor(root);
    if (input) input.value = '';
    notifyValue(valueFor(root), '');
    for (const el of allOptions(root)) el.setAttribute('aria-selected', 'false');
  };

  const selectOption = (root, option) => {
    if (!option || isDisabled(option)) return;
    const val = option.dataset.choiceValue ?? '';
    const label = option.dataset.choiceLabel ?? '';
    root.dataset.selectedValue = val;
    root.dataset.selectedLabel = label;
    const input = inputFor(root);
    if (input) input.value = label;
    notifyValue(valueFor(root), val);
    for (const el of allOptions(root)) {
      el.setAttribute('aria-selected', el === option ? 'true' : 'false');
    }
    closeList(root);
    input?.focus();
  };

  document.addEventListener('input', (event) => {
    const input = event.target instanceof Element ? event.target.closest('[data-combobox-input]') : null;
    if (!input) return;
    const root = input.closest(rootSelector);
    if (!root) return;
    const hits = openList(root, input.value);
    setActive(root, hits[0] ?? null);
  });

  document.addEventListener('keydown', (event) => {
    if (event.isComposing) return;
    const input = event.target instanceof Element ? event.target.closest('[data-combobox-input]') : null;
    if (!input) return;
    const root = input.closest(rootSelector);
    if (!root) return;

    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const step = event.key === 'ArrowDown' ? 1 : -1;
      if (!isOpen(root)) {
        const term = input.value === (root.dataset.selectedLabel ?? '') ? '' : input.value;
        const hits = openList(root, term);
        if (!hits.length) {
          setActive(root, null);
          return;
        }
        const selected = hits.find((el) => el.getAttribute('aria-selected') === 'true');
        const next = selected ?? (step > 0 ? hits[0] : hits[hits.length - 1]);
        setActive(root, next);
        return;
      }
      const hits = enabledVisible(root);
      if (!hits.length) {
        setActive(root, null);
        return;
      }
      const index = hits.indexOf(activeOption(root));
      const next = hits[index < 0 && step < 0 ? hits.length - 1 : (index + step + hits.length) % hits.length];
      setActive(root, next);
      return;
    }

    if (event.key === 'Enter' && isOpen(root)) {
      const hit = activeOption(root);
      if (hit) {
        event.preventDefault();
        event.stopPropagation();
        selectOption(root, hit);
      }
      return;
    }

    if (event.key === 'Escape') {
      if (isOpen(root)) {
        event.preventDefault();
        event.stopPropagation();
        closeList(root);
        input.value = root.dataset.selectedLabel ?? '';
        input.focus();
      } else if (input.value || root.dataset.selectedValue) {
        event.preventDefault();
        event.stopPropagation();
        clearSelection(root);
        input.focus();
      }
    }
  });

  document.addEventListener('mousedown', (event) => {
    const target = event.target instanceof Element ? event.target : null;
    if (!target) return;
    if (target.closest('[data-combobox-list]') || target.closest('[data-combobox-toggle]')) {
      event.preventDefault();
    }
  });

  document.addEventListener('click', (event) => {
    const target = event.target instanceof Element ? event.target : null;
    if (!target) return;
    const toggle = target.closest('[data-combobox-toggle]');
    if (toggle) {
      const root = toggle.closest(rootSelector);
      const input = root && inputFor(root);
      if (!root || !input) return;
      if (isOpen(root)) {
        closeList(root);
      } else {
        const hits = openList(root, '');
        const selected = hits.find((el) => el.getAttribute('aria-selected') === 'true');
        setActive(root, selected ?? hits[0] ?? null);
      }
      input.focus();
      return;
    }

    const option = target.closest('[role="option"]');
    if (option) {
      const root = option.closest(rootSelector);
      if (!root) return;
      selectOption(root, option);
    }
  });

  const settle = (root) => {
    if (!isOpen(root)) return;
    closeList(root);
    const input = inputFor(root);
    if (!input) return;
    if (input.value.trim() === '') {
      clearSelection(root);
    } else {
      input.value = root.dataset.selectedLabel ?? '';
    }
  };

  document.addEventListener('pointerdown', (event) => {
    const target = event.target instanceof Node ? event.target : null;
    for (const root of document.querySelectorAll(rootSelector)) {
      if (target && root.contains(target)) continue;
      settle(root);
    }
  });

  document.addEventListener('focusout', (event) => {
    const input = event.target instanceof Element ? event.target.closest('[data-combobox-input]') : null;
    if (!input) return;
    const root = input.closest(rootSelector);
    if (!root) return;
    const next = event.relatedTarget;
    if (next instanceof Node && root.contains(next)) return;
    settle(root);
  });
})();
