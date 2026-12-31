(() => {
  const watched = new WeakSet();
  const scroller = (d) => d.querySelector(':scope > .ui-sheet-scroller');
  const watch = (d) => {
    if (watched.has(d)) return;
    watched.add(d);
    const s = scroller(d),
      panel = s?.querySelector(':scope > .ui-sheet-panel');
    if (!panel) return;
    new IntersectionObserver(
      (es) => {
        for (const e of es)
          if (d.open && e.intersectionRatio < 0.02 && matchMedia('(max-width: 639.98px)').matches) d.close();
      },
      { root: s, threshold: [0, 0.02] },
    ).observe(panel);
  };
  document.addEventListener(
    'command',
    (e) => {
      const d = e.target;
      if (
        !(d instanceof HTMLDialogElement) ||
        !d.classList.contains('ui-sheet') ||
        e.command !== 'show-modal'
      )
        return;
      watch(d);
      // The scroller keeps its last snap target, the spacer, while the dialog is closed, and snaps back to it when
      // the dialog opens. Scrolling to the panel before the first frame paints makes the sheet open at its panel.
      requestAnimationFrame(() => {
        const s = scroller(d);
        if (s) s.scrollTop = 0;
      });
    },
    true,
  );
  const vv = window.visualViewport;
  vv?.addEventListener('resize', () => {
    const covered = Math.max(0, window.innerHeight - vv.height - vv.offsetTop);
    for (const d of document.querySelectorAll('dialog.ui-sheet[open]'))
      d.style.setProperty('--ui-keyboard', covered + 'px');
  });
  const hasFocusGroup = 'focusGroup' in HTMLElement.prototype;
  const menuTrigger = (p) =>
    p.id
      ? document.getElementById(p.id + '-trigger') ||
        document.querySelector(`[commandfor="${CSS.escape(p.id)}"]`)
      : null;
  const menuItems = (g) =>
    [...g.querySelectorAll('button, a[href]')].filter(
      (el) => el.closest('[focusgroup]') === g && !el.disabled && el.getAttribute('aria-disabled') !== 'true',
    );
  const applyMenuRoles = (g) => {
    g.setAttribute('role', 'menu');
    for (const el of g.querySelectorAll('button:not([role]), a[href]:not([role])')) {
      if (el.closest('[focusgroup]') === g) el.setAttribute('role', 'menuitem');
    }
  };
  const setDrawerModal = (nav, open, moveFocus = true) => {
    const shell = nav.closest('.ui-shell');
    const narrow = Boolean(shell && shell.clientWidth < 900);
    const modal = open && narrow;
    for (const part of shell?.querySelectorAll(
      ':scope > .ui-shell-bar, :scope > .ui-shell-main > .ui-shell-body',
    ) ?? [])
      part.inert = modal;
    const btn = shell?.querySelector(':scope > .ui-shell-bar .ui-shell-menu');
    btn?.setAttribute('aria-expanded', String(modal));
    if (modal) {
      nav.setAttribute('role', 'dialog');
      nav.setAttribute('aria-modal', 'true');
      if (moveFocus && !nav.contains(document.activeElement)) {
        nav
          .querySelector('a[href], button:not(:disabled), [tabindex]:not([tabindex="-1"])')
          ?.focus({ preventScroll: true });
      }
    } else {
      nav.removeAttribute('role');
      nav.removeAttribute('aria-modal');
      if (
        !open &&
        narrow &&
        btn &&
        (nav.contains(document.activeElement) || document.activeElement === document.body)
      ) {
        btn.focus({ preventScroll: true });
      }
    }
  };
  const menuGroup = (t) => (t.matches('[popover]') ? t.querySelector(':scope > [focusgroup~="menu"]') : null);
  window.addEventListener('hyper:navigate', (e) => {
    if (e.detail?.type !== 'push') return;
    if (e.detail?.scope === 'patch') return;
    const previous = new URL(e.detail.previousUrl, location.href);
    const next = new URL(e.detail.url, location.href);
    if (previous.pathname === next.pathname && previous.search === next.search) return;
    if (next.hash) return;
    const body = document.querySelector('.ui-shell-bounded > .ui-shell-main > .ui-shell-body');
    if (body) body.scrollTop = 0;
  });
  // The popovers that a mouse opened by pointing. They never move the focus, and a click on the trigger pins them.
  const hovered = new WeakSet();
  const leaving = new WeakMap();
  const hoverRoot = (node) => (node instanceof Element ? node.closest('[data-ui-hover]') : null);
  const hoverPopover = (root) => root.querySelector(':scope > [popover]');
  document.addEventListener('pointerover', (e) => {
    const root = e.pointerType === 'mouse' && hoverRoot(e.target);
    if (!root) return;
    const popover = hoverPopover(root);
    clearTimeout(leaving.get(popover));
    if (root.contains(e.relatedTarget) || popover.matches(':popover-open')) return;
    // Opening an auto popover closes the others, so pointing must not close one that the user opened with a click.
    for (const other of document.querySelectorAll(':popover-open')) {
      if (other.popover === 'auto' && !hovered.has(other) && !other.contains(root)) return;
    }
    hovered.add(popover);
    const focused = popover.querySelector('[autofocus]');
    focused?.removeAttribute('autofocus');
    popover.showPopover();
    focused?.setAttribute('autofocus', '');
  });
  document.addEventListener('pointerout', (e) => {
    const root = e.pointerType === 'mouse' && hoverRoot(e.target);
    if (!root || root.contains(e.relatedTarget)) return;
    const popover = hoverPopover(root);
    clearTimeout(leaving.get(popover));
    const close = () => {
      if (
        hovered.has(popover) &&
        popover.matches(':popover-open') &&
        !popover.contains(document.activeElement)
      )
        popover.hidePopover();
    };
    leaving.set(popover, setTimeout(close, 250));
  });
  document.addEventListener('click', (e) => {
    const root = hoverRoot(e.target);
    const popover = root && hoverPopover(root);
    if (!popover?.matches(':popover-open') || !hovered.has(popover)) return;
    if (
      e.target.closest('[commandfor]')?.getAttribute('commandfor') !== popover.id ||
      popover.contains(e.target)
    )
      return;
    e.preventDefault();
    hovered.delete(popover);
    const group = menuGroup(popover);
    if (group) menuItems(group)[0]?.focus({ preventScroll: true });
  });
  document.addEventListener(
    'beforetoggle',
    (e) => {
      const t = e.target;
      if (!(t instanceof HTMLElement)) return;
      const opening = e.newState === 'open';
      if (t.classList.contains('ui-shell-nav')) {
        if (opening) {
          setDrawerModal(t, true, false);
          requestAnimationFrame(() => {
            if (t.matches(':popover-open')) setDrawerModal(t, true, true);
          });
        } else {
          setDrawerModal(t, false);
        }
        return;
      }
      const group = menuGroup(t);
      if (!group) return;
      const trigger = menuTrigger(t);
      trigger?.setAttribute('aria-expanded', String(opening));
      if (opening) {
        if (!hasFocusGroup) applyMenuRoles(group);
        requestAnimationFrame(() => {
          if (t.matches(':popover-open') && !hovered.has(t) && !group.contains(document.activeElement)) {
            menuItems(group)[0]?.focus({ preventScroll: true });
          }
        });
      } else if (trigger && t.contains(document.activeElement)) {
        trigger.focus({ preventScroll: true });
      }
    },
    true,
  );
  document.addEventListener(
    'toggle',
    (e) => {
      const t = e.target;
      if (!(t instanceof HTMLElement)) return;
      const open = t.matches(':popover-open');
      const byHover = hovered.has(t);
      if (!open) hovered.delete(t);
      if (t.classList.contains('ui-shell-nav')) {
        setDrawerModal(t, open);
        return;
      }
      const group = menuGroup(t);
      if (!group) return;
      const trigger = menuTrigger(t);
      trigger?.setAttribute('aria-expanded', String(open));
      if (open) {
        if (!hasFocusGroup) applyMenuRoles(group);
        if (!byHover && !group.contains(document.activeElement))
          menuItems(group)[0]?.focus({ preventScroll: true });
      } else if (
        trigger &&
        !byHover &&
        (t.contains(document.activeElement) || document.activeElement === document.body)
      ) {
        trigger.focus({ preventScroll: true });
      }
    },
    true,
  );
  window.addEventListener('resize', () => {
    for (const nav of document.querySelectorAll('.ui-shell-nav:popover-open')) {
      const shell = nav.closest('.ui-shell');
      if (shell && shell.clientWidth >= 900) nav.hidePopover();
    }
  });
  document.addEventListener('click', (e) => {
    const link = e.target.closest?.('a');
    if (!link) return;
    const nav = link.closest('.ui-shell-nav');
    if (nav?.matches(':popover-open')) nav.hidePopover();
    const menu = link.closest('[focusgroup~="menu"]')?.closest('[popover]');
    if (menu?.matches(':popover-open')) menu.hidePopover();
  });
  const tipOf = (e) => {
    const t = e.target.closest?.('[data-ui-tip]');
    return t && document.getElementById(t.dataset.uiTip);
  };
  const showTip = (e) => {
    const p = tipOf(e);
    if (p && !p.matches(':popover-open')) p.showPopover();
  };
  const hideTip = (e) => {
    const p = tipOf(e);
    if (p?.matches(':popover-open')) p.hidePopover();
  };
  document.addEventListener('pointerover', (e) => {
    if (e.pointerType !== 'touch') showTip(e);
  });
  document.addEventListener('pointerout', (e) => {
    if (!e.target.closest?.('[data-ui-tip]')?.contains(e.relatedTarget)) hideTip(e);
  });
  document.addEventListener('focusin', (e) => {
    if (e.target.matches?.(':focus-visible')) showTip(e);
  });
  document.addEventListener('focusout', hideTip);
  if (!('closedBy' in HTMLDialogElement.prototype)) {
    document.addEventListener('click', (e) => {
      const d = e.target;
      if (!(d instanceof HTMLDialogElement) || !d.open || d.getAttribute('closedby') !== 'any') return;
      const r = d.getBoundingClientRect();
      if (
        r.top <= e.clientY &&
        e.clientY <= r.top + r.height &&
        r.left <= e.clientX &&
        e.clientX <= r.left + r.width
      )
        return;
      d.close();
    });
  }
  if (!hasFocusGroup) {
    const initMenus = () => {
      for (const g of document.querySelectorAll('[focusgroup~="menu"]')) applyMenuRoles(g);
    };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initMenus);
    else initMenus();
    document.addEventListener(
      'keydown',
      (e) => {
        if (!['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(e.key)) return;
        const group = document.activeElement?.closest?.('[focusgroup]');
        if (!group) return;
        const isMenu = group.getAttribute('focusgroup').split(/\s+/).includes('menu');
        if (isMenu && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) return;
        const items = menuItems(group);
        const cur = items.indexOf(document.activeElement);
        if (cur < 0 || items.length === 0) return;
        const back = e.key === 'ArrowUp' || e.key === 'ArrowLeft';
        const next =
          e.key === 'Home'
            ? 0
            : e.key === 'End'
              ? items.length - 1
              : (cur + (back ? -1 : 1) + items.length) % items.length;
        e.preventDefault();
        e.stopImmediatePropagation();
        items[next].focus({ preventScroll: true });
      },
      true,
    );
  }
  // Tabs: arrow keys, Home and End move focus along a tablist and wrap. Enter or Space (a button's own behaviour) selects.
  document.addEventListener('keydown', (e) => {
    if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(e.key) || e.altKey || e.ctrlKey || e.metaKey)
      return;
    const list = e.target instanceof Element ? e.target.closest('[role="tablist"]') : null;
    const tabs = list ? [...list.querySelectorAll('[role="tab"]:not(:disabled)')] : [];
    const cur = tabs.indexOf(document.activeElement);
    if (cur < 0) return;
    const rtl = getComputedStyle(list).direction === 'rtl';
    const step = e.key === 'ArrowRight' ? (rtl ? -1 : 1) : -1;
    const next =
      e.key === 'Home' ? 0 : e.key === 'End' ? tabs.length - 1 : (cur + step + tabs.length) % tabs.length;
    e.preventDefault();
    tabs[next].focus();
  });
  // DataGrid: keep select-all indeterminate state and page-scoped count in sync.
  const syncGridSelection = (grid) => {
    const selectAll = grid.querySelector('[data-grid-select-all]');
    if (!selectAll) return;
    const rows = [...grid.querySelectorAll('[data-grid-select-row]')];
    const total = rows.length;
    const checked = rows.filter((el) => el.checked).length;
    selectAll.checked = total > 0 && checked === total;
    selectAll.indeterminate = checked > 0 && checked < total;
    const countEl = grid.querySelector('[data-grid-selection-count]');
    if (countEl) countEl.textContent = `${checked} of ${total} on this page selected`;
  };
  const initGridSelections = () => {
    for (const grid of document.querySelectorAll('[data-hw="data-grid"]')) {
      syncGridSelection(grid);
    }
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initGridSelections);
  else initGridSelections();
  document.addEventListener('change', (e) => {
    const target = e.target;
    if (!(target instanceof HTMLInputElement)) return;
    const grid = target.closest('[data-hw="data-grid"]');
    if (!grid) return;
    if (target.matches('[data-grid-select-all]')) {
      for (const row of grid.querySelectorAll('[data-grid-select-row]')) row.checked = target.checked;
      syncGridSelection(grid);
    } else if (target.matches('[data-grid-select-row]')) {
      syncGridSelection(grid);
    }
  });
})();

