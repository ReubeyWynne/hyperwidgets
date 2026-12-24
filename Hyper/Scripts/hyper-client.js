{
  // Browsers without out-of-order streaming leave each streamed template in the page and parse the
  // range markers as comments. Move the content into the placeholder that has the template's id.
  const fill = () => {
    for (const template of document.querySelectorAll('template[for]')) {
      // The template is complete once something follows it, or once the document has been parsed.
      if (!template.nextSibling && document.readyState === 'loading') continue;
      document.getElementById(template.getAttribute('for'))?.replaceWith(template.content);
      template.remove();
    }
  };
  if (document.readyState === 'loading') {
    const observer = new MutationObserver(fill);
    observer.observe(document, { childList: true, subtree: true });
    document.addEventListener(
      'DOMContentLoaded',
      () => {
        fill();
        observer.disconnect();
      },
      { once: true },
    );
  } else {
    fill();
  }
}
window.hyperCurrentUrl = location.href;
window.addEventListener('popstate', () => {
  const previousUrl = window.hyperCurrentUrl ?? location.href;
  window.hyperCurrentUrl = location.href;
  window.dispatchEvent(
    new CustomEvent('hyper:navigate', {
      detail: { type: 'pop', previousUrl, url: window.hyperCurrentUrl },
    }),
  );
});
window.hyperTheme = {
  set(next) {
    if (!['system', 'light', 'dark'].includes(next)) return;
    const html = document.documentElement;
    const meta = document.querySelector('meta[name=color-scheme]');
    if (next === 'system') {
      delete html.dataset.theme;
      document.cookie = 'hw-theme=; path=/; max-age=0; samesite=lax';
    } else {
      html.dataset.theme = next;
      document.cookie = `hw-theme=${next}; path=/; max-age=31536000; samesite=lax`;
    }
    if (meta) meta.content = next === 'system' ? 'light dark' : next;
  },
  cycle() {
    const html = document.documentElement;
    const next = { light: 'dark', dark: 'system' }[html.dataset.theme] ?? 'light';
    this.set(next);
  },
};
window.hyperUrl = location.pathname + location.search;
