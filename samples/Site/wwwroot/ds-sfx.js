import { attribute, effect, root } from 'datastar';

const scale = [261.63, 293.66, 329.63, 392.0, 440.0];

attribute({
  name: 'sfx',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    const isMuted = () => Boolean(root[options.mutedSignal]);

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

    const play = (name, step = 0) => {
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

    const unlock = () => {
      audio();
    };
    el.addEventListener('pointerdown', unlock);

    let lastHit = 0;
    const stop = effect(() => {
      const frame = root[options.source];
      if (!frame) return;
      void frame.rev;
      const hits = frame.hits || [];
      if (lastHit === 0 && hits.length > 0) {
        lastHit = hits[hits.length - 1].seq;
        return;
      }
      for (const h of hits) {
        if (h.seq <= lastHit) continue;
        lastHit = h.seq;
        play(h.sfx, h.pitch);
      }
    });

    return () => {
      stop();
      el.removeEventListener('pointerdown', unlock);
      ac?.close().catch(() => {});
    };
  },
});
