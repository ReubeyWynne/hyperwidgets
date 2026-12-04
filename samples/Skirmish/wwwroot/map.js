// The map's Datastar plugins. Hyper declares them in C# in Ui/ClientState.cs:
//   data-map-scroll='{"camera":"_camera","centreX":…,"centreY":…,"minZoom":…,"maxZoom":…}'
//   @focusOn("_camera", x, y)
//   @showDialog("find-town")
// The map is a native scroll container, so scrolling, trackpads and touch screens pan it with the browser's own
// momentum. This plugin adds what the browser doesn't: zoom, and dragging with a mouse.
import { action, attribute, effect, root } from 'datastar'

const maps = new Map()

attribute({
  name: 'map-scroll',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx()
    const cam = root[options.camera]
    const world = el.firstElementChild
    const clamp = z => Math.min(options.maxZoom, Math.max(options.minZoom, z))
    let applied = clamp(cam.zoom)

    // Sets the zoom and keeps the world point under (ax, ay), in the viewport's own pixels, where it was.
    const zoomAround = (zoom, ax, ay) => {
      zoom = clamp(zoom)
      const wx = (el.scrollLeft + ax) / applied, wy = (el.scrollTop + ay) / applied
      world.style.zoom = zoom
      applied = zoom
      el.scrollLeft = wx * zoom - ax
      el.scrollTop = wy * zoom - ay
      if (cam.zoom !== zoom) cam.zoom = zoom
    }
    const focus = (x, y, behavior = 'smooth') =>
      el.scrollTo({ left: x * applied - el.clientWidth / 2, top: y * applied - el.clientHeight / 2, behavior })

    world.style.zoom = applied
    focus(options.centreX, options.centreY, 'instant')
    maps.set(options.camera, { focus: (x, y) => focus(x, y) })

    // A zoom from elsewhere, such as the + and − buttons, keeps the middle of the view in place.
    const stop = effect(() => {
      const zoom = clamp(cam.zoom)
      if (zoom !== applied) zoomAround(zoom, el.clientWidth / 2, el.clientHeight / 2)
    })

    // Ctrl and the wheel, which is also what a trackpad pinch sends, zoom around the pointer. A plain wheel scrolls.
    const wheel = e => {
      if (!e.ctrlKey) return
      e.preventDefault()
      const box = el.getBoundingClientRect()
      zoomAround(applied * Math.exp(-e.deltaY * 0.002), e.clientX - box.left, e.clientY - box.top)
    }

    // A mouse drags the view. Touch and pen already scroll natively, except that two fingers pinch.
    const touches = new Map()
    let drag = null, moved = false, pinch = null
    const down = e => {
      moved = false
      if (e.pointerType === 'mouse') {
        if (e.button !== 0) return
        drag = { x: e.clientX, y: e.clientY }
        return
      }
      touches.set(e.pointerId, { x: e.clientX, y: e.clientY })
      if (touches.size === 2) {
        const [a, b] = [...touches.values()]
        pinch = { distance: Math.hypot(a.x - b.x, a.y - b.y), zoom: applied }
      }
    }
    const move = e => {
      if (drag) {
        const dx = e.clientX - drag.x, dy = e.clientY - drag.y
        if (!moved && Math.abs(dx) + Math.abs(dy) < 4) return
        if (!moved) { moved = true; el.setPointerCapture(e.pointerId); el.classList.add('dragging') }
        el.scrollLeft -= dx
        el.scrollTop -= dy
        drag = { x: e.clientX, y: e.clientY }
        return
      }
      if (!touches.has(e.pointerId)) return
      touches.set(e.pointerId, { x: e.clientX, y: e.clientY })
      if (pinch && touches.size === 2) {
        const [a, b] = [...touches.values()]
        const box = el.getBoundingClientRect()
        moved = true
        zoomAround(pinch.zoom * Math.hypot(a.x - b.x, a.y - b.y) / pinch.distance, (a.x + b.x) / 2 - box.left, (a.y + b.y) / 2 - box.top)
      }
    }
    const up = e => {
      drag = null
      touches.delete(e.pointerId)
      if (touches.size < 2) pinch = null
      el.classList.remove('dragging')
    }
    // A press that became a drag or a pinch doesn't also click the town under it.
    const click = e => {
      if (!moved) return
      e.stopPropagation()
      e.preventDefault()
      moved = false
    }

    el.addEventListener('wheel', wheel, { passive: false })
    el.addEventListener('pointerdown', down)
    el.addEventListener('pointermove', move)
    el.addEventListener('pointerup', up)
    el.addEventListener('pointercancel', up)
    el.addEventListener('click', click, true)

    return () => {
      stop()
      maps.delete(options.camera)
      el.removeEventListener('wheel', wheel)
      el.removeEventListener('pointerdown', down)
      el.removeEventListener('pointermove', move)
      el.removeEventListener('pointerup', up)
      el.removeEventListener('pointercancel', up)
      el.removeEventListener('click', click, true)
    }
  },
})

action({
  name: 'focusOn',
  apply(_ctx, camera, x, y) {
    maps.get(camera)?.focus(x, y)
  },
})

action({
  name: 'showDialog',
  apply(_ctx, id) {
    const dialog = document.getElementById(id)
    if (dialog instanceof HTMLDialogElement && !dialog.open) dialog.showModal()
  },
})
