(() => {
  const KEY = 'site-skin';
  const html = document.documentElement;
  const themes = ['soft', 'terminal', 'editorial', 'warm', 'blueprint'];
  let applied = [];
  let state = hyperStorage.load(KEY, {});
  // Layout tokens moved from the Kit namespace to the sample.
  if (state.vars) {
    for (const [name, value] of Object.entries(state.vars)) {
      if (!name.startsWith('--ui-site-')) continue;
      state.vars[name.replace('--ui-site-', '--site-layout-')] ??= value;
      delete state.vars[name];
    }
  }

  const apply = () => {
    for (const c of [...html.classList]) if (c.startsWith('hw-t-')) html.classList.remove(c);
    if (themes.includes(state.theme)) html.classList.add('hw-t-' + state.theme);
    html.classList.toggle(
      'site-ruled-cards',
      ['warm', 'blueprint', 'terminal', 'editorial'].includes(state.theme),
    );
    for (const p of applied) html.style.removeProperty(p);
    const profile = state.vars?.['--ui-motion-style'];
    if (profile) html.dataset.motion = profile;
    else delete html.dataset.motion;
    applied = Object.keys(state.vars ?? {});
    for (const [p, v] of Object.entries(state.vars ?? {}))
      html.style.setProperty(p, Array.isArray(v) ? `light-dark(${v.join(',')})` : presetValue(p, v));
  };

  const editor = () => document.getElementById('site-settings');
  let pending;
  const source = async () => {
    const view = editor().querySelector('.site-skin-code');
    if (view.hasAttribute('data-ready')) return view.textContent;
    const snapshot = state;
    view.textContent = 'Loading…';
    try {
      pending ??= fetch('/api/theme/export', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ theme: state.theme ?? 'drafting', vars: state.vars ?? {} }),
      }).then((response) => {
        if (!response.ok) throw new Error();
        return response.text();
      });
      const code = await pending;
      if (snapshot !== state) return;
      view.textContent = code;
      view.setAttribute('data-ready', '');
      return code;
    } catch {
      if (snapshot === state) view.textContent = 'Could not load C#. Try again.';
    } finally {
      if (snapshot === state) pending = null;
    }
  };

  const presetValue = (name, value) => {
    if (name === '--ui-label') return value === 'mono' ? 'initial' : ' ';
    if (name === '--ui-indicator') return value === 'rule' ? 'initial' : ' ';
    return value;
  };

  const token = (name) => {
    const css = getComputedStyle(html);
    if (name === '--ui-label') return css.getPropertyValue('--site-label-plain') ? 'plain' : 'mono';
    if (name === '--ui-indicator') return css.getPropertyValue('--site-indicator-fill') ? 'fill' : 'rule';
    return css.getPropertyValue(name).trim();
  };
  const property = (el) => el.dataset.skinVar + (el.dataset.part ?? '');
  const probe = document.createElement('i');
  probe.style.cssText = 'position:fixed;visibility:hidden;pointer-events:none;inset:0 auto auto 0';
  let canvas;
  const colour = (name, scheme) => {
    if (!canvas) {
      const pixel = document.createElement('canvas');
      pixel.width = pixel.height = 1;
      canvas = pixel.getContext('2d', { willReadFrequently: true });
    }
    probe.style.colorScheme = scheme;
    probe.style.color = `var(${name})`;
    canvas.fillStyle = getComputedStyle(probe).color;
    canvas.fillRect(0, 0, 1, 1);
    const rgb = canvas.getImageData(0, 0, 1, 1).data;
    return '#' + [...rgb.slice(0, 3)].map((x) => x.toString(16).padStart(2, '0')).join('');
  };
  const renderPanel = () => {
    const dialog = editor();
    dialog.dataset.motion = token('--ui-motion-style');
    document.body.append(probe);
    const section = dialog.querySelector('[data-skin-section]').value;
    for (const panel of dialog.querySelectorAll('[data-section]')) {
      if (panel.dataset.section !== section) continue;
      for (const row of panel.querySelectorAll('[data-setting]')) {
        const inputs = [...row.querySelectorAll('[data-skin-var]')];
        const changed = inputs.some((el) => state.vars?.[property(el)] != null);
        row.querySelector('.site-skin-clear').disabled = !changed;
        for (const el of inputs) {
          if (el === document.activeElement && el.type !== 'color') continue;
          const name = property(el);
          if (el.type === 'color') {
            el.value = colour(name, el.dataset.scheme);
          } else if (el.type === 'number') {
            probe.style.width = `var(${name})`;
            el.value = Number(parseFloat(state.vars?.[name] ?? getComputedStyle(probe).width).toFixed(2));
          } else {
            el.value =
              name === '--ui-font-heading' && !state.vars?.[name] && state.theme !== 'editorial'
                ? 'var(--hw-font-family)'
                : token(name);
          }
        }
      }
    }
    probe.remove();
  };

  const sync = () => {
    const dialog = editor();
    if (!dialog?.open) return;
    for (const el of dialog.querySelectorAll('[data-mode]'))
      el.setAttribute('aria-pressed', String(el.dataset.mode === (html.dataset.theme ?? 'system')));
    for (const el of dialog.querySelectorAll('[data-skin]'))
      el.setAttribute('aria-pressed', String((state.theme ?? 'drafting') === el.dataset.skin));
    renderPanel();
  };

  const commit = (vars) => {
    state = { theme: state.theme, vars };
    pending = null;
    const view = editor().querySelector('.site-skin-code');
    view.removeAttribute('data-ready');
    hyperStorage.save(KEY, state);
    apply();
    sync();
    if (view.offsetParent) source();
  };

  document.addEventListener('input', ({ target: el }) => {
    if (el.matches('[data-skin-section]')) return queueMicrotask(renderPanel);
    if (!el.matches('[data-skin-var]') || !el.value || !el.validity.valid) return;
    const name = property(el);
    const vars = { ...state.vars };
    if (el.type === 'color') {
      const row = el.closest('[data-setting]');
      const previous = vars[name];
      const pair = [...row.querySelectorAll('input')].map((input) =>
        input === el || !row.dataset.auto ? input.value : row.dataset.auto,
      );
      if (Array.isArray(previous)) {
        const other = el.dataset.scheme === 'light' ? 1 : 0;
        pair[other] = previous[other];
      }
      vars[name] = pair;
    } else {
      vars[name] = el.type === 'number' ? el.valueAsNumber + 'px' : el.value;
    }
    commit(vars);
  });
  document.addEventListener('focusout', ({ target }) => {
    if (target.matches('[data-skin-var]') && (!target.value || !target.validity.valid)) sync();
  });
  document.addEventListener('click', ({ target }) => {
    const clear = target.closest('.site-skin-clear');
    if (!clear) return;
    const row = clear.closest('[data-setting]');
    const vars = { ...state.vars };
    for (const el of row.querySelectorAll('[data-skin-var]')) delete vars[property(el)];
    commit(vars);
    row.querySelector('[data-skin-var]').focus();
  });

  window.siteSkin = {
    source,
    choose(name) {
      state = { theme: name === 'drafting' ? undefined : name };
      commit({});
    },
    reset() {
      this.choose('drafting');
    },
    mode(next) {
      hyperTheme.set(next);
      sync();
    },
    async copy() {
      const code = await source();
      const button = editor().querySelector('.site-skin-copy');
      const copied = code && (await HyperClipboard.copy(code));
      HyperClipboard.feedback(button, copied ? 'Copied' : code ? 'Select code' : 'Copy failed', !!copied);
      if (!copied) {
        const view = editor().querySelector('.site-skin-code');
        if (!view.offsetParent) editor().querySelector('.site-skin-toggle').click();
        if (code) requestAnimationFrame(() => document.getSelection()?.selectAllChildren(view));
      }
    },
  };

  apply();
  document.addEventListener(
    'toggle',
    (e) => {
      if (e.target === editor()) sync();
    },
    true,
  );
})();
