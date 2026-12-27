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
    const [low, high, drag, glide] = el.getAttribute('data-hyper-viewer').split(',');
    const min = Number(low),
      max = Number(high);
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
    // The layer is a compositor layer only while the camera moves. A permanent one keeps a texture at the
    // largest zoom it has seen, which a large scene can't afford on a phone.
    let calm = 0;
    // A jump to a place glides there. A drag, a pinch, the wheel and the keys move at once.
    function ease() {
      if (Number(glide) > 0 && !matchMedia('(prefers-reduced-motion: reduce)').matches)
        layer.style.transition = `transform ${Number(glide)}ms cubic-bezier(0.22, 1, 0.36, 1)`;
    }
    function finish() {
      if (pointers.size) return;
      calm = setTimeout(() => (layer.style.willChange = ''), 450 + Number(glide || 0));
      if (active) emit('end');
      active = false;
      rest();
      emit('settled');
    }
    const loops = () =>
      (layer.getAnimations?.({ subtree: true }) ?? []).filter(
        // Playing a finished animation would start it again.
        (a) => a.playState !== 'finished' && a.effect?.target?.classList.contains('hw-loop'),
      );
    // At rest: tell the stylesheet the zoom, for touch targets, and play the loops that can be seen.
    function rest() {
      layer.style.setProperty('--hw-viewer-scale', scale);
      const view = el.getBoundingClientRect();
      // A glide is still moving the camera. Its end calls this again.
      if (layer.getAnimations?.().some((a) => a.transitionProperty === 'transform')) return;
      for (const animation of loops()) {
        const box = animation.effect.target.getBoundingClientRect();
        const hidden =
          box.right < view.left ||
          box.left > view.right ||
          box.bottom < view.top ||
          box.top > view.bottom ||
          // A part of a drawing that is only a few pixels wide can't be seen to move, but still costs a repaint.
          (animation.effect.target.ownerSVGElement && Math.max(box.width, box.height) < 6);
        if (hidden) animation.pause();
        else animation.play();
      }
    }
    // A glide ends after the camera has settled.
    layer.addEventListener(
      'transitionend',
      (event) => {
        if (event.target === layer && event.propertyName === 'transform') rest();
      },
      { signal: events.signal },
    );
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
      clearTimeout(calm);
      layer.style.willChange = 'transform';
      if (!active) {
        // A loop inside a large drawing repaints it on every frame, which stutters a moving camera.
        for (const animation of loops()) animation.pause();
        emit('start');
      }
      active = true;
      frame ||= requestAnimationFrame(paint);
    }
    let tracking = 0;
    function stop() {
      cancelAnimationFrame(tracking);
      tracking = 0;
      layer.style.transition = '';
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
    // A press on a link or button stays a press until the finger moves, and then it pans.
    let pressed = null,
      dragged = false;
    on('pointerdown', (e) => {
      dragged = false;
      if (e.button !== 0 || pointers.size >= 2) return;
      if (e.target.closest('input,select,textarea')) return;
      if (e.target.closest('a,button')) {
        if (drag) pressed = e;
        return;
      }
      stop();
      el.setPointerCapture(e.pointerId);
      pointers.set(e.pointerId, e);
      update();
    });
    on('pointerup', () => (pressed = null));
    on('pointercancel', () => (pressed = null));
    el.addEventListener(
      'click',
      (e) => {
        if (!dragged) return;
        dragged = false;
        e.preventDefault();
        e.stopPropagation();
      },
      { signal: events.signal, capture: true },
    );
    on('pointermove', (e) => {
      if (
        pressed?.pointerId === e.pointerId &&
        Math.hypot(e.clientX - pressed.clientX, e.clientY - pressed.clientY) > 8
      ) {
        stop();
        el.setPointerCapture(e.pointerId);
        pointers.set(e.pointerId, pressed);
        pressed = null;
        dragged = true;
        update();
      }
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
        ease();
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
    rest();
    return () => {
      stop();
      events.abort();
      observer.disconnect();
      cancelAnimationFrame(frame);
      clearTimeout(timer);
      clearTimeout(calm);
      viewers.delete(el);
    };
  },
});
