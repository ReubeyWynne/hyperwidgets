import { attribute, root } from 'datastar';

const DRAG_START_DISTANCE = 3;
const KEY_STEP = 6;
const KEY_STEP_LARGE = 24;
const KEY_TURN = 15;
const FOCUS_WAIT_MS = 1500;

attribute({
  name: 'svg-drag',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    let drag = null;
    let pendingFocus = null;

    const clamp = (x, y) => ({
      x: Math.max(options.minX, Math.min(options.maxX, x)),
      y: Math.max(options.minY, Math.min(options.maxY, y)),
    });

    const svgPoint = (svg, clientX, clientY) => {
      const point = svg.createSVGPoint();
      point.x = clientX;
      point.y = clientY;
      const matrix = svg.getScreenCTM();
      return matrix ? point.matrixTransform(matrix.inverse()) : { x: 0, y: 0 };
    };

    // The part's own transform is the one place that holds where it is, so the plugin asks the drawing for it.
    const poseOf = (part) => {
      const matrix = part.transform.baseVal.consolidate()?.matrix;
      if (!matrix)
        return { x: (options.minX + options.maxX) / 2, y: (options.minY + options.maxY) / 2, a: 0 };
      return { x: matrix.e, y: matrix.f, a: (Math.atan2(matrix.b, matrix.a) * 180) / Math.PI };
    };

    const draw = (part, pose) =>
      part.setAttribute(
        'transform',
        `translate(${pose.x.toFixed(1)} ${pose.y.toFixed(1)}) rotate(${pose.a.toFixed(1)})`,
      );

    const select = (part) =>
      el.dispatchEvent(
        Object.assign(new Event(options.selectEvent), {
          floorId: Number(part.dataset.dhFloor),
          partId: Number(part.dataset.dhPart),
        }),
      );

    const send = (part, pose, commit) => {
      const payload = root[options.drag];
      if (!payload) return;
      payload.floorId = Number(part.dataset.dhFloor);
      payload.partId = Number(part.dataset.dhPart);
      payload.x = Math.round(pose.x);
      payload.y = Math.round(pose.y);
      payload.angle = Math.round(pose.a);
      payload.commit = commit;
      el.dispatchEvent(new Event(options.moveEvent));
    };

    const findPart = (floorId, partId) =>
      el.querySelector(`${options.targetSelector}[data-dh-floor="${floorId}"][data-dh-part="${partId}"]`);

    const onDown = (event) => {
      if (drag || !event.isPrimary) return;
      const part = event.target.closest?.(options.targetSelector);
      const svg = part?.closest('svg');
      if (!part || !svg || !el.contains(part)) return;
      const pose = poseOf(part);
      const point = svgPoint(svg, event.clientX, event.clientY);
      select(part);
      part.setAttribute('data-dragging', '1');
      drag = {
        pointerId: event.pointerId,
        floorId: part.dataset.dhFloor,
        partId: part.dataset.dhPart,
        part,
        svg,
        turning: Boolean(event.target.closest(options.rotateHandleSelector)),
        start: point,
        origin: pose,
        pose,
        lastSent: 0,
        moved: false,
      };
      part.setPointerCapture?.(event.pointerId);
      event.preventDefault();
    };

    // A patch can replace the part while it is held. The drag then carries on with the new element.
    const rebind = () => {
      if (drag.part.isConnected) return true;
      const part = findPart(drag.floorId, drag.partId);
      if (!part) return false;
      drag.part = part;
      drag.svg = part.closest('svg');
      part.setAttribute('data-dragging', '1');
      return true;
    };

    const onMove = (event) => {
      if (!drag || event.pointerId !== drag.pointerId) return;
      if (!rebind()) {
        drag = null;
        return;
      }
      const point = svgPoint(drag.svg, event.clientX, event.clientY);
      if (drag.turning) {
        drag.pose = {
          ...drag.pose,
          a: (Math.atan2(point.y - drag.origin.y, point.x - drag.origin.x) * 180) / Math.PI,
        };
        drag.moved = true;
      } else {
        const dx = point.x - drag.start.x;
        const dy = point.y - drag.start.y;
        if (Math.hypot(dx, dy) > DRAG_START_DISTANCE) drag.moved = true;
        drag.pose = { ...drag.pose, ...clamp(drag.origin.x + dx, drag.origin.y + dy) };
      }
      draw(drag.part, drag.pose);
      const now = performance.now();
      if (drag.moved && now - drag.lastSent > options.throttleMs) {
        drag.lastSent = now;
        send(drag.part, drag.pose, false);
      }
    };

    const finish = (event) => {
      if (!drag || event.pointerId !== drag.pointerId) return;
      const done = drag;
      drag = null;
      rebindTo(done);
      done.part.removeAttribute('data-dragging');
      if (done.moved) send(done.part, done.pose, true);
    };

    const rebindTo = (done) => {
      if (done.part.isConnected) return;
      const part = findPart(done.floorId, done.partId);
      if (part) done.part = part;
    };

    // Arrow keys move a focused part and R turns it, so a part works without a pointer.
    const onKey = (event) => {
      const part = event.target.closest?.(options.targetSelector);
      if (!part || !el.contains(part) || event.altKey || event.ctrlKey || event.metaKey) return;
      const step = event.shiftKey ? KEY_STEP_LARGE : KEY_STEP;
      const pose = poseOf(part);
      const moves = {
        ArrowLeft: [-step, 0, 0],
        ArrowRight: [step, 0, 0],
        ArrowUp: [0, -step, 0],
        ArrowDown: [0, step, 0],
        r: [0, 0, KEY_TURN],
        R: [0, 0, -KEY_TURN],
      };
      const move = moves[event.key];
      if (!move) return;
      event.preventDefault();
      const next = { ...pose, ...clamp(pose.x + move[0], pose.y + move[1]), a: pose.a + move[2] };
      select(part);
      draw(part, next);
      // The committed change replaces the floor, so the focus moves to the new element afterwards.
      const wanted = { floorId: part.dataset.dhFloor, partId: part.dataset.dhPart };
      pendingFocus = wanted;
      setTimeout(() => {
        if (pendingFocus === wanted) pendingFocus = null;
      }, FOCUS_WAIT_MS);
      send(part, next, true);
    };

    const refocus = new MutationObserver(() => {
      if (!pendingFocus) return;
      const part = findPart(pendingFocus.floorId, pendingFocus.partId);
      if (!part) return;
      pendingFocus = null;
      part.focus({ preventScroll: true });
    });
    refocus.observe(el, { childList: true, subtree: true });

    el.addEventListener('pointerdown', onDown);
    el.addEventListener('keydown', onKey);
    document.addEventListener('pointermove', onMove);
    document.addEventListener('pointerup', finish);
    document.addEventListener('pointercancel', finish);

    return () => {
      drag?.part.removeAttribute('data-dragging');
      drag = null;
      refocus.disconnect();
      el.removeEventListener('pointerdown', onDown);
      el.removeEventListener('keydown', onKey);
      document.removeEventListener('pointermove', onMove);
      document.removeEventListener('pointerup', finish);
      document.removeEventListener('pointercancel', finish);
    };
  },
});
