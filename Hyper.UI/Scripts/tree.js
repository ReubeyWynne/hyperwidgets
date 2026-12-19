(() => {
  const treeSelector = '[data-tree]';
  const nodeSelector = '[data-tree-node]';
  const itemSelector = '[role="treeitem"]';
  const groupSelector = '[data-tree-group]';
  const toggleSelector = '[data-tree-toggle]';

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

  const setExpanded = (tree, item, expanded) => {
    if (!item.hasAttribute('aria-expanded')) return;
    item.setAttribute('aria-expanded', String(expanded));
    const group = groupFor(item);
    if (!group) return;
    group.hidden = !expanded;
    if (!expanded) {
      const hadFocus = group.contains(document.activeElement);
      const hadTabStop = Boolean(group.querySelector(itemSelector + '[tabindex="0"]'));
      if (hadFocus || hadTabStop) focusItem(tree, item);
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
