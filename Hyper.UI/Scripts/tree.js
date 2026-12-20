(() => {
  const treeSelector = '[data-tree]';
  const nodeSelector = '[data-tree-node]';
  const itemSelector = '[role="treeitem"]';
  const groupSelector = '[data-tree-group]';
  const toggleSelector = '[data-tree-toggle]';
  const retrySelector = '[data-tree-retry]';
  const inflight = new WeakMap();

  const visibleItems = (tree) =>
    [...tree.querySelectorAll(itemSelector)].filter((el) => {
      const parentGroup = el.closest(groupSelector);
      if (!parentGroup || !tree.contains(parentGroup)) return true;
      let cur = parentGroup;
      while (cur && tree.contains(cur)) {
        if (cur.hidden) return false;
        cur = cur.parentElement?.closest(groupSelector) ?? null;
      }
      return true;
    });

  const focusItem = (tree, item) => {
    for (const el of tree.querySelectorAll(itemSelector)) el.setAttribute('tabindex', '-1');
    item.setAttribute('tabindex', '0');
    item.focus({ preventScroll: true });
  };

  const selectItem = (tree, item) => {
    for (const el of tree.querySelectorAll(itemSelector)) el.setAttribute('aria-selected', 'false');
    item.setAttribute('aria-selected', 'true');
  };

  const groupFor = (item) => item.closest(nodeSelector)?.querySelector(':scope > ' + groupSelector) ?? null;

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

  const cancelBranchLoad = (node, item, group) => {
    const prev = inflight.get(node);
    if (prev) {
      prev.controller?.abort();
      inflight.set(node, { controller: null, seq: prev.seq + 1 });
    }
    item.removeAttribute('aria-busy');
    group.querySelector(':scope > [data-tree-loading]')?.remove();
  };

  const showLoadError = (group) => {
    group.innerHTML =
      '<li role="none" class="ui-tree-status ui-tree-error" data-tree-error="">' +
      '<span role="alert">Could not load items.</span> ' +
      '<button type="button" class="ui-btn ui-outline ui-tree-retry" data-tree-retry="">Retry</button>' +
      '</li>';
  };

  const loadBranch = async (node, item, group) => {
    const url = group.dataset.treeLoadUrl;
    if (!url) return;
    const method = (group.dataset.treeLoadMethod || 'GET').toUpperCase();
    const prev = inflight.get(node);
    prev?.controller?.abort();
    const controller = new AbortController();
    const seq = (prev?.seq ?? 0) + 1;
    inflight.set(node, { controller, seq });

    const isCurrent = () =>
      inflight.get(node)?.seq === seq &&
      node.isConnected &&
      item.getAttribute('aria-expanded') === 'true' &&
      !group.hidden;

    item.setAttribute('aria-busy', 'true');
    group.innerHTML =
      '<li role="none" class="ui-tree-status" data-tree-loading="">' +
      '<span role="status" aria-live="polite">Loading…</span></li>';

    try {
      const res = await fetch(url, {
        method,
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
      const incoming = tpl.content.querySelector('[data-tree-group]');
      const nodes = incoming ? [...incoming.childNodes] : [...tpl.content.childNodes];
      group.replaceChildren(...nodes);
      group.dataset.treeLoaded = 'true';
      item.removeAttribute('aria-busy');
    } catch (err) {
      if (err?.name === 'AbortError' || !isCurrent()) return;
      item.removeAttribute('aria-busy');
      showLoadError(group);
    }
  };

  const setExpanded = (tree, item, expanded) => {
    if (!item.hasAttribute('aria-expanded')) return;
    const node = item.closest(nodeSelector);
    const group = groupFor(item);
    if (!expanded) {
      if (node && group) cancelBranchLoad(node, item, group);
      item.setAttribute('aria-expanded', 'false');
      if (!group) return;
      group.hidden = true;
      const hadFocus = group.contains(document.activeElement);
      const hadTabStop = Boolean(group.querySelector(itemSelector + '[tabindex="0"]'));
      if (hadFocus || hadTabStop) focusItem(tree, item);
      return;
    }
    item.setAttribute('aria-expanded', 'true');
    if (!group) return;
    group.hidden = false;
    if (node && group.dataset.treeLoadUrl && group.dataset.treeLoaded !== 'true') {
      loadBranch(node, item, group);
    }
  };

  document.addEventListener('keydown', (event) => {
    if (event.altKey || event.ctrlKey || event.metaKey || event.isComposing) return;
    const item = event.target instanceof Element ? event.target.closest(itemSelector) : null;
    if (!item || event.target !== item) return;
    const tree = item.closest(treeSelector);
    if (!tree) return;

    const rtl = getComputedStyle(tree).direction === 'rtl';
    const expandKey = rtl ? 'ArrowLeft' : 'ArrowRight';
    const collapseKey = rtl ? 'ArrowRight' : 'ArrowLeft';

    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      const items = visibleItems(tree);
      const index = items.indexOf(item);
      if (index < 0) return;
      event.preventDefault();
      const next = Math.min(items.length - 1, Math.max(0, index + (event.key === 'ArrowDown' ? 1 : -1)));
      focusItem(tree, items[next]);
      return;
    }

    if (event.key === 'Home' || event.key === 'End') {
      const items = visibleItems(tree);
      if (!items.length) return;
      event.preventDefault();
      focusItem(tree, event.key === 'Home' ? items[0] : items[items.length - 1]);
      return;
    }

    if (event.key === expandKey) {
      const expanded = item.getAttribute('aria-expanded');
      if (expanded === null) return;
      event.preventDefault();
      if (expanded === 'false') {
        const toggle = item.querySelector(':scope > ' + toggleSelector);
        if (toggle instanceof HTMLElement) toggle.click();
        else setExpanded(tree, item, true);
      } else {
        const firstChild = groupFor(item)?.querySelector(itemSelector);
        if (firstChild) focusItem(tree, firstChild);
      }
      return;
    }

    if (event.key === collapseKey) {
      event.preventDefault();
      if (item.getAttribute('aria-expanded') === 'true') {
        setExpanded(tree, item, false);
        return;
      }
      const parentItem = item
        .closest(groupSelector)
        ?.closest(nodeSelector)
        ?.querySelector(':scope > ' + itemSelector);
      if (parentItem && tree.contains(parentItem)) focusItem(tree, parentItem);
      return;
    }

    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      selectItem(tree, item);
      focusItem(tree, item);
      const link = item.querySelector('a[href]');
      if (link instanceof HTMLElement) link.click();
      else if (item.hasAttribute('data-on:click')) item.click();
    }
  });

  document.addEventListener('click', (event) => {
    const target = event.target;
    if (!(target instanceof Element)) return;
    const retry = target.closest(treeSelector + ' ' + retrySelector);
    if (retry) {
      const node = retry.closest(nodeSelector);
      const group = retry.closest(groupSelector);
      const item = node?.querySelector(':scope > ' + itemSelector);
      if (!node || !group || !item) return;
      event.stopPropagation();
      loadBranch(node, item, group);
      return;
    }
    const toggle = target.closest(treeSelector + ' ' + toggleSelector);
    if (toggle) {
      const item = toggle.closest(itemSelector);
      const tree = toggle.closest(treeSelector);
      if (!item || !tree) return;
      event.stopPropagation();
      setExpanded(tree, item, item.getAttribute('aria-expanded') !== 'true');
      return;
    }
    const item = target.closest(treeSelector + ' ' + itemSelector);
    if (!item) return;
    const tree = item.closest(treeSelector);
    if (!tree) return;
    selectItem(tree, item);
    for (const el of tree.querySelectorAll(itemSelector)) el.setAttribute('tabindex', '-1');
    item.setAttribute('tabindex', '0');
  });
})();
