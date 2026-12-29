import { attribute, effect, root } from 'datastar';
import { createHitCursor } from '/drophouse-hits.js';

const BURST_SLOTS = 3;
const BURST_MARGIN_X = 44;
const BURST_MARGIN_Y = 34;
const BURST_FALLBACK_MS = 620;

attribute({
  name: 'drop-house-fx',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    const newHits = createHitCursor();
    const nextSlot = new Map();
    const timers = new Set();
    let index = null;

    // Looks every floor and part up once. A patch that adds or replaces a floor clears it.
    const build = () => {
      const byIndex = new Map();
      const parts = new Map();
      for (const node of el.querySelectorAll('[data-dh-index]')) {
        const svg = node.querySelector('[data-dh-scene] svg');
        if (!svg) continue;
        byIndex.set(node.dataset.dhIndex, svg);
        for (const part of svg.querySelectorAll('[data-dh-part]')) {
          parts.set(`${node.dataset.dhFloor}:${part.dataset.dhPart}`, part);
        }
      }
      return { byIndex, parts };
    };

    const motion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const cssPose = (value) => {
      const match = /^translate\(\s*([-\d.]+)[ ,]+([-\d.]+)\s*\)\s*rotate\(\s*([-\d.]+)\s*\)$/.exec(
        value ?? '',
      );
      return match ? `translate(${match[1]}px, ${match[2]}px) rotate(${match[3]}deg)` : null;
    };
    const transforms = new MutationObserver((records) => {
      if (motion.matches) return;
      for (const record of records) {
        const part = record.target;
        if (part.hasAttribute('data-dh-owned')) continue;
        const from = cssPose(record.oldValue);
        const to = cssPose(part.getAttribute('transform'));
        if (from && to && from !== to)
          part.animate([{ transform: from }, { transform: to }], { duration: 120, easing: 'ease-out' });
      }
    });
    let watchedParts = new Set();
    const watchParts = () => {
      const parts = new Set(el.querySelectorAll('[data-dh-part]'));
      if ([...watchedParts].some((part) => !parts.has(part))) {
        transforms.disconnect();
        watchedParts = new Set();
      }
      for (const part of parts) {
        if (watchedParts.has(part)) continue;
        transforms.observe(part, {
          attributes: true,
          attributeFilter: ['transform'],
          attributeOldValue: true,
        });
        watchedParts.add(part);
      }
    };
    const observer = new MutationObserver(() => {
      index = null;
      watchParts();
    });
    observer.observe(el, { childList: true, subtree: true });
    watchParts();

    const hide = (burst, pop) => {
      burst.setAttribute('hidden', 'hidden');
      pop.classList.remove('dh-pop');
    };

    const popBurst = (floorIndex, x, y, word) => {
      const svg = index.byIndex.get(String(floorIndex));
      if (!svg) return;
      const slot = nextSlot.get(floorIndex) ?? 0;
      nextSlot.set(floorIndex, (slot + 1) % BURST_SLOTS);
      const burst = svg.querySelector(`[data-dh-burst="${slot}"]`);
      if (!burst) return;
      for (const text of burst.querySelectorAll('[data-dh-word]')) {
        text.setAttribute('display', text.dataset.dhWord === word ? 'inline' : 'none');
      }
      const room = svg.viewBox.baseVal;
      const cx = Math.max(BURST_MARGIN_X, Math.min(room.width - BURST_MARGIN_X, x));
      const cy = Math.max(BURST_MARGIN_Y, Math.min(room.height - BURST_MARGIN_Y, y));
      burst.setAttribute('transform', `translate(${cx.toFixed(1)} ${cy.toFixed(1)})`);
      // The outer group holds the place. The inner group plays the pop while it has the class dh-pop.
      const pop = burst.querySelector('[data-dh-pop]');
      burst.removeAttribute('hidden');
      pop.classList.remove('dh-pop');
      // Reading the layout restarts the animation, which would otherwise carry on from where it was.
      void burst.getBoundingClientRect();
      pop.classList.add('dh-pop');

      if (getComputedStyle(pop).animationName === 'none') {
        // A viewer who asks for reduced motion gets no animation and so no animationend.
        const timer = setTimeout(() => {
          timers.delete(timer);
          hide(burst, pop);
        }, BURST_FALLBACK_MS);
        timers.add(timer);
      } else {
        pop.addEventListener('animationend', () => hide(burst, pop), { once: true });
      }
    };

    const stop = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;
      index ??= build();

      // A part that another player drags is the only one that the frame places. State such as tired or lit is a
      // signal that each shape reads for itself.
      for (const state of frame.parts || []) {
        const part = index.parts.get(`${state.floorId}:${state.partId}`);
        if (!part || part.hasAttribute('data-dragging')) continue;
        part.setAttribute(
          'transform',
          `translate(${Number(state.x).toFixed(1)} ${Number(state.y).toFixed(1)}) rotate(${Number(state.angle).toFixed(1)})`,
        );
      }

      for (const hit of newHits(frame)) popBurst(hit.floorIndex, hit.x, hit.y, hit.word);
    });

    return () => {
      stop();
      observer.disconnect();
      transforms.disconnect();
      for (const timer of timers) clearTimeout(timer);
    };
  },
});
