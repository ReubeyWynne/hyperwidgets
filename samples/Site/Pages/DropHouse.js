(() => {
  'use strict';

  const root = () => document.getElementById('dh-house');
  const isMuted = () => root()?.classList.contains('dh-muted') ?? true;
  const isFollowing = () => root()?.classList.contains('dh-following') ?? false;
  const visitorId = () => root()?.dataset.dhVisitor || 'guest';
  const emitSelected = (floorId, partId) =>
    root()?.dispatchEvent(Object.assign(new Event('dh-selected'), { floorId, partId }));

  // Compact Web Audio foley synth (respects #dh-house.dh-muted).
  let ac = null,
    master = null,
    noise = null;
  const scale = [261.63, 293.66, 329.63, 392.0, 440.0];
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
    const t = ctx.currentTime + off,
      o = ctx.createOscillator(),
      g = ctx.createGain();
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
    } else if (name === 'tired') tone('sawtooth', 260, 110, 0.26, 0.08);
    else if (name === 'jam') {
      tone('square', 130, 95, 0.2, 0.11);
      tone('square', 98, 74, 0.24, 0.11, 0.15);
    } else if (name === 'goal') {
      tone('triangle', 523.25, 0, 0.2, 0.18);
      tone('triangle', 659.25, 0, 0.2, 0.18, 0.08);
      tone('triangle', 783.99, 0, 0.36, 0.22, 0.16);
    } else if (name === 'whoosh') {
      const ctx = audio();
      if (!ctx || !noise) return;
      const t = ctx.currentTime,
        s = ctx.createBufferSource(),
        f = ctx.createBiquadFilter(),
        g = ctx.createGain();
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

  // Frame state, marble interpolation, and server-rendered comic burst positioning.
  let lastHit = 0,
    lastScroll = 0,
    lastFrameAt = performance.now(),
    marbles = [],
    drag = null;
  const burstIdx = new Map(),
    burstTimer = new Map();
  const floorSvg = (idx) => document.querySelector(`.dh-floor[data-dh-index="${idx}"] svg`);

  const popBurst = (idx, x, y, word) => {
    const svg = floorSvg(idx);
    if (!svg) return;
    const slot = burstIdx.get(idx) ?? 0;
    burstIdx.set(idx, (slot + 1) % 3);
    const el = svg.querySelector(`.dh-burst[data-slot="${slot}"]`);
    if (!el) return;
    el.setAttribute('data-word', word);
    el.removeAttribute('hidden');
    el.classList.remove('dh-pop');
    el.setAttribute(
      'transform',
      `translate(${Math.max(44, Math.min(346, x)).toFixed(1)} ${Math.max(34, Math.min(246, y)).toFixed(1)})`,
    );
    void el.getBoundingClientRect();
    el.classList.add('dh-pop');
    const key = `${idx}:${slot}`;
    clearTimeout(burstTimer.get(key));
    burstTimer.set(
      key,
      setTimeout(() => {
        el.setAttribute('hidden', 'hidden');
        el.classList.remove('dh-pop');
      }, 620),
    );
  };

  const applyFrame = (raw) => {
    if (!raw) return;
    const nextM = [],
      pMap = new Map(),
      fMap = new Map(),
      hits = [];
    for (const sec of raw.split('|')) {
      if (sec.startsWith('M:') && sec.length > 2)
        for (const it of sec.slice(2).split(';')) {
          const p = it.split(',');
          if (p.length >= 8)
            nextM.push({
              id: +p[0],
              f: +p[1],
              x: +p[2],
              y: +p[3],
              vx: +p[4],
              vy: +p[5],
              sp: +p[6],
              st: +p[7],
            });
        }
      else if (sec.startsWith('P:') && sec.length > 2)
        for (const it of sec.slice(2).split(';')) {
          const p = it.split(',');
          if (p.length >= 6) pMap.set(`${p[0]}:${p[1]}`, { fl: +p[2], x: +p[3], y: +p[4], a: +p[5] });
        }
      else if (sec.startsWith('B:') && sec.length > 2)
        for (const it of sec.slice(2).split(';')) {
          const [fid, fl] = it.split(':'),
            [lit, byp] = (fl || '0,0').split(',');
          fMap.set(fid, { lit: lit === '1', byp: byp === '1' });
        }
      else if (sec.startsWith('H:') && sec.length > 2)
        for (const it of sec.slice(2).split(';')) {
          const p = it.split(',');
          if (p.length >= 7)
            hits.push({ seq: +p[0], f: +p[1], x: +p[2], y: +p[3], w: p[4], s: p[5], p: +p[6] });
        }
    }
    marbles = nextM;
    lastFrameAt = performance.now();
    document.querySelectorAll('.dh-floor').forEach((fl) => {
      const st = fMap.get(fl.dataset.dhFloor),
        svg = fl.querySelector('.dh-floor-scene svg');
      if (!svg) return;
      svg.querySelector('.dh-bell')?.classList.toggle('dh-lit', Boolean(st?.lit));
      svg.classList.toggle('dh-floor-bypass', Boolean(st?.byp));
    });
    document.querySelectorAll('.dh-part').forEach((el) => {
      const st = pMap.get(`${el.dataset.dhFloor}:${el.dataset.dhPart}`);
      const draggingMe =
        drag && String(drag.fid) === el.dataset.dhFloor && String(drag.pid) === el.dataset.dhPart;
      el.classList.toggle('dh-active', Boolean(st && st.fl & 1));
      el.classList.toggle('dh-tired', Boolean(st && st.fl & 2));
      if (st && st.fl & 4 && !draggingMe)
        el.setAttribute(
          'transform',
          `translate(${st.x.toFixed(1)} ${st.y.toFixed(1)}) rotate(${st.a.toFixed(1)})`,
        );
    });
    if (lastHit === 0 && hits.length > 0) lastHit = hits[hits.length - 1].seq;
    else
      for (const h of hits)
        if (h.seq > lastHit) {
          lastHit = h.seq;
          popBurst(h.f, h.x, h.y, h.w);
          sfx(h.s, h.p);
        }
  };

  const tick = (now) => {
    const dt = Math.min(0.08, Math.max(0, (now - lastFrameAt) / 1000)),
      byFloor = new Map();
    for (const m of marbles) {
      if (!byFloor.has(m.f)) byFloor.set(m.f, []);
      byFloor.get(m.f).push(m);
    }
    document.querySelectorAll('.dh-floor').forEach((fl) => {
      const svg = fl.querySelector('.dh-floor-scene svg');
      if (!svg) return;
      const list = byFloor.get(+fl.dataset.dhIndex) || [];
      for (let i = 0; i < 4; i++) {
        const g = svg.querySelector(`.dh-m-slot[data-slot="${i}"]`);
        if (!g) continue;
        const m = list[i];
        if (!m) g.setAttribute('hidden', 'hidden');
        else {
          g.removeAttribute('hidden');
          g.setAttribute('data-style', String(m.st % 8));
          g.setAttribute(
            'transform',
            `translate(${(m.x + m.vx * dt * 0.45).toFixed(1)} ${(m.y + m.vy * dt * 0.45).toFixed(1)}) rotate(${(m.sp + m.vx * dt).toFixed(1)})`,
          );
        }
      }
    });
    if (isFollowing() && marbles.length > 0 && now - lastScroll > 450) {
      lastScroll = now;
      const m = marbles[0],
        svg = floorSvg(m.f);
      if (svg) {
        const r = svg.getBoundingClientRect(),
          y = r.top + window.scrollY + (m.y / 280) * r.height - window.innerHeight * 0.45;
        if (Math.abs(y - window.scrollY) > 70) window.scrollTo({ top: Math.max(0, y), behavior: 'smooth' });
      }
    }
    requestAnimationFrame(tick);
  };

  // Pointer drag/rotate for owned SVG parts only (poke/rotate-step/delete/jump are pure Hyper routes).
  const svgPt = (svg, cx, cy) => {
    const pt = svg.createSVGPoint();
    pt.x = cx;
    pt.y = cy;
    const ctm = svg.getScreenCTM();
    return ctm ? pt.matrixTransform(ctm.inverse()) : { x: 0, y: 0 };
  };
  const sendMove = (d, commit) =>
    fetch(
      `/drophouse/part/move/${d.fid}/${d.pid}/${visitorId()}/${Math.round(d.x)}/${Math.round(d.y)}/${Math.round(d.a)}/${commit ? 1 : 0}`,
      { method: 'POST', headers: { Accept: 'text/event-stream' } },
    ).catch(() => {});

  document.addEventListener('pointerdown', (e) => {
    if (!e.target.closest?.('#dh-house')) return;
    audio();
    const el = e.target.closest?.('.dh-part-owned');
    if (!el) return;
    const svg = el.closest('svg');
    if (!svg) return;
    const tr = el.getAttribute('transform') || '',
      mT = tr.match(/translate\(\s*([-\d.]+)[\s,]+([-\d.]+)/),
      mR = tr.match(/rotate\(\s*([-\d.]+)/);
    const x = mT ? +mT[1] : 195,
      y = mT ? +mT[2] : 140,
      a = mR ? +mR[1] : 0,
      pt = svgPt(svg, e.clientX, e.clientY);
    document.querySelectorAll('.dh-part.dh-selected').forEach((n) => n.classList.remove('dh-selected'));
    el.classList.add('dh-selected');
    const fid = +el.dataset.dhFloor,
      pid = +el.dataset.dhPart;
    emitSelected(fid, pid);
    drag = {
      fid,
      pid,
      rot: Boolean(e.target.closest('.dh-rot-handle')),
      svg,
      el,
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
    el.setPointerCapture?.(e.pointerId);
    e.preventDefault();
  });
  document.addEventListener('pointermove', (e) => {
    if (!drag) return;
    const pt = svgPt(drag.svg, e.clientX, e.clientY);
    if (drag.rot) {
      drag.a = (Math.atan2(pt.y - drag.by, pt.x - drag.bx) * 180) / Math.PI;
      drag.moved = true;
    } else {
      const dx = pt.x - drag.sx,
        dy = pt.y - drag.sy;
      if (Math.hypot(dx, dy) > 3) drag.moved = true;
      drag.x = Math.max(30, Math.min(360, drag.bx + dx));
      drag.y = Math.max(30, Math.min(250, drag.by + dy));
    }
    drag.el.setAttribute(
      'transform',
      `translate(${drag.x.toFixed(1)} ${drag.y.toFixed(1)}) rotate(${drag.a.toFixed(1)})`,
    );
    const now = performance.now();
    if (drag.moved && now - drag.last > 90) {
      drag.last = now;
      sendMove(drag, false);
    }
  });
  const endDrag = () => {
    if (!drag) return;
    const d = drag;
    drag = null;
    if (d.moved) sendMove(d, true);
  };
  document.addEventListener('pointerup', endDrag);
  document.addEventListener('pointercancel', endDrag);

  const readFrame = () => {
    const el = document.getElementById('dh-frame');
    if (el) applyFrame(el.getAttribute('data-dh-frame'));
  };
  new MutationObserver((recs) => {
    for (const r of recs)
      if (r.attributeName === 'data-dh-frame' || r.type === 'childList') {
        readFrame();
        break;
      }
  }).observe(document.documentElement, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ['data-dh-frame'],
  });

  const boot = () => {
    if (!root()) return;
    readFrame();
    requestAnimationFrame(tick);
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
  else boot();
})();
