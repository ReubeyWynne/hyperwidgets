import { attribute, effect, root } from 'datastar';

attribute({
  name: 'drop-house-fx',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    let lastHit = 0;
    const burstIdx = new Map();
    const burstTimer = new Map();

    const floorSvg = (idx) => el.querySelector(`.dh-floor[data-dh-index="${idx}"] svg`);

    const popBurst = (idx, x, y, word) => {
      const svg = floorSvg(idx);
      if (!svg) return;
      const slot = burstIdx.get(idx) ?? 0;
      burstIdx.set(idx, (slot + 1) % 3);
      const burst = svg.querySelector(`.dh-burst[data-slot="${slot}"]`);
      if (!burst) return;
      burst.setAttribute('data-word', word);
      burst.removeAttribute('hidden');
      burst.classList.remove('dh-pop');
      burst.setAttribute(
        'transform',
        `translate(${Math.max(44, Math.min(346, x)).toFixed(1)} ${Math.max(34, Math.min(246, y)).toFixed(1)})`,
      );
      void burst.getBoundingClientRect();
      burst.classList.add('dh-pop');
      const key = `${idx}:${slot}`;
      clearTimeout(burstTimer.get(key));
      burstTimer.set(
        key,
        setTimeout(() => {
          burst.setAttribute('hidden', 'hidden');
          burst.classList.remove('dh-pop');
        }, 620),
      );
    };

    const stop = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;

      const fMap = new Map();
      for (const fl of frame.floors || []) fMap.set(String(fl.floorId), fl);
      el.querySelectorAll('.dh-floor').forEach((node) => {
        const st = fMap.get(node.dataset.dhFloor);
        const svg = node.querySelector('.dh-floor-scene svg');
        if (!svg) return;
        svg.querySelector('.dh-bell')?.classList.toggle('dh-lit', Boolean(st?.lit));
        svg.classList.toggle('dh-floor-bypass', Boolean(st?.bypass));
      });

      const pMap = new Map();
      for (const p of frame.parts || []) pMap.set(`${p.floorId}:${p.partId}`, p);
      el.querySelectorAll('.dh-part').forEach((part) => {
        const st = pMap.get(`${part.dataset.dhFloor}:${part.dataset.dhPart}`);
        part.classList.toggle('dh-active', Boolean(st && st.flags & 1));
        part.classList.toggle('dh-tired', Boolean(st && st.flags & 2));
        if (st && st.flags & 4 && !part.hasAttribute('data-dragging')) {
          part.setAttribute(
            'transform',
            `translate(${Number(st.x).toFixed(1)} ${Number(st.y).toFixed(1)}) rotate(${Number(st.angle).toFixed(1)})`,
          );
        }
      });

      const hits = frame.hits || [];
      if (lastHit === 0 && hits.length > 0) {
        lastHit = hits[hits.length - 1].seq;
      } else {
        for (const h of hits) {
          if (h.seq <= lastHit) continue;
          lastHit = h.seq;
          popBurst(h.floorIndex, h.x, h.y, h.word);
        }
      }
    });

    return () => {
      stop();
      for (const timer of burstTimer.values()) clearTimeout(timer);
    };
  },
});
