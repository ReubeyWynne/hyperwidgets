// hyperTransport(id, onStep) follows the clock that Clocked() writes onto the element with that id. It calls
// onStep(step, delaySeconds) shortly before each step, so that audio can be scheduled exactly. It returns a function
// that stops it.
(() => {
  let offset = 0;
  let synced;
  // The server's clock minus this one, taken from the quickest of three requests.
  const sync = () =>
    (synced ??= (async () => {
      let best = Infinity;
      for (let i = 0; i < 3; i++) {
        const sent = Date.now();
        const response = await fetch(__URL__, { cache: 'no-store' });
        const server = response.ok ? Number(await response.text()) : NaN;
        const received = Date.now();
        if (Number.isFinite(server) && received - sent < best) {
          best = received - sent;
          offset = server - (sent + received) / 2;
        }
      }
    })().catch(() => {}));

  window.hyperTransport = (id, onStep, { lead = 120 } = {}) => {
    let last;
    sync();
    const timer = setInterval(() => {
      const value = document.getElementById(id)?.dataset.hwTransport;
      if (!value) return;
      const [step, length, anchor, paused] = value.split(',');
      if (paused !== '') {
        last = undefined;
        return;
      }
      const now = Date.now() + offset;
      const count = Math.floor((now + lead - anchor) / step);
      if (count === last) return;
      last = count;
      const delay = (Number(anchor) + count * step - now) / 1000;
      // A step that is already well past, after a sleeping tab wakes, is left out.
      if (delay > -0.05) onStep(((count % length) + Number(length)) % length, Math.max(0, delay));
    }, 25);
    return () => clearInterval(timer);
  };
})();
