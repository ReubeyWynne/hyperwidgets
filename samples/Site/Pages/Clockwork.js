(() => {
  'use strict';

  const house = () => document.getElementById('cw-house');
  // The page holds this state in signals, and each element declares what it does with them.
  const tell = (name, detail) => house()?.dispatchEvent(Object.assign(new Event(name), detail));
  const isMuted = () => {
    const el = house();
    return !el || el.classList.contains('cw-muted');
  };
  const compact = () => window.matchMedia('(max-width: 760px)').matches;

  // ------------------------------------------------------------------ Web Audio foley
  // Everything is synthesised: no audio files. Each sound is rendered once, with its room reverb, into a
  // buffer, so that playing it costs a phone one node. The master gain drops to silence within a few
  // milliseconds when sound is switched off.
  let ctx = null;
  let master = null;
  let bus = null;
  let white = null;
  let pink = null;
  let lastSeq = 0;
  let ir = null;
  const rendered = new Map();

  const build = () => {
    const Ctor = window.AudioContext || window.webkitAudioContext;
    if (!Ctor) return false;
    // A larger output buffer than the default, which crackles on phones when the page is busy.
    ctx = new Ctor({ latencyHint: 'balanced' });
    master = ctx.createGain();
    master.gain.value = 0;
    const squash = ctx.createDynamicsCompressor();
    squash.threshold.value = -16;
    squash.ratio.value = 4;
    squash.attack.value = 0.004;
    squash.release.value = 0.2;
    master.connect(squash);
    squash.connect(ctx.destination);

    const length = Math.floor(ctx.sampleRate * 1.7);
    ir = ctx.createBuffer(2, length, ctx.sampleRate);
    for (let c = 0; c < 2; c++) {
      const data = ir.getChannelData(c);
      for (let i = 0; i < length; i++) data[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / length, 2.7);
    }
    // The ambience loops are noise and a drone, which need no reverb.
    bus = master;

    const frames = ctx.sampleRate * 2;
    white = ctx.createBuffer(1, frames, ctx.sampleRate);
    pink = ctx.createBuffer(1, frames, ctx.sampleRate);
    const w = white.getChannelData(0);
    const p = pink.getChannelData(0);
    let b0 = 0,
      b1 = 0,
      b2 = 0;
    for (let i = 0; i < frames; i++) {
      const r = Math.random() * 2 - 1;
      w[i] = r;
      b0 = 0.99765 * b0 + r * 0.099046;
      b1 = 0.963 * b1 + r * 0.2965164;
      b2 = 0.57 * b2 + r * 1.0526913;
      p[i] = (b0 + b1 + b2 + r * 0.1848) * 0.22;
    }
    prerender();
    return true;
  };

  /** The dry and reverberant paths that a sound is rendered through. */
  const roomInto = (destination) => {
    const input = ctx.createGain();
    const dry = ctx.createGain();
    dry.gain.value = 0.82;
    const wet = ctx.createGain();
    wet.gain.value = 0.3;
    const room = ctx.createConvolver();
    room.buffer = ir;
    input.connect(dry);
    dry.connect(destination);
    input.connect(room);
    room.connect(wet);
    wet.connect(destination);
    return input;
  };

  /** Cuts the silence off the end of a rendered sound. */
  const trim = (buffer) => {
    let end = 1;
    for (let c = 0; c < buffer.numberOfChannels; c++) {
      const data = buffer.getChannelData(c);
      let i = data.length;
      while (i > end && Math.abs(data[i - 1]) < 0.0004) i--;
      end = i;
    }
    const short = ctx.createBuffer(buffer.numberOfChannels, end, buffer.sampleRate);
    for (let c = 0; c < buffer.numberOfChannels; c++)
      short.copyToChannel(buffer.getChannelData(c).subarray(0, end), c);
    return short;
  };

  // The synthesis below writes to `ctx` and `bus` without waiting, so both point at an offline
  // context while a sound is scheduled, and then back.
  const render = (key, synth) => {
    const live = [ctx, bus];
    const offline = new OfflineAudioContext(2, Math.ceil(live[0].sampleRate * 5), live[0].sampleRate);
    ctx = offline;
    try {
      bus = roomInto(offline.destination);
      synth();
    } finally {
      [ctx, bus] = live;
    }
    return offline.startRendering().then((buffer) => rendered.set(key, trim(buffer)));
  };

  // One at a time, so that rendering never competes with itself on a small phone.
  const prerender = async () => {
    const all = [...[0, 1, 2].map((v) => ['voice' + v, () => voice(v, 0)]), ...Object.entries(sounds)];
    for (const [key, synth] of all) await render(key, synth).catch(() => {});
  };

  /** Plays the rendered sound, or synthesises it through the room if it isn't ready yet. */
  const sound = (key, synth, t = ctx.currentTime) => {
    const buffer = rendered.get(key);
    if (buffer) {
      const src = ctx.createBufferSource();
      src.buffer = buffer;
      src.connect(master);
      src.start(t);
      return src;
    }
    const dryBus = bus;
    bus = roomInto(master);
    try {
      synth();
    } finally {
      bus = dryBus;
    }
  };

  const audio = () => {
    if (isMuted()) return null;
    if (!ctx && !build()) return null;
    if (ctx.state === 'suspended') ctx.resume().catch(() => {});
    master.gain.setTargetAtTime(0.9, ctx.currentTime, 0.02);
    return ctx;
  };

  /** Silence everything at once. A later unmute fades the master back in. */
  const hush = () => {
    if (!ctx) return;
    master.gain.cancelScheduledValues(ctx.currentTime);
    master.gain.setTargetAtTime(0, ctx.currentTime, 0.012);
    stopAmbience();
  };

  const level = (gain, t, attack, peak, decay) => {
    gain.gain.cancelScheduledValues(t);
    gain.gain.setValueAtTime(0.0001, t);
    gain.gain.exponentialRampToValueAtTime(Math.max(peak, 0.0002), t + attack);
    gain.gain.exponentialRampToValueAtTime(0.0001, t + attack + decay);
  };

  const osc = (type, freq, end, t, attack, peak, decay, dest, detune = 0) => {
    const o = ctx.createOscillator();
    const g = ctx.createGain();
    o.type = type;
    o.frequency.setValueAtTime(freq, t);
    if (end && end !== freq) o.frequency.exponentialRampToValueAtTime(end, t + attack + decay);
    o.detune.value = detune;
    level(g, t, attack, peak, decay);
    o.connect(g);
    g.connect(dest || bus);
    o.start(t);
    o.stop(t + attack + decay + 0.05);
    return o;
  };

  const hiss = (t, dur, type, freq, q, attack, peak, dest, sweepTo) => {
    const src = ctx.createBufferSource();
    src.buffer = white;
    src.loop = true;
    const f = ctx.createBiquadFilter();
    f.type = type;
    f.frequency.setValueAtTime(freq, t);
    if (sweepTo) f.frequency.exponentialRampToValueAtTime(sweepTo, t + dur);
    f.Q.value = q;
    const g = ctx.createGain();
    level(g, t, attack, peak, dur - attack);
    src.connect(f);
    f.connect(g);
    g.connect(dest || bus);
    src.start(t, Math.random());
    src.stop(t + dur + 0.05);
  };

  /** A warm bell: inharmonic partials with their own decay times, a slow beat and a tiny strike. */
  const bell = (freq, vel = 1, tail = 1.7, t = ctx.currentTime) => {
    const tone = ctx.createBiquadFilter();
    tone.type = 'lowpass';
    tone.frequency.value = 5200;
    tone.connect(bus);
    const parts = [
      [1, 1, 1],
      [2.0, 0.46, 0.62],
      [2.76, 0.3, 0.42],
      [4.07, 0.14, 0.28],
      [5.4, 0.07, 0.17],
    ];
    for (const [ratio, amp, life] of parts) {
      osc('sine', freq * ratio, null, t, 0.004, 0.09 * vel * amp, tail * life, tone);
    }
    osc('sine', freq * 1.004, null, t, 0.004, 0.05 * vel, tail * 0.9, tone);
    hiss(t, 0.03, 'bandpass', 3400, 1.4, 0.002, 0.05 * vel, tone);
  };

  const tick = (vel = 1, pitch = 1, t = ctx.currentTime) => {
    hiss(t, 0.05, 'bandpass', 1900 * pitch, 7, 0.001, 0.12 * vel);
    osc('sine', 880 * pitch, 520 * pitch, t, 0.001, 0.05 * vel, 0.05);
  };

  const click = (vel = 1) => {
    const t = ctx.currentTime;
    hiss(t, 0.028, 'highpass', 2200, 0.8, 0.001, 0.1 * vel);
    osc('triangle', 1500, 700, t, 0.001, 0.04 * vel, 0.03);
  };

  const sounds = {
    focus() {
      const t = ctx.currentTime;
      osc('sine', 460, 340, t, 0.003, 0.04, 0.07);
      hiss(t, 0.03, 'bandpass', 1300, 3, 0.001, 0.04);
    },
    switch() {
      const t = ctx.currentTime;
      click(1);
      osc('sine', 2400, 2100, t + 0.012, 0.002, 0.03, 0.09);
    },
    step() {
      tick(0.9, 1.15);
    },
    lever() {
      const t = ctx.currentTime;
      const low = ctx.createBiquadFilter();
      low.type = 'lowpass';
      low.frequency.value = 700;
      low.connect(bus);
      osc('square', 150, 82, t, 0.004, 0.09, 0.13, low);
      hiss(t, 0.06, 'lowpass', 900, 0.7, 0.002, 0.1);
      click(0.8);
      osc('sine', 1250, null, t + 0.05, 0.002, 0.025, 0.2);
    },
    valve() {
      const t = ctx.currentTime;
      for (let i = 0; i < 5; i++) {
        hiss(t + i * 0.045, 0.03, 'bandpass', 1500 + i * 120, 4, 0.001, 0.09);
        osc('triangle', 330 + i * 18, 280, t + i * 0.045, 0.002, 0.035, 0.035);
      }
      const creak = ctx.createBiquadFilter();
      creak.type = 'bandpass';
      creak.frequency.value = 420;
      creak.Q.value = 4;
      creak.connect(bus);
      osc('sawtooth', 92, 138, t, 0.02, 0.03, 0.26, creak);
      hiss(t + 0.18, 0.12, 'highpass', 4200, 0.6, 0.02, 0.025);
    },
    breaker() {
      const t = ctx.currentTime;
      osc('sine', 98, 34, t, 0.003, 0.34, 0.42);
      const low = ctx.createBiquadFilter();
      low.type = 'lowpass';
      low.frequency.value = 520;
      low.connect(bus);
      hiss(t, 0.16, 'lowpass', 520, 0.8, 0.002, 0.28, low);
      click(1.4);
      bell(1320, 0.4, 0.5, t + 0.02);
      osc('square', 62, 48, t + 0.03, 0.005, 0.09, 0.3, low);
    },
    capsule() {
      const t = ctx.currentTime;
      hiss(t, 0.62, 'bandpass', 520, 1.5, 0.06, 0.2, bus, 2800);
      hiss(t + 0.05, 0.5, 'bandpass', 1500, 2.5, 0.05, 0.06, bus, 4200);
      osc('sine', 300, 140, t, 0.01, 0.08, 0.3);
      click(0.8);
    },
    dome() {
      const t = ctx.currentTime;
      const low = ctx.createBiquadFilter();
      low.type = 'lowpass';
      low.frequency.value = 280;
      low.connect(bus);
      hiss(t, 1.1, 'lowpass', 280, 0.9, 0.35, 0.2, low);
      for (let i = 0; i < 9; i++) tick(0.35, 0.7 + (i % 3) * 0.04);
      osc('sawtooth', 70, 96, t, 0.25, 0.05, 0.8, low);
    },
    cat() {
      const t = ctx.currentTime;
      const vowel = ctx.createBiquadFilter();
      vowel.type = 'bandpass';
      vowel.frequency.value = 1100;
      vowel.Q.value = 3;
      vowel.connect(bus);
      const o = osc('sawtooth', 430, 760, t, 0.04, 0.06, 0.2, vowel);
      o.frequency.exponentialRampToValueAtTime(520, t + 0.42);
      hiss(t + 0.02, 0.08, 'bandpass', 2600, 2, 0.005, 0.02);
    },
    star() {
      const t = ctx.currentTime;
      bell(1318.5, 0.7, 2.4, t);
      bell(1976, 0.45, 2.1, t + 0.09);
      bell(2637, 0.25, 1.8, t + 0.19);
    },
    steam() {
      const t = ctx.currentTime;
      osc('sine', 70, 48, t, 0.004, 0.18, 0.25);
      hiss(t, 1.9, 'highpass', 3300, 0.7, 0.03, 0.2, bus, 7200);
      hiss(t, 1.5, 'bandpass', 5200, 1.2, 0.05, 0.1);
      const whistle = osc('sine', 1180, 940, t + 0.04, 0.05, 0.06, 1.1);
      const wobble = ctx.createOscillator();
      const depth = ctx.createGain();
      wobble.frequency.value = 9;
      depth.gain.value = 22;
      wobble.connect(depth);
      depth.connect(whistle.detune);
      wobble.start(t);
      wobble.stop(t + 1.3);
    },
    arrive() {
      const t = ctx.currentTime;
      osc('sine', 120, 52, t, 0.003, 0.24, 0.2);
      hiss(t, 0.1, 'lowpass', 700, 0.8, 0.002, 0.16);
      hiss(t + 0.02, 0.22, 'highpass', 3000, 0.7, 0.01, 0.07);
      bell(1568, 0.35, 0.9, t + 0.09);
    },
    drip() {
      const t = ctx.currentTime;
      for (const [offset, f] of [
        [0, 1500],
        [0.19, 1200],
        [0.36, 1750],
      ]) {
        osc('sine', f, f * 0.28, t + offset, 0.002, 0.07, 0.08);
      }
      for (let i = 0; i < 7; i++) {
        hiss(t + 0.45 + Math.random() * 1.1, 0.025, 'highpass', 3600, 1, 0.001, 0.05 + Math.random() * 0.05);
      }
    },
  };

  const voice = (index, t = ctx.currentTime) => {
    if (index === 0) {
      bell(587.33, 0.55, 1.5, t);
    } else if (index === 1) {
      tick(1, 1, t);
    } else {
      const low = ctx.createBiquadFilter();
      low.type = 'lowpass';
      low.frequency.value = 300;
      low.connect(bus);
      osc('sawtooth', 73.42, null, t, 0.03, 0.09, 0.42, low, -6);
      osc('sawtooth', 73.42, null, t, 0.03, 0.09, 0.42, low, 7);
      osc('sine', 146.83, 142, t, 0.01, 0.07, 0.3, low);
    }
  };

  // ------------------------------------------------------------------ ambience (rain, boiler, crackle)
  let ambient = null;
  let crackle = 0;
  let patter = 0;
  const readAmbience = () => {
    const raw = document.getElementById('cw-audio-cue')?.getAttribute('data-cw-amb') || '';
    const state = {};
    for (const part of raw.split(';')) {
      const [k, v] = part.split('=');
      if (k) state[k] = Number(v);
    }
    return state;
  };

  const loop = (buffer, type, freq, q) => {
    const src = ctx.createBufferSource();
    src.buffer = buffer;
    src.loop = true;
    const f = ctx.createBiquadFilter();
    f.type = type;
    f.frequency.value = freq;
    f.Q.value = q;
    const g = ctx.createGain();
    g.gain.value = 0;
    src.connect(f);
    f.connect(g);
    g.connect(bus);
    src.start(0, Math.random());
    return { g, f, src };
  };

  const startAmbience = () => {
    if (ambient) return;
    ambient = {
      rain: loop(pink, 'bandpass', 3100, 0.5),
      roof: loop(pink, 'lowpass', 520, 0.7),
      boiler: loop(pink, 'lowpass', 130, 0.9),
    };
    const drone = ctx.createOscillator();
    const droneGain = ctx.createGain();
    drone.type = 'sine';
    drone.frequency.value = 52;
    droneGain.gain.value = 0;
    drone.connect(droneGain);
    droneGain.connect(bus);
    drone.start();
    ambient.drone = { o: drone, g: droneGain };
  };

  /** Furnace crackle and leak patter are random one-shots, so they run on timers while the sound is on. */
  const startTimers = () => {
    if (!crackle) {
      crackle = setInterval(() => {
        if (!ctx || isMuted() || document.hidden) return;
        const heat = readAmbience().heat || 0;
        if (Math.random() < 0.05 + heat * 0.12)
          hiss(ctx.currentTime, 0.02, 'highpass', 2600, 1, 0.001, 0.025 + heat * 0.01);
      }, 140);
    }
    if (!patter) {
      patter = setInterval(() => {
        if (!ctx || isMuted() || document.hidden) return;
        const s = readAmbience();
        if (s.rain && s.leak && Math.random() < 0.55) {
          osc('sine', 1300 + Math.random() * 500, 300, ctx.currentTime, 0.002, 0.03, 0.07);
        }
      }, 260);
    }
  };

  function stopAmbience() {
    clearInterval(crackle);
    clearInterval(patter);
    crackle = patter = 0;
    if (!ambient || !ctx) return;
    const t = ctx.currentTime;
    for (const key of ['rain', 'roof', 'boiler']) ambient[key].g.gain.setTargetAtTime(0, t, 0.03);
    ambient.drone.g.gain.setTargetAtTime(0, t, 0.03);
  }

  const applyAmbience = () => {
    if (isMuted()) return stopAmbience();
    if (!audio()) return;
    startAmbience();
    startTimers();
    const s = readAmbience();
    const t = ctx.currentTime;
    const heat = s.heat || 0;
    const wet = s.rain ? 1 : 0;
    ambient.rain.g.gain.setTargetAtTime(wet * 0.05, t, 0.8);
    ambient.roof.g.gain.setTargetAtTime(wet * (s.dark ? 0.09 : 0.06), t, 0.8);
    ambient.boiler.g.gain.setTargetAtTime([0.012, 0.03, 0.055, 0.08][heat] ?? 0.012, t, 0.6);
    ambient.drone.g.gain.setTargetAtTime([0.006, 0.016, 0.028, 0.04][heat] ?? 0.006, t, 0.6);
    ambient.drone.o.frequency.setTargetAtTime(50 + heat * 7, t, 0.5);
  };

  // ------------------------------------------------------------------ playback
  let recent = { name: '', at: 0 };
  const play = (name) => {
    const ac = audio();
    if (!ac || !sounds[name]) return;
    sound(name, sounds[name]);
  };

  const playCue = (raw) => {
    if (!raw || !house()) return;
    const colon = raw.indexOf(':');
    if (colon <= 0) return;
    const seq = Number(raw.slice(0, colon));
    const token = raw.slice(colon + 1);
    if (!Number.isFinite(seq) || seq <= lastSeq) return;
    const first = lastSeq === 0;
    lastSeq = seq;
    if (first || isMuted()) return;
    const ac = audio();
    if (!ac) return;
    // The tab that pressed a control has already heard it. Other tabs and chain reactions play here.
    if (token === recent.name && performance.now() - recent.at < 1400) return;
    play(token);
  };

  // The sequencer runs here. The server sends the pattern and the clock, and only when one of them changes.
  const show = (step, voices) => {
    for (const cell of document.querySelectorAll('#cw-deck-steps [data-step]')) {
      cell.classList.toggle('cw-step-now', cell.dataset.step === String(step));
    }
    tell('cw-voices', { voices });
    document.querySelector('.cw-vu-needle')?.setAttribute('transform', `rotate(${-42 + voices * 28} 50 48)`);
  };

  // Steps that are scheduled but not yet heard, so that pausing can take them back.
  const queued = new Set();
  const unqueue = () => {
    for (const q of queued) {
      clearTimeout(q.timer);
      for (const src of q.sources) src.stop();
    }
    queued.clear();
  };
  const onStep = (step, delay) => {
    const voices = [
      ...document.querySelectorAll(`#cw-deck-steps [data-step="${step}"][aria-pressed="true"]`),
    ].map((cell) => Number(cell.dataset.voice));
    const q = { sources: [] };
    q.timer = setTimeout(() => {
      queued.delete(q);
      show(step, voices.length);
    }, delay * 1000);
    queued.add(q);
    const ac = audio();
    if (!ac) return;
    for (const v of voices) {
      const at = ac.currentTime + delay;
      const src = sound('voice' + v, () => voice(v, at), at);
      if (src) q.sources.push(src);
    }
  };

  let offset = 0;
  let synced;
  // The server's clock minus this one, taken from the quickest of three requests.
  const sync = () =>
    (synced ??= (async () => {
      let best = Infinity;
      for (let i = 0; i < 3; i++) {
        const sent = Date.now();
        const response = await fetch('/clockwork/time', { cache: 'no-store' });
        const server = response.ok ? Number(await response.text()) : NaN;
        const received = Date.now();
        if (Number.isFinite(server) && received - sent < best) {
          best = received - sent;
          offset = server - (sent + received) / 2;
        }
      }
    })().catch(() => {}));

  // Calls onStep before each step, so that audio can be scheduled exactly. The lead is longer than the
  // worst stall seen while the camera zooms on a slow phone, so that a busy page doesn't drop beats.
  const follow = (onStep, lead = 450) => {
    let last;
    sync();
    setInterval(() => {
      const value = document.getElementById('cw-deck-steps')?.dataset.cwClock;
      if (!value) return;
      const [step, length, anchor, paused] = value.split(',');
      if (paused !== '') {
        if (last !== undefined) unqueue();
        last = undefined;
        return;
      }
      const now = Date.now() + offset;
      const count = Math.floor((now + lead - anchor) / step);
      if (count === last) return;
      // Every step since the last look, so that a stall shorter than the lead loses none.
      let next = last === undefined || count - last > 8 ? count : Math.min(last + 1, count);
      last = count;
      for (; next <= count; next++) {
        const delay = (Number(anchor) + next * step - now) / 1000;
        // A step that is already well past, after a sleeping tab wakes, is left out.
        if (delay > -0.05) onStep(((next % length) + Number(length)) % length, Math.max(0, delay));
      }
    }, 25);
  };

  let following = false;
  const startDeck = () => {
    if (following || !document.getElementById('cw-deck-steps')) return;
    following = true;
    follow(onStep);
  };

  const readCue = () => {
    const node = document.getElementById('cw-audio-cue');
    if (node) playCue(node.getAttribute('data-cw-cue'));
  };

  document.addEventListener('pointerdown', (e) => {
    if (e.target.closest?.('#cw-house')) audio();
  });

  document.addEventListener('click', (e) => {
    if (!e.target.closest?.('#cw-house')) return;
    const target = e.target.closest('[data-cw-sfx]');
    if (!target) return;
    const name = target.dataset.cwSfx;
    recent = { name, at: performance.now() };
    play(name);
    if (compact() && navigator.vibrate && name !== 'focus') navigator.vibrate(7);
  });

  const observer = new MutationObserver((records) => {
    let cue = false;
    let amb = false;
    let muting = false;
    for (const r of records) {
      if (r.attributeName === 'data-cw-cue') cue = true;
      else if (r.attributeName === 'data-cw-amb') amb = true;
      else if (r.attributeName === 'class' && r.target.id === 'cw-house') muting = true;
      else if (r.type === 'childList') cue = amb = true;
    }
    if (muting) isMuted() ? hush() : applyAmbience();
    if (cue) readCue();
    if (amb && !isMuted() && ctx) applyAmbience();
  });
  observer.observe(document.documentElement, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ['data-cw-cue', 'data-cw-amb', 'class'],
  });

  document.addEventListener('visibilitychange', () => {
    if (!ctx) return;
    if (document.hidden) ctx.suspend().catch(() => {});
    else if (!isMuted()) ctx.resume().catch(() => {});
  });

  // ------------------------------------------------------------------ camera
  // The camera reports its zoom, so the chrome knows when the whole house is in view.
  let bound = null;
  let wholeHouse = false;
  let calmTimer = 0;
  let frame = 0;
  const setZoom = (scale) => {
    wholeHouse = compact() && scale < 1.5;
    tell('cw-overview', { overview: wholeHouse });
  };

  const bindView = () => {
    startDeck();
    const view = document.getElementById('cw-view');
    if (!view || view === bound) return;
    bound = view;
    view.addEventListener('viewer-start', () => {
      clearTimeout(calmTimer);
      tell('cw-moving', { moving: true });
    });
    view.addEventListener('viewer-settled', (e) => {
      setZoom(e.scale);
      clearTimeout(calmTimer);
      calmTimer = setTimeout(() => tell('cw-moving', { moving: false }), 450);
    });
    view.addEventListener('viewer-change', (e) => {
      const scale = e.scale;
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(() => setZoom(scale));
    });
  };

  // From the overview, a tap anywhere inside a room steps the camera into it instead of working a control.
  const roomOf = (node) => {
    const room = node.closest?.('.cw-room');
    return room ? /cw-room-(\w+)/.exec(room.className)?.[1] : null;
  };
  const enter = (name) => {
    const tab = document.querySelector(`.cw-rail-tabs-mobile [data-cw-room="${name}"]`);
    if (!tab) return false;
    tab.click();
    return true;
  };
  const overview = () => wholeHouse;

  document.addEventListener(
    'click',
    (e) => {
      if (!overview() || !e.target.closest?.('#cw-view')) return;
      const name = roomOf(e.target);
      if (name && enter(name)) {
        e.preventDefault();
        e.stopPropagation();
        e.stopImmediatePropagation();
      }
    },
    true,
  );

  let down = null;
  document.addEventListener('pointerdown', (e) => {
    down = e.target.closest?.('#cw-view') ? { x: e.clientX, y: e.clientY } : null;
  });
  document.addEventListener('pointerup', (e) => {
    const start = down;
    down = null;
    if (!start || !overview() || e.target.closest('button,a')) return;
    if (Math.hypot(e.clientX - start.x, e.clientY - start.y) > 10) return;
    for (const room of document.querySelectorAll('#cw-view .cw-room')) {
      const r = room.getBoundingClientRect();
      if (e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom) {
        const name = /cw-room-(\w+)/.exec(room.className)?.[1];
        if (name) enter(name);
        return;
      }
    }
  });

  // On portrait phones, open on the whole house instead of a distant postage stamp.
  const frameMobileHouse = () => {
    if (!compact()) return;
    let attempts = 0;
    const tryFrame = () => {
      const entry = document.getElementById('cw-mob-entry');
      const view = document.getElementById('cw-view');
      const layer = view?.firstElementChild;
      if (!entry || !layer) return;
      entry.click();
      attempts += 1;
      const t = layer.style.transform || '';
      const zoomed = t.includes('scale(') && !/scale\(1(?:\.0+)?\)/.test(t);
      if (!zoomed && attempts < 12) setTimeout(tryFrame, 80);
    };
    setTimeout(tryFrame, 80);
  };

  const boot = () => {
    bindView();
    new MutationObserver(bindView).observe(document.body, { childList: true, subtree: true });
    frameMobileHouse();
  };
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot, { once: true });
  } else {
    boot();
  }
})();