// A post form reports its state in data-state (clean, dirty, pending or conflict) and ignores a second submission while one is in flight.
(() => {
  const formOf = (e) => e.target.closest?.('form[data-ui-form]');
  const submitters = (form) =>
    form.querySelectorAll('button[type="submit"], button:not([type]), input[type="submit"]');
  const settle = (form) => {
    form.removeAttribute('aria-busy');
    for (const b of submitters(form)) b.removeAttribute('aria-disabled');
    form.dataset.state = 'dirty';
  };
  document.addEventListener(
    'submit',
    (e) => {
      const form = formOf(e);
      if (form?.dataset.state === 'pending') {
        e.preventDefault();
        e.stopImmediatePropagation();
      }
    },
    true,
  );
  document.addEventListener('submit', (e) => {
    const form = formOf(e);
    if (!form || e.defaultPrevented) return;
    form.dataset.state = 'pending';
    form.setAttribute('aria-busy', 'true');
    for (const b of submitters(form)) b.setAttribute('aria-disabled', 'true');
  });
  const edited = (e) => {
    if (e.target.matches?.('[data-choice-filter]')) return;
    const form = formOf(e);
    if (form?.dataset.state === 'clean') form.dataset.state = 'dirty';
  };
  document.addEventListener('input', edited);
  document.addEventListener('change', edited);
  document.addEventListener('reset', (e) => {
    const form = formOf(e);
    if (!form) return;
    queueMicrotask(() => {
      if (e.defaultPrevented) return;
      form.removeAttribute('aria-busy');
      for (const b of submitters(form)) b.removeAttribute('aria-disabled');
      form.dataset.state = 'clean';
    });
  });
  // A patch that renders the form again resets data-state to what the server sent. Typed text survives the patch, so the form stays dirty.
  const changedSelect = (select) => {
    const options = [...select.options];
    if (select.multiple) return options.some((option) => option.selected !== option.defaultSelected);
    const selected =
      options.findLast((option) => option.defaultSelected) ??
      (select.size <= 1 ? options.find((option) => !option.matches(':disabled')) : undefined);
    return select.selectedIndex !== (selected?.index ?? -1);
  };
  const changed = (el) =>
    el instanceof HTMLTextAreaElement
      ? el.value !== el.defaultValue
      : el instanceof HTMLSelectElement
        ? changedSelect(el)
        : el instanceof HTMLInputElement &&
          !['hidden', 'submit', 'button', 'reset', 'image'].includes(el.type) &&
          (el.type === 'checkbox' || el.type === 'radio'
            ? el.checked !== el.defaultChecked
            : el.value !== el.defaultValue);
  new MutationObserver((records) => {
    for (const r of records) {
      const form = r.target;
      if (
        form instanceof HTMLFormElement &&
        form.hasAttribute('data-ui-form') &&
        form.dataset.state === 'clean' &&
        [...form.elements].some(changed)
      )
        form.dataset.state = 'dirty';
    }
  }).observe(document, { attributes: true, attributeFilter: ['data-state'], subtree: true });
  window.addEventListener('pageshow', (e) => {
    if (!e.persisted) return;
    for (const form of document.querySelectorAll('form[data-ui-form][data-state="pending"]')) settle(form);
  });
})();
