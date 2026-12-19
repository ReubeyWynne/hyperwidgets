(() => {
  const state = new WeakMap();

  async function copy(text) {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch {
      return false;
    }
  }

  function feedback(target, message, success) {
    const label = target.querySelector('[data-copy-label],[data-action-label]');
    if (!label) return;
    const live = target.parentElement?.querySelector(':scope > [aria-live]');
    const set = (text) => {
      label.textContent = text;
      if (target.hasAttribute('aria-label')) target.setAttribute('aria-label', text);
      if (target.hasAttribute('title')) target.title = text;
    };
    let entry = state.get(label);
    if (!entry) state.set(label, (entry = { text: label.textContent }));
    clearTimeout(entry.timer);
    set(message);
    target.dataset.alternate = String(success);
    if (live && live !== target) live.textContent = success ? message + ' to clipboard' : message;
    entry.timer = setTimeout(() => {
      set(entry.text);
      delete target.dataset.alternate;
      if (live && live !== target) live.textContent = '';
    }, 1800);
  }

  document.addEventListener('click', async (event) => {
    const target =
      event.target instanceof Element &&
      event.target.closest('[data-copy], [data-copy-url], [data-copy-href]');
    if (!target) return;
    let success = false;
    try {
      let text = target.getAttribute('data-copy') || '';
      if (target.hasAttribute('data-copy-url')) {
        const response = await fetch(target.getAttribute('data-copy-url'));
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        text = await response.text();
      } else if (target.hasAttribute('data-copy-href')) {
        text = new URL(target.getAttribute('data-copy-href') || target.href, location.href).href;
      }
      success = await copy(text);
    } catch {}
    feedback(target, success ? target.dataset.copySuccess || 'Copied' : 'Copy failed', success);
  });

  window.HyperClipboard = { copy, feedback };
})();
