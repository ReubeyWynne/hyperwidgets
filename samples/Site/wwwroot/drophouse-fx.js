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
    const lastPartFlags = new Map();
    const lastFloorState = new Map();
    let index = null;

    // Looks every floor and part up once. A patch that adds or replaces a floor clears it.
    const build = () => {
      const floors = new Map();
      const byIndex = new Map();
      const parts = new Map();
      for (const node of el.querySelectorAll('[data-dh-index]')) {
        const svg = node.querySelector('[data-dh-scene] svg');
        if (!svg) continue;
        floors.set(node.dataset.dhFloor, { svg, bell: svg.querySelector('.dh-bell') });
        byIndex.set(node.dataset.dhIndex, svg);
        for (const part of svg.querySelectorAll('[data-dh-part]')) {
          parts.set(`${node.dataset.dhFloor}:${part.dataset.dhPart}`, part);
        }
      }
      return { floors, byIndex, parts };
    };

    const observer = new MutationObserver(() => {
      index = null;
      lastPartFlags.clear();
      lastFloorState.clear();
    });
    observer.observe(el, { childList: true, subtree: true });

    const hide = (burst) => {
      burst.setAttribute('hidden', 'hidden');
      burst.classList.remove('dh-pop');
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
      burst.removeAttribute('hidden');
      burst.classList.remove('dh-pop');
      // Reading the layout restarts the animation, which would otherwise carry on from where it was.
      void burst.getBoundingClientRect();
      burst.classList.add('dh-pop');

      if (getComputedStyle(burst).animationName === 'none') {
        // A viewer who asks for reduced motion gets no animation and so no animationend.
        const timer = setTimeout(() => {
          timers.delete(timer);
          hide(burst);
        }, BURST_FALLBACK_MS);
        timers.add(timer);
      } else {
        burst.addEventListener('animationend', () => hide(burst), { once: true });
      }
    };

    const stop = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;
      index ??= build();

      for (const floor of frame.floors || []) {
        const key = `${floor.lit}:${floor.bypass}`;
        const known = index.floors.get(String(floor.floorId));
        if (!known || lastFloorState.get(floor.floorId) === key) continue;
        lastFloorState.set(floor.floorId, key);
        known.bell?.classList.toggle('dh-lit', Boolean(floor.lit));
        known.svg.classList.toggle('dh-floor-bypass', Boolean(floor.bypass));
      }

      // Only parts that are active, tired or dragged are in the frame, so the rest are cleared.
      const present = new Set();
      for (const state of frame.parts || []) {
        const key = `${state.floorId}:${state.partId}`;
        const part = index.parts.get(key);
        if (!part) continue;
        present.add(key);
        if (state.flags & 4 && !part.hasAttribute('data-dragging')) {
          part.setAttribute(
            'transform',
            `translate(${Number(state.x).toFixed(1)} ${Number(state.y).toFixed(1)}) rotate(${Number(state.angle).toFixed(1)})`,
          );
        }
        if (lastPartFlags.get(key) === state.flags) continue;
        lastPartFlags.set(key, state.flags);
        part.classList.toggle('dh-active', Boolean(state.flags & 1));
        part.classList.toggle('dh-tired', Boolean(state.flags & 2));
      }
      for (const key of [...lastPartFlags.keys()]) {
        if (present.has(key)) continue;
        lastPartFlags.delete(key);
        const part = index.parts.get(key);
        part?.classList.remove('dh-active', 'dh-tired');
      }

      for (const hit of newHits(frame)) popBurst(hit.floorIndex, hit.x, hit.y, hit.word);
    });

    return () => {
      stop();
      observer.disconnect();
      for (const timer of timers) clearTimeout(timer);
    };
  },
});
