import { attribute, effect, root } from 'datastar';

const MIN_INTERVAL_MS = 16;
const MAX_INTERVAL_MS = 120;
const SCROLL_KEYS = new Set(['ArrowUp', 'ArrowDown', 'PageUp', 'PageDown', 'Home', 'End', ' ']);

const snapshot = (m) => ({
  id: m.id,
  floorIndex: m.floorIndex,
  x: m.x,
  y: m.y,
  vx: m.vx,
  vy: m.vy,
  spin: m.spin,
  style: m.style,
});

attribute({
  name: 'svg-interp',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    let previous = new Map();
    let current = new Map();
    let previousAt = 0;
    let currentAt = 0;
    let rafId = 0;
    let followedMarble = null;
    let followedFloor = null;
    let floors = null;
    const visible = new Set();

    // Each floor's svg and marble slots, found once. A patch that replaces a floor clears them.
    const build = () => {
      const found = new Map();
      for (const node of el.querySelectorAll(options.containerSelector)) {
        const svg = node.querySelector('svg');
        if (!svg) continue;
        const slots = [...svg.querySelectorAll(options.slotSelector)].map((group) => ({
          group,
          shown: !group.hasAttribute('hidden'),
          transform: '',
        }));
        found.set(node.dataset[options.indexAttr], { node, svg, slots });
      }
      return found;
    };

    // Only floors near the screen are drawn. The rest keep their last place until they scroll into view.
    const viewObserver = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) visible.add(entry.target);
          else visible.delete(entry.target);
        }
        wake();
      },
      { rootMargin: '200px 0px' },
    );

    const watch = () => {
      viewObserver.disconnect();
      visible.clear();
      for (const { node } of floors.values()) {
        const box = node.getBoundingClientRect();
        if (box.bottom >= -200 && box.top <= window.innerHeight + 200) visible.add(node);
        viewObserver.observe(node);
      }
    };

    const mutations = new MutationObserver(() => {
      if (!floors) return;
      const nodes = el.querySelectorAll(options.containerSelector);
      if (
        nodes.length === floors.size &&
        [...nodes].every((node) => {
          const floor = floors.get(node.dataset[options.indexAttr]);
          return floor?.node === node && floor.slots.every((slot) => slot.group.isConnected);
        })
      )
        return;
      floors = null;
      wake();
    });
    mutations.observe(el, { childList: true, subtree: true });

    const stopFrames = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;
      previous = current;
      previousAt = currentAt;
      current = new Map((frame.marbles || []).map((m) => [m.id, snapshot(m)]));
      currentAt = performance.now();
      wake();
    });

    const stopFollowEffect = effect(() => {
      void root[options.followSignal];
      wake();
    });

    // A marble slot holds one colour, so two marbles of one colour take the next free slot.
    const assign = (marbles, slotCount) => {
      const taken = new Array(slotCount).fill(null);
      for (const marble of marbles) {
        let slot = marble.style % slotCount;
        for (let tries = 0; tries < slotCount && taken[slot]; tries++) slot = (slot + 1) % slotCount;
        if (!taken[slot]) taken[slot] = marble;
      }
      return taken;
    };

    const place = (marble, alpha, sinceFrame) => {
      const before = previous.get(marble.id);
      if (before && before.floorIndex === marble.floorIndex) {
        const mix = (a, b) => a + (b - a) * alpha;
        return {
          x: mix(before.x, marble.x),
          y: mix(before.y, marble.y),
          spin: mix(before.spin, marble.spin),
        };
      }
      // A new marble has no earlier place, so it moves on at its own speed.
      const seconds = Math.min(sinceFrame, MAX_INTERVAL_MS) / 1000;
      return { x: marble.x + marble.vx * seconds, y: marble.y + marble.vy * seconds, spin: marble.spin };
    };

    const setSlot = (slot, shown, transform) => {
      if (slot.shown !== shown) {
        slot.shown = shown;
        if (shown) slot.group.removeAttribute('hidden');
        else slot.group.setAttribute('hidden', 'hidden');
      }
      if (shown && slot.transform !== transform) {
        slot.transform = transform;
        slot.group.setAttribute('transform', transform);
      }
    };

    const follow = () => {
      if (!root[options.followSignal]) {
        followedMarble = null;
        followedFloor = null;
        return;
      }
      const marble = current.get(followedMarble) ?? current.values().next().value;
      if (!marble) {
        followedMarble = null;
        followedFloor = null;
        return;
      }
      if (followedMarble === marble.id && followedFloor === marble.floorIndex) return;
      const node = floors?.get(String(marble.floorIndex))?.node;
      if (!node) return;
      followedMarble = marble.id;
      followedFloor = marble.floorIndex;
      const box = node.getBoundingClientRect();
      window.scrollTo({
        top: Math.max(0, window.scrollY + box.top + box.height / 2 - window.innerHeight / 2),
        behavior: 'instant',
      });
    };

    function tick(now) {
      rafId = 0;
      if (!floors) {
        floors = build();
        watch();
      }
      const interval = Math.min(MAX_INTERVAL_MS, Math.max(MIN_INTERVAL_MS, currentAt - previousAt));
      const sinceFrame = now - currentAt;
      const alpha = Math.min(1, Math.max(0, sinceFrame / interval));

      const byFloor = new Map();
      for (const marble of current.values()) {
        const key = String(marble.floorIndex);
        if (!byFloor.has(key)) byFloor.set(key, []);
        byFloor.get(key).push(marble);
      }

      let shownAny = false;
      for (const [index, floor] of floors) {
        const marbles = byFloor.get(index) ?? [];
        if (!visible.has(floor.node)) {
          // Off screen: keep the slots hidden and skip the work.
          for (const slot of floor.slots) setSlot(slot, false, '');
          continue;
        }
        const taken = assign(marbles, floor.slots.length);
        floor.slots.forEach((slot, i) => {
          const marble = taken[i];
          if (!marble) return setSlot(slot, false, '');
          const at = place(marble, alpha, sinceFrame);
          shownAny = true;
          setSlot(
            slot,
            true,
            `translate(${at.x.toFixed(1)} ${at.y.toFixed(1)}) rotate(${at.spin.toFixed(1)})`,
          );
        });
      }

      follow();
      // Between frames there is nothing to move once the marbles have settled on the latest one.
      if (shownAny && alpha < 1) wake();
    }

    function wake() {
      if (!rafId) rafId = requestAnimationFrame(tick);
    }

    // A reader who scrolls by hand ends follow mode, so the page stops pulling them back.
    const stopFollowing = () => {
      if (!root[options.followSignal]) return;
      root[options.followSignal] = false;
      followedMarble = null;
      followedFloor = null;
    };
    const onKey = (event) => {
      if (SCROLL_KEYS.has(event.key) && !(event.target instanceof HTMLInputElement)) stopFollowing();
    };
    window.addEventListener('wheel', stopFollowing, { passive: true });
    window.addEventListener('touchmove', stopFollowing, { passive: true });
    window.addEventListener('keydown', onKey);

    wake();

    return () => {
      stopFrames();
      stopFollowEffect();
      mutations.disconnect();
      viewObserver.disconnect();
      cancelAnimationFrame(rafId);
      window.removeEventListener('wheel', stopFollowing);
      window.removeEventListener('touchmove', stopFollowing);
      window.removeEventListener('keydown', onKey);
    };
  },
});
