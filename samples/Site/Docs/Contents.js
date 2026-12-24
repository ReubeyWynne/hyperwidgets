(() => {
  let syncFrame = 0;
  let lastActive = null;
  const syncToc = () => {
    syncFrame = 0;
    const links = [...document.querySelectorAll('.site-toc a[href^="#"]')];
    const headings = [...document.querySelectorAll('.site-doc-heading[id], .site-heading-row[id]')];
    if (links.length === 0 || headings.length === 0) return;
    const bodyTop = document.querySelector('.ui-shell-body')?.getBoundingClientRect().top ?? 0;
    let active = headings[0].id;
    for (const heading of headings) {
      if (heading.getBoundingClientRect().top <= bodyTop + 96) active = heading.id;
      else break;
    }
    if (active === lastActive) return;
    lastActive = active;
    for (const link of links) {
      if (link.getAttribute('href') === '#' + active) link.setAttribute('aria-current', 'location');
      else link.removeAttribute('aria-current');
    }
  };
  const scheduleSync = () => {
    if (!syncFrame) syncFrame = requestAnimationFrame(syncToc);
  };
  const resolveMemberHash = () => {
    if (!location.hash) return;
    let id;
    try {
      id = decodeURIComponent(location.hash.slice(1));
    } catch {
      return;
    }
    const separator = id.indexOf('--');
    if (separator < 1 || document.getElementById(id)) return;
    const holder = document.getElementById(id.slice(0, separator) + '-details');
    if (!holder?.hasAttribute('data-on-intersect__once')) return;
    const root = holder.parentElement ?? document.body;
    const watch = new MutationObserver(() => {
      const target = document.getElementById(id);
      if (!target) return;
      watch.disconnect();
      target.scrollIntoView();
      scheduleSync();
    });
    watch.observe(root, { childList: true, subtree: true });
    setTimeout(() => watch.disconnect(), 15000);
    holder.scrollIntoView();
  };

  document.addEventListener('scroll', scheduleSync, { capture: true, passive: true });
  window.addEventListener('hyper:navigate', () => {
    lastActive = null;
    scheduleSync();
    resolveMemberHash();
  });
  window.addEventListener('hashchange', resolveMemberHash);
  window.addEventListener('load', resolveMemberHash);
  if (document.readyState === 'loading')
    document.addEventListener('DOMContentLoaded', scheduleSync, { once: true });
  else scheduleSync();
})();
