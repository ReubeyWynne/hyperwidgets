(() => {
  const rootSelector = '[data-combobox]';
  const textToken = '__hw_choice_text__';
  const cursorToken = '__hw_choice_cursor__';
  const stateMap = new WeakMap();

  const inputFor = (root) => root.querySelector('[data-combobox-input]');
  const valueFor = (root) => root.querySelector('[data-combobox-value]');
  const listFor = (root) => root.querySelector('[data-combobox-list]');
  const statusFor = (root) => root.querySelector('[data-combobox-status]');
  const emptyFor = (root) => root.querySelector('[data-combobox-empty]');
  const allOptions = (root) => [...(listFor(root)?.querySelectorAll('[role="option"]') ?? [])];
  const isDisabled = (el) => el.hasAttribute('disabled') || el.getAttribute('aria-disabled') === 'true';
  const isRemote = (root) => root.dataset.comboboxMode === 'remote' && Boolean(root.dataset.comboboxUrl);
  const isOpen = (root) => {
    const list = listFor(root);
    return Boolean(list && !list.hidden);
  };
  const enabledVisible = (root) => allOptions(root).filter((el) => !el.hidden && !isDisabled(el));

  const getState = (root) => {
    let state = stateMap.get(root);
    if (!state) {
      state = {
        instance: Symbol('combobox'),
        seq: 0,
        timer: null,
        controller: null,
        lastQuery: '',
        nextCursor: null,
        lastFailed: null,
      };
      stateMap.set(root, state);
    }
    return state;
  };

  const clearLoadingUi = (root) => {
    inputFor(root)?.removeAttribute('aria-busy');
    listFor(root)?.querySelector('[data-combobox-loading]')?.remove();
  };

  const invalidate = (root, { clearLoading = true } = {}) => {
    const state = stateMap.get(root);
    if (!state) {
      if (clearLoading) clearLoadingUi(root);
      return;
    }
    if (state.timer !== null) {
      clearTimeout(state.timer);
      state.timer = null;
    }
    state.seq += 1;
    if (state.controller) {
      const prev = state.controller;
      state.controller = null;
      prev.abort();
    }
    if (clearLoading) clearLoadingUi(root);
  };

  const extractHtml = (responseText, contentType) => {
    if ((contentType || '').includes('text/event-stream') || responseText.includes('data: elements ')) {
      return responseText
        .split(/\r?\n/)
        .filter((line) => line.startsWith('data: elements '))
        .map((line) => line.slice('data: elements '.length))
        .join('\n');
    }
    return responseText;
  };

  const buildUrl = (root, term, cursor) => {
    const template =
      cursor && root.dataset.comboboxCursorUrl
        ? root.dataset.comboboxCursorUrl
        : root.dataset.comboboxUrl || '';
    let url = template.replace(textToken, encodeURIComponent(term ?? ''));
    if (cursor) url = url.replace(cursorToken, encodeURIComponent(cursor));
    return url;
  };

  const ensureEmptyEl = (root, list) => {
    let empty = list.querySelector('[data-combobox-empty]');
    if (!empty) {
      empty = document.createElement('div');
      empty.className = 'ui-combobox-empty';
      empty.setAttribute('data-combobox-empty', '');
      empty.textContent = root.dataset.comboboxEmptyText || 'No matching options.';
      list.appendChild(empty);
    }
    return empty;
  };

  const showLoading = (root, append) => {
    const list = listFor(root);
    const input = inputFor(root);
    if (!list) return;
    if (input) input.setAttribute('aria-busy', 'true');
    if (!append) {
      for (const el of allOptions(root)) el.remove();
      setActive(root, null);
    }
    list.querySelector('[data-combobox-error]')?.remove();
    list.querySelector('[data-combobox-more]')?.remove();
    const empty = emptyFor(root);
    if (empty) empty.hidden = true;
    let loading = list.querySelector('[data-combobox-loading]');
    if (!loading) {
      loading = document.createElement('div');
      loading.className = 'ui-combobox-loading';
      loading.setAttribute('data-combobox-loading', '');
      loading.textContent = 'Loading\u2026';
      list.appendChild(loading);
    }
    const status = statusFor(root);
    if (status) status.textContent = 'Loading options\u2026';
  };

  const showError = (root) => {
    const list = listFor(root);
    if (!list) return;
    list.querySelector('[data-combobox-loading]')?.remove();
    list.querySelector('[data-combobox-error]')?.remove();
    list.querySelector('[data-combobox-more]')?.remove();
    const empty = emptyFor(root);
    if (empty) empty.hidden = true;
    const error = document.createElement('div');
    error.className = 'ui-combobox-error';
    error.setAttribute('data-combobox-error', '');
    error.setAttribute('role', 'alert');
    const message = document.createElement('span');
    message.textContent = 'Could not load options.';
    const retry = document.createElement('button');
    retry.type = 'button';
    retry.className = 'ui-btn ui-outline ui-combobox-retry';
    retry.setAttribute('data-combobox-retry', '');
    retry.textContent = 'Retry';
    error.append(message, ' ', retry);
    list.appendChild(error);
    const status = statusFor(root);
    if (status) status.textContent = 'Could not load options.';
  };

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
    if (isRemote(root)) return enabledVisible(root);
    return filter(root, filterTerm);
  };

  const closeList = (root) => {
    if (isRemote(root)) invalidate(root);
    const list = listFor(root);
    const input = inputFor(root);
    if (list) list.hidden = true;
    if (input) input.setAttribute('aria-expanded', 'false');
    setActive(root, null);
  };

  const clearSelection = (root) => {
    if (isRemote(root)) invalidate(root);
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

  const fetchRemote = async (root, queryText, cursor = null, append = false) => {
    const list = listFor(root);
    const input = inputFor(root);
    if (!list || !input) return;

    const state = getState(root);
    invalidate(root, { clearLoading: false });
    state.seq += 1;
    const reqSeq = state.seq;
    const inst = state.instance;
    const expectedQuery = queryText ?? '';
    state.lastQuery = expectedQuery;
    state.lastFailed = null;
    if (!append) state.nextCursor = null;

    const controller = new AbortController();
    state.controller = controller;
    const isCurrent = () =>
      stateMap.get(root) === state &&
      state.instance === inst &&
      state.seq === reqSeq &&
      root.isConnected &&
      isOpen(root);

    showLoading(root, append);

    try {
      const res = await fetch(buildUrl(root, expectedQuery, cursor), {
        method: (root.dataset.comboboxMethod || 'GET').toUpperCase(),
        headers: {
          'Datastar-Request': 'true',
          Accept: 'text/event-stream, text/html',
        },
        signal: controller.signal,
      });
      if (!isCurrent()) return;
      if (!res.ok) throw new Error('HTTP ' + res.status);
      const text = await res.text();
      if (!isCurrent()) return;

      const html = extractHtml(text, res.headers.get('content-type'));
      const tpl = document.createElement('template');
      tpl.innerHTML = html;
      const resultsEl = tpl.content.querySelector('[data-combobox-results]');
      const echoed = resultsEl?.getAttribute('data-choice-query') ?? null;
      if (echoed !== null && echoed !== expectedQuery) return;

      if (state.controller === controller) state.controller = null;
      input.removeAttribute('aria-busy');
      list.querySelector('[data-combobox-loading]')?.remove();
      list.querySelector('[data-combobox-error]')?.remove();
      list.querySelector('[data-combobox-more]')?.remove();

      const incoming = [...(resultsEl ?? tpl.content).querySelectorAll('[role="option"]')];
      const selectedValue = root.dataset.selectedValue ?? '';
      const existingValues = new Set(
        append ? allOptions(root).map((el) => el.dataset.choiceValue ?? '') : [],
      );
      if (!append) {
        for (const el of allOptions(root)) el.remove();
      }
      const empty = ensureEmptyEl(root, list);
      const added = [];
      for (const opt of incoming) {
        const val = opt.dataset.choiceValue ?? '';
        if (append && existingValues.has(val)) continue;
        existingValues.add(val);
        opt.setAttribute('aria-selected', selectedValue !== '' && val === selectedValue ? 'true' : 'false');
        list.insertBefore(opt, empty);
        added.push(opt);
      }

      const totalCount = allOptions(root).length;
      if (totalCount === 0) {
        const incomingEmpty = (resultsEl ?? tpl.content).querySelector('[data-combobox-empty]');
        empty.textContent =
          incomingEmpty?.textContent?.trim() || root.dataset.comboboxEmptyText || 'No matching options.';
        empty.hidden = false;
      } else {
        empty.hidden = true;
      }

      const nextCursor = resultsEl?.getAttribute('data-choice-next-cursor') || null;
      if (nextCursor && root.dataset.comboboxCursorUrl) {
        state.nextCursor = nextCursor;
        const more = document.createElement('button');
        more.type = 'button';
        more.className = 'ui-btn ui-outline ui-combobox-more';
        more.setAttribute('data-combobox-more', '');
        more.textContent = 'Load more';
        list.appendChild(more);
      } else {
        state.nextCursor = null;
      }

      const status = statusFor(root);
      if (status) {
        if (totalCount === 0) {
          status.textContent = empty.textContent.trim();
        } else {
          const noun = totalCount === 1 ? 'option' : 'options';
          const trimmed = expectedQuery.trim();
          status.textContent = trimmed ? `${totalCount} matching ${noun}` : `${totalCount} ${noun}`;
        }
      }

      if (!append) {
        const hits = enabledVisible(root);
        const selectedOpt =
          expectedQuery.trim() === '' ? hits.find((el) => el.getAttribute('aria-selected') === 'true') : null;
        setActive(root, selectedOpt ?? hits[0] ?? null);
      } else if (!activeOption(root)) {
        const firstAdded = added.find((el) => !isDisabled(el));
        setActive(root, firstAdded ?? null);
      }
    } catch (err) {
      if (err?.name === 'AbortError' || !isCurrent()) return;
      if (state.controller === controller) state.controller = null;
      input.removeAttribute('aria-busy');
      state.lastFailed = { queryText: expectedQuery, cursor, append };
      showError(root);
    }
  };

  const scheduleRemote = (root, queryText, immediate = false) => {
    const list = listFor(root);
    const input = inputFor(root);
    if (!list || !input) return;

    invalidate(root, { clearLoading: false });
    list.hidden = false;
    input.setAttribute('aria-expanded', 'true');

    const rawDebounce = Number.parseInt(root.dataset.comboboxDebounce ?? '150', 10);
    const debounce = Number.isNaN(rawDebounce) ? 150 : Math.max(0, rawDebounce);
    if (immediate || debounce === 0) {
      fetchRemote(root, queryText, null, false);
      return;
    }

    const state = getState(root);
    showLoading(root, false);
    state.timer = setTimeout(() => {
      state.timer = null;
      if (isOpen(root) && root.isConnected) {
        fetchRemote(root, queryText, null, false);
      }
    }, debounce);
  };

  const observer = new MutationObserver((mutations) => {
    for (const mutation of mutations) {
      for (const node of mutation.removedNodes) {
        if (!(node instanceof Element)) continue;
        if (node.matches(rootSelector) && !node.isConnected) invalidate(node);
        for (const nested of node.querySelectorAll(rootSelector)) {
          if (!nested.isConnected) invalidate(nested);
        }
      }
    }
  });
  observer.observe(document.documentElement, { childList: true, subtree: true });

  document.addEventListener('input', (event) => {
    const input = event.target instanceof Element ? event.target.closest('[data-combobox-input]') : null;
    if (!input) return;
    const root = input.closest(rootSelector);
    if (!root) return;
    if (isRemote(root)) {
      scheduleRemote(root, input.value, false);
      return;
    }
    const hits = openList(root, input.value);
    setActive(root, hits[0] ?? null);
  });

  document.addEventListener('keydown', (event) => {
    if (event.isComposing) return;
    const target = event.target instanceof Element ? event.target : null;
    if (!target) return;
    const root = target.closest(rootSelector);
    if (!root) return;
    const input = inputFor(root);
    if (!input) return;

    if (event.key === 'Escape') {
      if (isOpen(root)) {
        event.preventDefault();
        event.stopPropagation();
        closeList(root);
        input.value = root.dataset.selectedLabel ?? '';
        input.focus();
      } else if (target === input && (input.value || root.dataset.selectedValue)) {
        event.preventDefault();
        event.stopPropagation();
        clearSelection(root);
        input.focus();
      }
      return;
    }

    if (target !== input) return;

    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const step = event.key === 'ArrowDown' ? 1 : -1;
      if (!isOpen(root)) {
        const term = input.value === (root.dataset.selectedLabel ?? '') ? '' : input.value;
        if (isRemote(root)) {
          scheduleRemote(root, term, true);
          return;
        }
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
      } else if (isRemote(root)) {
        scheduleRemote(root, '', true);
      } else {
        const hits = openList(root, '');
        const selected = hits.find((el) => el.getAttribute('aria-selected') === 'true');
        setActive(root, selected ?? hits[0] ?? null);
      }
      input.focus();
      return;
    }

    const retry = target.closest('[data-combobox-retry]');
    if (retry) {
      const root = retry.closest(rootSelector);
      const input = root && inputFor(root);
      if (!root || !input || !isRemote(root)) return;
      event.stopPropagation();
      const failed = getState(root).lastFailed;
      fetchRemote(
        root,
        failed ? failed.queryText : input.value,
        failed ? failed.cursor : null,
        Boolean(failed?.append),
      );
      input.focus();
      return;
    }

    const more = target.closest('[data-combobox-more]');
    if (more) {
      const root = more.closest(rootSelector);
      const input = root && inputFor(root);
      if (!root || !input || !isRemote(root)) return;
      event.stopPropagation();
      const state = getState(root);
      if (state.nextCursor) {
        fetchRemote(root, state.lastQuery, state.nextCursor, true);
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
