// The virtual list's Datastar plugin, for the #95 experiment. Hyper declares it in C# in Pages/VirtualPage.cs:
//   data-virtual-window='{"rowHeight":48,"overscan":20,"total":10000}'
// The element holds a top spacer, the mounted rows and a bottom spacer, and carries data-vfirst and data-vcount for
// the range that it holds. The browser keeps the scroll geometry: this plugin reads the scroll position, works out
// which rows the view needs, and dispatches an hw-range event when the mounted rows stop covering them. The page
// turns that event into a Datastar request, and Datastar cancels an older request from the same element.
import { attribute } from 'datastar'

const scrollParent = el => {
  for (let p = el.parentElement; p; p = p.parentElement)
    if (/auto|scroll/.test(getComputedStyle(p).overflowY) && p.scrollHeight > p.clientHeight) return p
  return document.scrollingElement
}

attribute({
  name: 'virtual-window',
  requirement: { key: 'denied', value: 'must' },
  returnsValue: true,
  apply({ el, rx }) {
    const { rowHeight, overscan, total } = rx()
    const delay = new URLSearchParams(location.search).get('delay') ?? '0'
    const scroller = scrollParent(el)
    let frame = 0
    let asked = null

    const mounted = () => ({ first: Number(el.dataset.vfirst), count: Number(el.dataset.vcount) })

    // Rows that the view shows now, from the scroll position alone.
    const needed = () => {
      const top = scroller.scrollTop - (el.getBoundingClientRect().top - scroller.getBoundingClientRect().top + scroller.scrollTop)
      const first = Math.max(0, Math.floor(top / rowHeight))
      const last = Math.min(total - 1, Math.ceil((top + scroller.clientHeight) / rowHeight))
      return { first, last }
    }

    const check = () => {
      frame = 0
      const m = mounted()
      const n = needed()
      // Ask when the view comes within half the overscan of an edge of the mounted rows, unless the edge is the list's own.
      const margin = Math.floor(overscan / 2)
      const lowOk = m.first === 0 || n.first - m.first >= margin
      const highOk = m.first + m.count >= total || m.first + m.count - 1 - n.last >= margin
      if (lowOk && highOk) { asked = null; return }
      const count = n.last - n.first + 1 + 2 * overscan
      const first = Math.max(0, Math.min(total - count, n.first - overscan))
      if (asked && asked.first === first && asked.count === count) return
      asked = { first, count }
      el.dispatchEvent(new CustomEvent('hw-range', { detail: { query: `first=${first}&count=${count}&delay=${delay}` } }))
    }
    const schedule = () => { if (!frame) frame = requestAnimationFrame(check) }

    scroller.addEventListener('scroll', schedule, { passive: true })
    // A response changes the range, and the view may have moved on while it was in flight.
    const observer = new MutationObserver(() => { asked = null; schedule() })
    observer.observe(el, { attributes: true, attributeFilter: ['data-vfirst', 'data-vcount'] })
    schedule()

    return () => {
      scroller.removeEventListener('scroll', schedule)
      observer.disconnect()
      cancelAnimationFrame(frame)
    }
  },
})
