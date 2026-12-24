(() => {
  let ctx = null;
  let lastSeq = 0;

  const house = () => document.getElementById('cw-house');
  const isMuted = () => {
    const el = house();
    return !el || el.classList.contains('cw-muted');
  };

  const audio = () => {
    if (isMuted()) return null;
    if (!ctx) {
      const Ctor = window.AudioContext || window.webkitAudioContext;
      if (!Ctor) return null;
      ctx = new Ctor();
    }
    if (ctx.state === 'suspended') ctx.resume().catch(() => {});
    return ctx;
  };

  const tone = (freq, endFreq, dur, gainPeak, type) => {
    const ac = audio();
    if (!ac) return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = type || 'triangle';
    osc.frequency.setValueAtTime(freq, now);
    if (endFreq && endFreq !== freq) osc.frequency.exponentialRampToValueAtTime(endFreq, now + dur);
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.exponentialRampToValueAtTime(gainPeak, now + 0.012);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + dur);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + dur + 0.02);
  };

  const noise = (dur, freq, q, gainPeak) => {
    const ac = audio();
    if (!ac) return;
    const len = Math.max(1, Math.floor(ac.sampleRate * dur));
    const buffer = ac.createBuffer(1, len, ac.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < len; i++) data[i] = Math.random() * 2 - 1;
    const src = ac.createBufferSource();
    src.buffer = buffer;
    const filter = ac.createBiquadFilter();
    filter.type = 'bandpass';
    filter.frequency.value = freq;
    filter.Q.value = q;
    const gain = ac.createGain();
    const now = ac.currentTime;
    gain.gain.setValueAtTime(gainPeak, now);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + dur);
    src.connect(filter);
    filter.connect(gain);
    gain.connect(ac.destination);
    src.start(now);
  };

  const playSfx = (name) => {
    switch (name) {
      case 'switch':
        tone(620, 260, 0.06, 0.09, 'square');
        break;
      case 'lever':
        tone(220, 120, 0.12, 0.1, 'sawtooth');
        break;
      case 'valve':
        tone(180, 240, 0.1, 0.08, 'triangle');
        noise(0.08, 1200, 2, 0.04);
        break;
      case 'breaker':
        tone(110, 42, 0.18, 0.16, 'sawtooth');
        noise(0.09, 500, 1.5, 0.08);
        break;
      case 'capsule':
        noise(0.28, 900, 1.2, 0.08);
        tone(340, 760, 0.22, 0.07, 'sine');
        break;
      case 'dome':
        tone(140, 195, 0.3, 0.08, 'triangle');
        break;
      case 'cat':
        tone(560, 820, 0.12, 0.07, 'sine');
        setTimeout(() => tone(780, 620, 0.14, 0.06, 'sine'), 90);
        break;
      case 'star':
        tone(880, 1320, 0.22, 0.06, 'sine');
        break;
      case 'step':
        tone(520, 460, 0.045, 0.06, 'triangle');
        break;
      case 'focus':
        tone(420, 520, 0.07, 0.04, 'sine');
        break;
    }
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
    if (token.startsWith('step:')) {
      const voices = token.slice(5).split(',');
      if (voices.includes('0')) tone(587.33, 587.33, 0.18, 0.045, 'sine');
      if (voices.includes('1')) noise(0.035, 2200, 5, 0.045);
      if (voices.includes('2')) tone(146.83, 142.0, 0.22, 0.055, 'triangle');
      return;
    }
    if (token === 'steam') {
      noise(0.55, 1800, 1.1, 0.1);
      tone(1040, 860, 0.48, 0.07, 'sine');
    } else if (token === 'arrive') {
      tone(220, 120, 0.14, 0.08, 'triangle');
      setTimeout(() => tone(660, 660, 0.28, 0.07, 'sine'), 80);
    } else if (token === 'breaker' || token === 'cat') {
      playSfx(token);
    }
  };

  document.addEventListener('pointerdown', (e) => {
    if (e.target.closest?.('#cw-house')) audio();
  });

  document.addEventListener('click', (e) => {
    if (!e.target.closest?.('#cw-house')) return;
    const target = e.target.closest('[data-cw-sfx]');
    if (target) playSfx(target.dataset.cwSfx);
  });

  const observer = new MutationObserver(() => {
    const node = document.getElementById('cw-audio-cue');
    if (node) playCue(node.getAttribute('data-cw-cue'));
  });
  observer.observe(document.documentElement, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ['data-cw-cue'],
  });

  // Glide the camera smoothly when jumping rooms via the rail/dock; cancel immediately on manual touch.
  let glideTimer = 0;
  const stopGlide = () => {
    clearTimeout(glideTimer);
    document.getElementById('cw-view')?.classList.remove('cw-glide');
  };
  const startGlide = () => {
    const view = document.getElementById('cw-view');
    if (!view) return;
    clearTimeout(glideTimer);
    view.classList.add('cw-glide');
    glideTimer = setTimeout(stopGlide, 420);
  };

  document.addEventListener('pointerdown', (e) => {
    if (e.target.closest?.('#cw-view')) stopGlide();
  });

  document.addEventListener('click', (e) => {
    if (e.target.closest?.('.cw-rail-tab')) startGlide();
  });

  // On portrait phones, silently open directly inside the glowing cutaway instead of a distant postage stamp.
  const frameMobileHouse = () => {
    if (!window.matchMedia('(max-width: 760px)').matches) return;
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

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', frameMobileHouse, { once: true });
  } else {
    frameMobileHouse();
  }
})();
