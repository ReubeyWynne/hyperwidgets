import { attribute, root } from 'datastar';

attribute({
  name: 'svg-drag',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx();
    let drag = null;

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
      el.dispatchEvent(new Event(options.moveEvent));
    };

    const onDown = (e) => {
      const target = e.target.closest?.(options.targetSelector);
      if (!target || !el.contains(target)) return;
      const svg = target.closest('svg');
      if (!svg) return;
      const tr = target.getAttribute('transform') || '';
      const mT = tr.match(/translate\(\s*([-\d.]+)[\s,]+([-\d.]+)/);
      const mR = tr.match(/rotate\(\s*([-\d.]+)/);
      const x = mT ? +mT[1] : (options.minX + options.maxX) * 0.5;
      const y = mT ? +mT[2] : (options.minY + options.maxY) * 0.5;
      const a = mR ? +mR[1] : 0;
      const pt = svgPt(svg, e.clientX, e.clientY);
      const fid = Number(target.dataset.dhFloor || 0);
      const pid = Number(target.dataset.dhPart || 0);
      el.dispatchEvent(Object.assign(new Event(options.selectEvent), { floorId: fid, partId: pid }));
      target.setAttribute('data-dragging', '1');
      drag = {
        fid,
        pid,
        rot: Boolean(e.target.closest(options.rotateHandleSelector)),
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
        drag.x = Math.max(options.minX, Math.min(options.maxX, drag.bx + dx));
        drag.y = Math.max(options.minY, Math.min(options.maxY, drag.by + dy));
      }
      drag.target.setAttribute(
        'transform',
        `translate(${drag.x.toFixed(1)} ${drag.y.toFixed(1)}) rotate(${drag.a.toFixed(1)})`,
      );
      const now = performance.now();
      if (drag.moved && now - drag.last > options.throttleMs) {
        drag.last = now;
        emitMove(drag, false);
      }
    };

    const onUp = () => {
      if (!drag) return;
      const d = drag;
      drag = null;
      d.target.removeAttribute('data-dragging');
      if (d.moved) emitMove(d, true);
    };

    el.addEventListener('pointerdown', onDown);
    document.addEventListener('pointermove', onMove);
    document.addEventListener('pointerup', onUp);
    document.addEventListener('pointercancel', onUp);

    return () => {
      if (drag) {
        drag.target.removeAttribute('data-dragging');
        drag = null;
      }
      el.removeEventListener('pointerdown', onDown);
      document.removeEventListener('pointermove', onMove);
      document.removeEventListener('pointerup', onUp);
      document.removeEventListener('pointercancel', onUp);
    };
  },
});
