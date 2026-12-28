// Loads the Drop House plugins only on a page that has the house, so other pages do not download them.
const load = () =>
  Promise.all([
    import('/drophouse-fx.js'),
    import('/drophouse-interp.js'),
    import('/drophouse-drag.js'),
    import('/drophouse-sfx.js'),
  ]);

const hasHouse = () => document.getElementById('dh-house') !== null;

if (hasHouse()) {
  load();
} else {
  // A page patch can bring the house in later, as a navigation does.
  const watch = new MutationObserver(() => {
    if (!hasHouse()) return;
    watch.disconnect();
    load();
  });
  watch.observe(document.documentElement, { childList: true, subtree: true });
}
