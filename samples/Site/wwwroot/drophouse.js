import { attribute, effect, root } from 'datastar';

const scale = [261.63, 293.66, 329.63, 392.0, 440.0];

attribute({
  name: 'drop-house',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    const isMuted = () => el.classList.contains('dh-muted');
    const isFollowing = () => el.classList.contains('dh-following');

    // Compact Web Audio foley synth (respects #dh-house.dh-muted).
    let ac = null;
    let master = null;
    let noise = null;
    const audio = () => {
      if (isMuted()) return null;
      if (!ac) {
        const Ctor = window.AudioContext || window.webkitAudioContext;
        if (!Ctor) return null;
        ac = new Ctor({ latencyHint: 'balanced' });
        master = ac.createGain();
        master.gain.value = 0.55;
        master.connect(ac.destination);
        noise = ac.createBuffer(1, Math.floor(ac.sampleRate * 0.5), ac.sampleRate);
        const d = noise.getChannelData(0);
        for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
      }
      if (ac.state === 'suspended') ac.resume().catch(() => {});
      return ac;
    };
    const tone = (type, f0, f1, dur, peak, off = 0) => {
      const ctx = audio();
      if (!ctx) return;
      const t = ctx.currentTime + off;
      const o = ctx.createOscillator();
      const g = ctx.createGain();
      o.type = type;
      o.frequency.setValueAtTime(f0, t);
      if (f1) o.frequency.exponentialRampToValueAtTime(Math.max(40, f1), t + dur);
      g.gain.setValueAtTime(0.0001, t);
      g.gain.exponentialRampToValueAtTime(peak, t + 0.006);
      g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
      o.connect(g);
      g.connect(master);
      o.start(t);
      o.stop(t + dur + 0.02);
    };
    const sfx = (name, step = 0) => {
      if (isMuted()) return;
      const n = scale[Math.abs(step) % scale.length];
      if (name === 'boing') {
        tone('sine', 190, 520, 0.16, 0.2);
        tone('triangle', 380, 240, 0.14, 0.08, 0.03);
      } else if (name === 'kronk') {
        tone('square', 175, 92, 0.11, 0.12);
        tone('triangle', 340, 140, 0.08, 0.12, 0.015);
      } else if (name === 'ding') {
        tone('sine', n * 2, 0, 0.46, 0.2);
        tone('sine', n * 4.02, 0, 0.24, 0.08);
      } else if (name === 'tired') {
        tone('sawtooth', 260, 110, 0.26, 0.08);
      } else if (name === 'jam') {
        tone('square', 130, 95, 0.2, 0.11);
        tone('square', 98, 74, 0.24, 0.11, 0.15);
      } else if (name === 'goal') {
        tone('triangle', 523.25, 0, 0.2, 0.18);
        tone('triangle', 659.25, 0, 0.2, 0.18, 0.08);
        tone('triangle', 783.99, 0, 0.36, 0.22, 0.16);
      } else if (name === 'whoosh') {
        const ctx = audio();
        if (!ctx || !noise) return;
        const t = ctx.currentTime;
        const s = ctx.createBufferSource();
        const f = ctx.createBiquadFilter();
        const g = ctx.createGain();
        s.buffer = noise;
        f.type = 'bandpass';
        f.Q.value = 1.4;
        f.frequency.setValueAtTime(420, t);
        f.frequency.exponentialRampToValueAtTime(1400, t + 0.16);
        g.gain.setValueAtTime(0.0001, t);
        g.gain.exponentialRampToValueAtTime(0.15, t + 0.03);
        g.gain.exponentialRampToValueAtTime(0.0001, t + 0.22);
        s.connect(f);
        f.connect(g);
        g.connect(master);
        s.start(t);
        s.stop(t + 0.24);
      }
    };

    let lastHit = 0;
    let lastScroll = 0;
    let lastFrameAt = performance.now();
    let marbles = [];
    let drag = null;
    let rafId = 0;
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

    const applyFrame = (frame) => {
      marbles = frame.marbles || [];
      lastFrameAt = performance.now();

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
        const draggingMe =
          drag && String(drag.fid) === part.dataset.dhFloor && String(drag.pid) === part.dataset.dhPart;
        part.classList.toggle('dh-active', Boolean(st && st.flags & 1));
        part.classList.toggle('dh-tired', Boolean(st && st.flags & 2));
        if (st && st.flags & 4 && !draggingMe) {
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
          sfx(h.sfx, h.pitch);
        }
      }
    };

    const tick = (now) => {
      const dt = Math.min(0.08, Math.max(0, (now - lastFrameAt) / 1000));
      const active = new Map();
      for (const m of marbles) {
        const key = `${m.floorIndex}:${m.style % 8}`;
        active.set(key, m);
      }

      el.querySelectorAll('.dh-floor').forEach((node) => {
        const svg = node.querySelector('.dh-floor-scene svg');
        if (!svg) return;
        const idx = node.dataset.dhIndex;
        for (let style = 0; style < 8; style++) {
          const g = svg.querySelector(`.dh-m-slot[data-slot="${style}"]`);
          if (!g) continue;
          const m = active.get(`${idx}:${style}`);
          if (!m) {
            g.setAttribute('hidden', 'hidden');
          } else {
            g.removeAttribute('hidden');
            g.setAttribute(
              'transform',
              `translate(${(m.x + m.vx * dt * 0.45).toFixed(1)} ${(m.y + m.vy * dt * 0.45).toFixed(1)}) rotate(${(m.spin + m.vx * dt).toFixed(1)})`,
            );
          }
        }
      });

      if (isFollowing() && marbles.length > 0 && now - lastScroll > 450) {
        lastScroll = now;
        const m = marbles[0];
        const svg = floorSvg(m.floorIndex);
        if (svg) {
          const r = svg.getBoundingClientRect();
          const y = r.top + window.scrollY + (m.y / 280) * r.height - window.innerHeight * 0.45;
          if (Math.abs(y - window.scrollY) > 70) {
            window.scrollTo({ top: Math.max(0, y), behavior: 'smooth' });
          }
        }
      }

      rafId = requestAnimationFrame(tick);
    };

    // React to Patch.Signals(_dhFrame) without MutationObserver or hidden DOM elements.
    const stop = effect(() => {
      const frame = root[options.frame];
      if (!frame) return;
      void frame.rev;
      applyFrame(frame);
    });

    const svgPt = (svg, cx, cy) => {
      const pt = svg.createSVGPoint();
      pt.x = cx;
      pt.y = cy;
      const ctm = svg.getScreenCTM();
      return ctm ? pt.matrixTransform(ctm.inverse()) : { x: 0, y: 0 };
    };

    const emitMove = (d, commit) => {
      const payload = root[options.drag];
      if (!payload) return;
      payload.floorId = d.fid;
      payload.partId = d.pid;
      payload.x = Math.round(d.x);
      payload.y = Math.round(d.y);
      payload.angle = Math.round(d.a);
      payload.commit = commit;
      el.dispatchEvent(new Event('dh-moved'));
    };

    const onDown = (e) => {
      audio();
      const target = e.target.closest?.('.dh-part-owned');
      if (!target) return;
      const svg = target.closest('svg');
      if (!svg) return;
      const tr = target.getAttribute('transform') || '';
      const mT = tr.match(/translate\(\s*([-\d.]+)[\s,]+([-\d.]+)/);
      const mR = tr.match(/rotate\(\s*([-\d.]+)/);
      const x = mT ? +mT[1] : 195;
      const y = mT ? +mT[2] : 140;
      const a = mR ? +mR[1] : 0;
      const pt = svgPt(svg, e.clientX, e.clientY);
      const fid = +target.dataset.dhFloor;
      const pid = +target.dataset.dhPart;
      el.dispatchEvent(Object.assign(new Event('dh-selected'), { floorId: fid, partId: pid }));
      drag = {
        fid,
        pid,
        rot: Boolean(e.target.closest('.dh-rot-handle')),
        svg,
        target,
        sx: pt.x,
        sy: pt.y,
        bx: x,
        by: y,
        x,
        y,
        a,
        last: 0,
        moved: false,
      };
      target.setPointerCapture?.(e.pointerId);
      e.preventDefault();
    };

    const onMove = (e) => {
      if (!drag) return;
      const pt = svgPt(drag.svg, e.clientX, e.clientY);
      if (drag.rot) {
        drag.a = (Math.atan2(pt.y - drag.by, pt.x - drag.bx) * 180) / Math.PI;
        drag.moved = true;
      } else {
        const dx = pt.x - drag.sx;
        const dy = pt.y - drag.sy;
        if (Math.hypot(dx, dy) > 3) drag.moved = true;
        drag.x = Math.max(30, Math.min(360, drag.bx + dx));
        drag.y = Math.max(30, Math.min(250, drag.by + dy));
      }
      drag.target.setAttribute(
        'transform',
        `translate(${drag.x.toFixed(1)} ${drag.y.toFixed(1)}) rotate(${drag.a.toFixed(1)})`,
      );
      const now = performance.now();
      if (drag.moved && now - drag.last > 90) {
        drag.last = now;
        emitMove(drag, false);
      }
    };

    const onUp = () => {
      if (!drag) return;
      const d = drag;
      drag = null;
      if (d.moved) emitMove(d, true);
    };

    el.addEventListener('pointerdown', onDown);
    document.addEventListener('pointermove', onMove);
    document.addEventListener('pointerup', onUp);
    document.addEventListener('pointercancel', onUp);
    rafId = requestAnimationFrame(tick);

    return () => {
      stop();
      cancelAnimationFrame(rafId);
      for (const timer of burstTimer.values()) clearTimeout(timer);
      el.removeEventListener('pointerdown', onDown);
      document.removeEventListener('pointermove', onMove);
      document.removeEventListener('pointerup', onUp);
      document.removeEventListener('pointercancel', onUp);
      ac?.close().catch(() => {});
    };
  },
});
