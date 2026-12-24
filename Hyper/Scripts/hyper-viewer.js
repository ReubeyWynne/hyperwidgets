import { action, attribute } from 'datastar';

const viewers = new WeakMap();
const get = (id) => viewers.get(document.getElementById(id));
action({ name: 'viewerFit', apply: (_, id) => get(id)?.fit() });
action({ name: 'viewerZoom', apply: (_, id, factor) => get(id)?.zoom(factor) });
action({ name: 'viewerFocus', apply: (_, id, target, scale) => get(id)?.focus(target, scale) });

action({ name: 'viewerFollow', apply: (_, id, target, scale) => get(id)?.follow(target, scale) });

attribute({
  name: 'hyper-viewer',
  apply({ el }) {
    const [min, max] = el.getAttribute('data-hyper-viewer').split(',').map(Number);
    const layer = el.firstElementChild;
    const pointers = new Map();
    const events = new AbortController();
    let x = 0,
      y = 0,
      scale = 1,
      viewWidth = el.clientWidth,
      viewHeight = el.clientHeight,
      frame = 0,
      timer = 0,
      active = false;
    const clamp = (n, low, high) => Math.max(low, Math.min(high, n));
    const on = (type, handler) =>
      el.addEventListener(type, handler, { signal: events.signal, passive: false });
    const emit = (type) =>
      el.dispatchEvent(
        Object.assign(new Event('viewer-' + type), {
          x: -x / scale,
          y: -y / scale,
          scale,
          width: viewWidth / scale,
          height: viewHeight / scale,
        }),
      );
    function finish() {
      if (pointers.size) return;
      if (active) emit('end');
      active = false;
      emit('settled');
    }
    const bound = (v, size) => (scale < 1 ? (size * (1 - scale)) / 2 : clamp(v, size * (1 - scale), 0));
    function paint() {
      frame = 0;
      x = bound(x, viewWidth);
      y = bound(y, viewHeight);
      layer.style.transform = `translate(${x}px,${y}px) scale(${scale})`;
      emit('change');
      clearTimeout(timer);
      if (!pointers.size) timer = setTimeout(finish, 140);
    }
    function update() {
      clearTimeout(timer);
      if (!active) emit('start');
      active = true;
      frame ||= requestAnimationFrame(paint);
    }
    let tracking = 0;
    function stop() {
      cancelAnimationFrame(tracking);
      tracking = 0;
    }
    function zoom(factor, cx = viewWidth / 2, cy = viewHeight / 2) {
      if (!Number.isFinite(factor) || factor <= 0) return;
      stop();
      const next = clamp(scale * factor, min, max);
      x = cx - ((cx - x) * next) / scale;
      y = cy - ((cy - y) * next) / scale;
      scale = next;
      update();
    }
    function fit() {
      stop();
      x = y = 0;
      scale = 1;
      update();
    }
    function follow(id, next) {
      stop();
      function track() {
        if (focus(id, next)) tracking = requestAnimationFrame(track);
      }
      track();
    }
    function focus(id, next) {
      const target = document.getElementById(id);
      if (!target || !layer.contains(target) || !Number.isFinite(next)) return;
      const box = target.getBoundingClientRect(),
        view = layer.getBoundingClientRect();
      if (!view.width || !view.height) return;
      const oldX = x,
        oldY = y,
        oldScale = scale;
      scale = clamp(next, min, max);
      x = bound(viewWidth * (0.5 - (scale * (box.left + box.width / 2 - view.left)) / view.width), viewWidth);
      y = bound(
        viewHeight * (0.5 - (scale * (box.top + box.height / 2 - view.top)) / view.height),
        viewHeight,
      );
      if (scale !== oldScale || Math.abs(oldX - x) > 0.1 || Math.abs(oldY - y) > 0.1) update();
      return true;
    }
    function gesture(rect) {
      const [a, b = a] = pointers.values();
      return [
        (a.clientX + b.clientX) / 2 - rect.left,
        (a.clientY + b.clientY) / 2 - rect.top,
        Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY),
      ];
    }
    on('pointerdown', (e) => {
      if (e.button !== 0 || pointers.size >= 2 || e.target.closest('a,button,input,select,textarea')) return;
      stop();
      el.setPointerCapture(e.pointerId);
      pointers.set(e.pointerId, e);
      update();
    });
    on('pointermove', (e) => {
      if (!pointers.has(e.pointerId)) return;
      const rect = el.getBoundingClientRect();
      const [ax, ay, before] = gesture(rect);
      pointers.set(e.pointerId, e);
      const [bx, by, after] = gesture(rect);
      x += bx - ax;
      y += by - ay;
      zoom(before && after ? after / before : 1, bx, by);
    });
    on('lostpointercapture', (e) => {
      if (pointers.delete(e.pointerId)) update();
    });
    on('wheel', (e) => {
      if (e.ctrlKey || e.metaKey || document.activeElement !== el) return;
      e.preventDefault();
      const rect = el.getBoundingClientRect();
      zoom(Math.exp(-Math.sign(e.deltaY) * 0.15), e.clientX - rect.left, e.clientY - rect.top);
    });
    on('keydown', (e) => {
      if (e.target !== el || e.altKey || e.ctrlKey || e.metaKey) return;
      switch (e.key) {
        case '+':
        case '=':
          zoom(1.25);
          break;
        case '-':
          zoom(0.8);
          break;
        case 'Home':
        case '0':
          fit();
          break;
        case 'ArrowLeft':
          x += 48;
          break;
        case 'ArrowRight':
          x -= 48;
          break;
        case 'ArrowUp':
          y += 48;
          break;
        case 'ArrowDown':
          y -= 48;
          break;
        default:
          return;
      }
      stop();
      e.preventDefault();
      update();
    });
    on('click', stop);
    viewers.set(el, {
      fit,
      zoom,
      follow,
      focus(id, next) {
        stop();
        focus(id, next);
      },
    });
    // Datastar runs this plugin again when the limits change. The layer keeps its inline transform across a
    // morph, so the camera carries over, and the new limits clamp it.
    const carried = /translate\(([-\d.e]+)px,\s*([-\d.e]+)px\)\s*scale\(([-\d.e]+)\)/.exec(
      layer.style.transform,
    );
    if (carried) {
      x = +carried[1];
      y = +carried[2];
      scale = clamp(+carried[3], min, max);
      frame ||= requestAnimationFrame(paint);
    }
    const observer = new ResizeObserver(() => {
      viewWidth = el.clientWidth;
      viewHeight = el.clientHeight;
      frame ||= requestAnimationFrame(paint);
    });
    observer.observe(el);
    return () => {
      stop();
      events.abort();
      observer.disconnect();
      cancelAnimationFrame(frame);
      clearTimeout(timer);
      viewers.delete(el);
    };
  },
});
