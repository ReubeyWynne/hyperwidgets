// The pan-zoom attribute plugin. Hyper declares it in C# as Plugins.PanZoom, which writes
// data-pan-zoom='{"camera":"_camera","centreX":…,"centreY":…,"minZoom":…,"maxZoom":…}'.
import { attribute, effect, root } from 'datastar'

attribute({
  name: 'pan-zoom',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const options = rx()
    const cam = root[options.camera]
    const world = el.firstElementChild
    let drag = null

    // Centre the camera on the player's town when the map first appears.
    cam.x = el.clientWidth / 2 - options.centreX * cam.zoom
    cam.y = el.clientHeight / 2 - options.centreY * cam.zoom

    const down = e => {
      drag = { x: e.clientX, y: e.clientY }
      cam.moved = false
    }
    const move = e => {
      if (!drag) return
      const dx = e.clientX - drag.x, dy = e.clientY - drag.y
      if (Math.abs(dx) + Math.abs(dy) > 4) cam.moved = true
      cam.x += dx
      cam.y += dy
      drag = { x: e.clientX, y: e.clientY }
    }
    const up = () => { drag = null }
    const wheel = e => {
      e.preventDefault()
      const zoom = Math.min(options.maxZoom, Math.max(options.minZoom, cam.zoom * (e.deltaY < 0 ? 1.15 : 0.87)))
      const k = zoom / cam.zoom
      const box = el.getBoundingClientRect()
      const mx = e.clientX - box.left, my = e.clientY - box.top
      cam.x = mx - (mx - cam.x) * k
      cam.y = my - (my - cam.y) * k
      cam.zoom = zoom
    }

    el.addEventListener('pointerdown', down)
    el.addEventListener('pointermove', move)
    window.addEventListener('pointerup', up)
    el.addEventListener('wheel', wheel, { passive: false })
    const stop = effect(() => {
      world.style.transform = `translate(${cam.x}px, ${cam.y}px) scale(${cam.zoom})`
    })

    return () => {
      stop()
      el.removeEventListener('pointerdown', down)
      el.removeEventListener('pointermove', move)
      window.removeEventListener('pointerup', up)
      el.removeEventListener('wheel', wheel)
    }
  },
})
