import { attribute, effect, root } from 'datastar';
import { createHitCursor } from '/drophouse-hits.js';

const scale = [261.63, 293.66, 329.63, 392.0, 440.0];

attribute({
  name: 'sfx',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    const newHits = createHitCursor();
    const isMuted = () => Boolean(root[options.mutedSignal]);

    let ac = null;
    let master = null;
    let noise = null;

    // The context is made on the first touch, muted or not, so that unmuting later needs no new gesture.
    const ensure = () => {
      if (!ac) {
        const Ctor = window.AudioContext || window.webkitAudioContext;
        if (!Ctor) return null;
        ac = new Ctor({ latencyHint: 'balanced' });
        master = ac.createGain();
        master.gain.value = 0.55;
        master.connect(ac.destination);
        noise = ac.createBuffer(1, Math.floor(ac.sampleRate * 0.5), ac.sampleRate);
        const data = noise.getChannelData(0);
        for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
      }
      if (ac.state === 'suspended') ac.resume().catch(() => {});
      return ac;
    };

    const tone = (ctx, type, f0, f1, dur, peak, off = 0) => {
      const t = ctx.currentTime + off;
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = type;
      osc.frequency.setValueAtTime(f0, t);
      if (f1) osc.frequency.exponentialRampToValueAtTime(Math.max(40, f1), t + dur);
      gain.gain.setValueAtTime(0.0001, t);
      gain.gain.exponentialRampToValueAtTime(peak, t + 0.006);
      gain.gain.exponentialRampToValueAtTime(0.0001, t + dur);
      osc.connect(gain);
      gain.connect(master);
      osc.start(t);
      osc.stop(t + dur + 0.02);
    };

    // The keys are the sound names that DropHouse.HitSfx lists. A test keeps the two lists equal.
    const voices = {
      boing(ctx) {
        tone(ctx, 'sine', 190, 520, 0.16, 0.2);
        tone(ctx, 'triangle', 380, 240, 0.14, 0.08, 0.03);
      },
      kronk(ctx) {
        tone(ctx, 'square', 175, 92, 0.11, 0.12);
        tone(ctx, 'triangle', 340, 140, 0.08, 0.12, 0.015);
      },
      ding(ctx, step) {
        const note = scale[Math.abs(step) % scale.length];
        tone(ctx, 'sine', note * 2, 0, 0.46, 0.2);
        tone(ctx, 'sine', note * 4.02, 0, 0.24, 0.08);
      },
      tired(ctx) {
        tone(ctx, 'sawtooth', 260, 110, 0.26, 0.08);
      },
      jam(ctx) {
        tone(ctx, 'square', 130, 95, 0.2, 0.11);
        tone(ctx, 'square', 98, 74, 0.24, 0.11, 0.15);
      },
      goal(ctx) {
        tone(ctx, 'triangle', 523.25, 0, 0.2, 0.18);
        tone(ctx, 'triangle', 659.25, 0, 0.2, 0.18, 0.08);
        tone(ctx, 'triangle', 783.99, 0, 0.36, 0.22, 0.16);
      },
      whoosh(ctx) {
        const t = ctx.currentTime;
        const source = ctx.createBufferSource();
        const filter = ctx.createBiquadFilter();
        const gain = ctx.createGain();
        source.buffer = noise;
        filter.type = 'bandpass';
        filter.Q.value = 1.4;
        filter.frequency.setValueAtTime(420, t);
        filter.frequency.exponentialRampToValueAtTime(1400, t + 0.16);
        gain.gain.setValueAtTime(0.0001, t);
        gain.gain.exponentialRampToValueAtTime(0.15, t + 0.03);
        gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.22);
        source.connect(filter);
        filter.connect(gain);
        gain.connect(master);
        source.start(t);
        source.stop(t + 0.24);
      },
    };

    const warned = new Set();
    const play = (name, step) => {
      const voice = voices[name];
      if (!voice) {
        if (!warned.has(name)) {
          warned.add(name);
          console.warn(`drop house: no sound named "${name}"`);
        }
        return;
      }
      // Without an earlier touch the browser would refuse the context, so the page stays silent until then.
      const ctx = isMuted() || !ac ? null : ensure();
      if (ctx) voice(ctx, step);
    };

    const unlock = () => ensure();
    el.addEventListener('pointerdown', unlock);

    const stop = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;
      for (const hit of newHits(frame)) play(hit.sfx, hit.pitch);
    });

    return () => {
      stop();
      el.removeEventListener('pointerdown', unlock);
      ac?.close().catch(() => {});
    };
  },
});
