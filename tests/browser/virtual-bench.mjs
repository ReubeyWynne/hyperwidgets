import { chromium } from 'playwright-core';

// Measures the lazy column (/lazy) against the virtual list experiment (/virtual) over the same traversal: the first
// 2,000 rows downwards at two rows a frame, then back up. Prints one line for each run. Start a fresh demo first.
// RUNS=3 sets the number of runs for each list, ROWS=2000 the distance, and DELAY=40 adds server latency to each request,
// in milliseconds, and STEP=96 the pixels scrolled each frame. The lazy list has 100,000 rows and the virtual list 10,000, so ROWS can go up to 9,000.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const runs = Number(process.env.RUNS ?? 3);
const delay = Number(process.env.DELAY ?? 0);
const ROWS = Number(process.env.ROWS ?? 2000), ROW = 48, STEP = Number(process.env.STEP ?? 96);
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });

async function run(kind) {
  const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
  await p.goto(kind === 'lazy' ? `${base}/lazy?delay=${delay}` : `${base}/virtual?delay=${delay}`);
  await p.waitForSelector('[id^=number-]');
  await p.waitForTimeout(500);
  const result = await p.evaluate(async ({ kind, ROWS, ROW, STEP }) => {
    performance.setResourceTimingBufferSize(100000);
    let scroller;
    if (kind === 'virtual') scroller = document.getElementById('vscroll');
    else {
      scroller = document.getElementById('numbers').parentElement;
      while (scroller && !(scroller.scrollHeight > scroller.clientHeight + 1 && /auto|scroll/.test(getComputedStyle(scroller).overflowY))) scroller = scroller.parentElement;
    }
    const box = () => scroller.getBoundingClientRect();
    const rowCount = () => document.querySelectorAll('[id^=number-]').length;
    const frame = () => new Promise(r => requestAnimationFrame(r));
    const m = { frames: [], blank: 0, shifts: 0, stalls: 0, peakRows: 0, peakNodes: 0 };
    let previous = null, last = performance.now();
    const sample = n => {
      const now = performance.now();
      m.frames.push(now - last); last = now;
      const bx = box();
      const centre = document.elementFromPoint(bx.left + bx.width / 2, bx.top + bx.height / 2)?.closest('[id^=number-]');
      if (!centre) { m.blank++; previous = null; }
      else {
        const top = centre.getBoundingClientRect().top;
        if (previous && previous.id === centre.id && Math.abs((top - previous.top) + (scroller.scrollTop - previous.st)) > 1) m.shifts++;
        previous = { id: centre.id, top, st: scroller.scrollTop };
      }
      if (n % 25 === 0) { m.peakRows = Math.max(m.peakRows, rowCount()); m.peakNodes = Math.max(m.peakNodes, document.getElementsByTagName('*').length); }
    };
    const started = performance.now();
    let n = 0;
    const end = ROWS * ROW;
    // Down.
    while (scroller.scrollTop < end - scroller.clientHeight) {
      await frame();
      const before = scroller.scrollTop;
      scroller.scrollTop = Math.min(before + STEP, end - scroller.clientHeight);
      if (scroller.scrollTop === before) m.stalls++;
      sample(n++);
      if (n > 40000) break;
    }
    // Up.
    while (scroller.scrollTop > 0) {
      await frame();
      scroller.scrollTop = Math.max(0, scroller.scrollTop - STEP);
      sample(n++);
    }
    await frame(); await new Promise(r => setTimeout(r, 300));
    m.peakRows = Math.max(m.peakRows, rowCount()); m.peakNodes = Math.max(m.peakNodes, document.getElementsByTagName('*').length);
    m.endRows = rowCount(); m.endNodes = document.getElementsByTagName('*').length;
    m.ms = performance.now() - started;
    const requests = performance.getEntriesByType('resource').filter(e => e.name.includes('/lazy/more') || e.name.includes('/virtual/range'));
    m.requests = requests.length;
    m.bytes = requests.reduce((s, e) => s + e.decodedBodySize, 0);
    const sorted = [...m.frames].sort((a, c) => a - c);
    m.mean = m.frames.reduce((s, x) => s + x, 0) / m.frames.length;
    m.p95 = sorted[Math.floor(sorted.length * 0.95)];
    m.max = sorted.at(-1);
    m.slow = m.frames.filter(x => x > 33).length;
    m.frameCount = m.frames.length;
    delete m.frames;
    return m;
  }, { kind, ROWS, ROW, STEP });
  // A jump to a distant row, for the virtual list only: the time until the view is covered.
  if (kind === 'virtual') {
    result.jumpMs = await p.evaluate(async () => {
      const s = document.getElementById('vscroll');
      const t0 = performance.now();
      s.scrollTo({ top: 7000 * 48, behavior: 'instant' });
      while (!document.getElementById('number-7000')) { await new Promise(r => requestAnimationFrame(r)); if (performance.now() - t0 > 5000) return -1; }
      return performance.now() - t0;
    });
  }
  await p.close();
  return result;
}

const f = (x, d = 1) => x.toFixed(d);
console.log(`traversal: ${ROWS} rows down and back up at ${STEP / ROW} rows a frame, server delay ${delay} ms, ${runs} runs`);
console.log('list     rows(end) nodes(end) nodes(peak) frames  mean ms  p95 ms  max ms  >33ms  blank  shifts  stalls  requests  KB     total s' + '  jump ms');
for (const kind of ['lazy', 'virtual']) {
  for (let i = 0; i < runs; i++) {
    const m = await run(kind);
    console.log([kind.padEnd(8), String(m.endRows).padStart(9), String(m.endNodes).padStart(10), String(m.peakNodes).padStart(11), String(m.frameCount).padStart(6),
      f(m.mean).padStart(8), f(m.p95).padStart(7), f(m.max).padStart(7), String(m.slow).padStart(6), String(m.blank).padStart(6), String(m.shifts).padStart(7),
      String(m.stalls).padStart(7), String(m.requests).padStart(9), f(m.bytes / 1024).padStart(6), f(m.ms / 1000).padStart(8), m.jumpMs === undefined ? '' : f(m.jumpMs).padStart(8)].join(' '));
  }
}
await b.close();
