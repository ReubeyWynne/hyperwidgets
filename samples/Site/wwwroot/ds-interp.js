import { attribute, effect, root } from 'datastar';

attribute({
  name: 'svg-interp',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    let lastScroll = 0;
    let lastFrameAt = performance.now();
    let items = [];
    let rafId = 0;

    const findSvg = (idx) => {
      for (const node of el.querySelectorAll(options.containerSelector)) {
        if (node.dataset[options.indexAttr] === String(idx)) {
          return node.querySelector('svg');
        }
      }
      return null;
    };

    const stop = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;
      items = frame.marbles || [];
      lastFrameAt = performance.now();
    });

    const tick = (now) => {
      const dt = Math.min(0.08, Math.max(0, (now - lastFrameAt) / 1000));
      const byContainer = new Map();
      for (const item of items) {
        const key = String(item.floorIndex);
        let list = byContainer.get(key);
        if (!list) {
          list = [];
          byContainer.set(key, list);
        }
        list.push(item);
      }

      el.querySelectorAll(options.containerSelector).forEach((node) => {
        const svg = node.querySelector('svg');
        if (!svg) return;
        const slots = svg.querySelectorAll(options.slotSelector);
        if (slots.length === 0) return;

        const active = new Map();
        const list = byContainer.get(node.dataset[options.indexAttr]);
        if (list) {
          for (const item of list) {
            active.set(item.style % slots.length, item);
          }
        }

        for (const g of slots) {
          const item = active.get(Number(g.dataset.slot));
          if (!item) {
            g.setAttribute('hidden', 'hidden');
          } else {
            g.removeAttribute('hidden');
            g.setAttribute(
              'transform',
              `translate(${(item.x + item.vx * dt * 0.45).toFixed(1)} ${(item.y + item.vy * dt * 0.45).toFixed(1)}) rotate(${(item.spin + item.vx * dt).toFixed(1)})`,
            );
          }
        }
      });

      if (Boolean(root[options.followSignal]) && items.length > 0 && now - lastScroll > 450) {
        lastScroll = now;
        const first = items[0];
        const svg = findSvg(first.floorIndex);
        if (svg) {
          const r = svg.getBoundingClientRect();
          const y =
            r.top + window.scrollY + (first.y / options.roomHeight) * r.height - window.innerHeight * 0.45;
          if (Math.abs(y - window.scrollY) > 70) {
            window.scrollTo({ top: Math.max(0, y), behavior: 'smooth' });
          }
        }
      }

      rafId = requestAnimationFrame(tick);
    };

    rafId = requestAnimationFrame(tick);

    return () => {
      stop();
      cancelAnimationFrame(rafId);
    };
  },
});
