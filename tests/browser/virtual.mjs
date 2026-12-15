import { chromium } from 'playwright-core';

// Checks the virtual list experiment (#95) on the demo's /virtual page: a bounded number of mounted rows, jumps, one batch
// at a time, stale responses and focus. tests/browser/virtual-bench.mjs measures it against the lazy column.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const out = [];
const check = (n, ok, d = '') => out.push(`${ok ? 'PASS' : 'FAIL'} ${n} ${d}`);
const ROW = 48, MAX_MOUNTED = 150;

async function open(delay = 0) {
  const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
  p.errors = [];
  p.requests = [];
  p.on('pageerror', e => p.errors.push(String(e)));
  p.on('request', r => { if (r.url().includes('/virtual/range')) p.requests.push(new URL(r.url()).searchParams.get('first')); });
  await p.goto(`${base}/virtual?delay=${delay}`);
  await p.waitForSelector('#vwin');
  await p.waitForTimeout(400);
  return p;
}
const scrollTo = (p, top) => p.evaluate(t => document.getElementById('vscroll').scrollTo({ top: t, behavior: 'instant' }), top);
const state = p => p.evaluate(() => {
  const w = document.getElementById('vwin'), s = document.getElementById('vscroll');
  const rows = [...document.querySelectorAll('[id^=number-]')].map(e => Number(e.id.slice(7)));
  return { first: Number(w.dataset.vfirst), count: Number(w.dataset.vcount), rows, top: s.scrollTop, height: s.scrollHeight };
});
// True when every pixel row of the viewport has a mounted row behind it.
const covered = p => p.evaluate(() => {
  const s = document.getElementById('vscroll'), box = s.getBoundingClientRect();
  const rows = [...document.querySelectorAll('[id^=number-]')].map(e => e.getBoundingClientRect());
  return rows.length > 0 && Math.min(...rows.map(r => r.top)) <= box.top + 1 && Math.max(...rows.map(r => r.bottom)) >= box.bottom - 1;
});

{
  const p = await open();
  const s = await state(p);
  check('the first render mounts one window of rows', s.rows.length === 50 && s.first === 0, `${s.rows.length} rows`);
  check('the spacers give the list its full height', s.height === 10_000 * ROW, `height=${s.height}`);
  check('no request goes out before the user scrolls', p.requests.length === 0);

  // One batch at a time: scroll by a window's worth of pixels repeatedly.
  let worst = 0, lost = 0;
  for (let i = 1; i <= 40; i++) {
    const before = (await state(p)).top;
    await scrollTo(p, before + 480);
    await p.waitForTimeout(120);
    const now = await state(p);
    worst = Math.max(worst, now.rows.length);
    if (Math.abs(now.top - (before + 480)) > 1) lost++;
  }
  const down = await state(p);
  check('scrolling down one batch at a time keeps the mounted rows bounded', worst <= MAX_MOUNTED, `most mounted=${worst}`);
  check('a response never moves the scroll position', lost === 0, `moved ${lost} times`);
  check('the view stays covered after scrolling down', await covered(p));
  check('the mounted rows stay in order without repeats', down.rows.every((n, i) => i === 0 || n === down.rows[i - 1] + 1));
  for (let i = 0; i < 40; i++) { await scrollTo(p, (await state(p)).top - 480); await p.waitForTimeout(120); }
  check('scrolling back up mounts the earlier rows', (await state(p)).rows.includes(0) && await covered(p));
  check('the page has no errors', p.errors.length === 0, p.errors.join(' | '));
  await p.close();
}

{
  const p = await open();
  await scrollTo(p, 6250 * ROW);
  await p.waitForTimeout(600);
  let s = await state(p);
  check('a jump to a distant row mounts it', s.rows.includes(6250) && s.rows.length <= MAX_MOUNTED && await covered(p), `${s.rows.length} rows, first=${s.first}`);
  check('a jump costs one request', p.requests.length === 1, JSON.stringify(p.requests));
  await scrollTo(p, 9_999 * ROW);
  await p.waitForTimeout(600);
  s = await state(p);
  check('a jump to the end mounts the last row', s.rows.includes(9_999) && await covered(p), `last=${s.rows.at(-1)}`);
  await scrollTo(p, 0);
  await p.waitForTimeout(600);
  s = await state(p);
  check('a jump back to the start mounts the first row', s.rows.includes(0) && s.rows.length <= MAX_MOUNTED && await covered(p));
  await p.close();
}

// Stale responses: the first range answers slowly, and a second jump follows before it arrives.
{
  const p = await open(500);
  await scrollTo(p, 2000 * ROW);
  await p.waitForTimeout(150);
  await scrollTo(p, 8000 * ROW);
  await p.waitForTimeout(1500);
  const s = await state(p);
  check('the older range never replaces the newer one', s.rows.includes(8000) && !s.rows.includes(2000) && await covered(p), `first=${s.first}`);
  await p.close();
}

// Focus: a focused row that stays in range stays focused, and one that leaves the range is unmounted.
{
  const p = await open();
  await p.locator('#star-10').focus();
  await scrollTo(p, 6 * ROW);
  await p.waitForTimeout(400);
  check('a focused row in the new range keeps focus', (await p.evaluate(() => document.activeElement?.id)) === 'star-10');
  await scrollTo(p, 3000 * ROW);
  await p.waitForTimeout(600);
  const gone = await p.evaluate(() => ({ active: document.activeElement?.tagName, has: !!document.getElementById('star-10') }));
  check('a focused row that leaves the range is unmounted and focus returns to the page', !gone.has && gone.active === 'BODY', JSON.stringify(gone));
  await p.close();
}

await b.close();
console.log(out.join('\n'));
process.exit(out.some(l => l.startsWith('FAIL')) ? 1 : 0);
