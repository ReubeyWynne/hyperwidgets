import { chromium } from 'playwright-core';

// Checks WidgetModifiers.OnIntersect on the demo's /intersect-lab page, whose targets sit in the scrolling body of the AppShell.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const out = [];
const check = (n, ok, d = '') => out.push(`${ok ? 'PASS' : 'FAIL'} ${n} ${d}`);

const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 700 } });
const errs = [];
p.on('pageerror', e => errs.push(String(e)));
const posts = [];
p.on('request', r => { if (r.method() === 'POST' && r.url().includes('/intersect-lab/next/')) posts.push(new URL(r.url()).pathname); });
await p.goto(base + '/intersect-lab');
await p.waitForSelector('#half-target');
await p.waitForTimeout(500);

// The nearest ancestor that scrolls is the AppShell body, not the window.
await p.evaluate(() => {
  let el = document.getElementById('enter-target').parentElement;
  while (el && !(el.scrollHeight > el.clientHeight + 1 && /auto|scroll/.test(getComputedStyle(el).overflowY))) el = el.parentElement;
  window.__scroller = el;
});
const hasScroller = await p.evaluate(() => !!window.__scroller && window.__scroller !== document.scrollingElement);
check('the targets sit in a scrolling element inside the page', hasScroller);

// Scrolls so that the target's top sits at the given offset from the scroller's top, then waits for the observer.
const place = async (id, offset = 100) => {
  await p.evaluate(([id, offset]) => {
    const s = window.__scroller, t = document.getElementById(id);
    s.scrollTo({ top: s.scrollTop + t.getBoundingClientRect().top - s.getBoundingClientRect().top - offset, behavior: 'instant' });
  }, [id, offset]);
  await p.waitForTimeout(250);
};
const count = async name => Number(await p.locator(`#${name}-count`).textContent());
const top = () => p.evaluate(() => window.__scroller.scrollTo({ top: 0, behavior: 'instant' }));
const away = async () => { await top(); await p.waitForTimeout(250); };

// Entry
check('an entry action does not run before the target is visible', (await count('enter')) === 0);
await place('enter-target');
check('an entry action runs when the target first becomes visible', (await count('enter')) === 1, `count=${await count('enter')}`);
await away(); await place('enter-target');
check('an entry action runs again on each later entry', (await count('enter')) === 2, `count=${await count('enter')}`);
await away();

// Once
await place('once-target'); await away(); await place('once-target');
check('a once action runs a single time', (await count('once')) === 1, `count=${await count('once')}`);
await away();

// Thresholds: 300 px tall, so a 100 px strip is a third of it.
await p.evaluate(() => {
  const s = window.__scroller, t = document.getElementById('half-target');
  s.scrollTo({ top: s.scrollTop + t.getBoundingClientRect().top - (s.getBoundingClientRect().bottom - 100), behavior: 'instant' });
});
await p.waitForTimeout(250);
check('a 50% threshold does not run for a third of the target', (await count('half')) === 0, `count=${await count('half')}`);
await place('half-target');
check('a 50% threshold runs once most of the target shows', (await count('half')) === 1, `count=${await count('half')}`);
await away();
await p.evaluate(() => {
  const s = window.__scroller, t = document.getElementById('full-target');
  s.scrollTo({ top: s.scrollTop + t.getBoundingClientRect().top - (s.getBoundingClientRect().bottom - 299), behavior: 'instant' });
});
await p.waitForTimeout(250);
check('a 100% threshold does not run while one pixel is hidden', (await count('full')) === 0, `count=${await count('full')}`);
await place('full-target');
check('a 100% threshold runs when the whole target shows', (await count('full')) === 1, `count=${await count('full')}`);
await away();

// Exit: the browser also reports a target that starts outside the viewport, and Datastar counts that as a leave, so
// the test compares against the count before it scrolls to the target.
const initialExit = await count('exit');
await place('exit-target');
check('an exit action does not run when the target enters', (await count('exit')) === initialExit, `before=${initialExit} after=${await count('exit')}`);
await away();
check('an exit action runs when the target leaves', (await count('exit')) === initialExit + 1, `before=${initialExit} after=${await count('exit')}`);

// Replacement with a new keyed element: each sentinel loads one row, and the sentinel under the new key loads the next
// only while it stays visible.
await place('lab-next-0', 500);
await p.waitForTimeout(800);
const state = await p.evaluate(() => ({
  rows: [...document.querySelectorAll('[id^=lab-row-]')].map(e => e.id),
  sentinels: [...document.querySelectorAll('[id^=lab-next-]')].map(e => e.id),
}));
check('the sentinel loads a row and is replaced by exactly one new sentinel', state.rows.length >= 1 && state.sentinels.length === 1 && state.sentinels[0] === `lab-next-${state.rows.length}`, JSON.stringify(state));
check('each sentinel key sends one request', new Set(posts).size === posts.length && posts.length === state.rows.length, JSON.stringify(posts));
const before = posts.length;
await p.waitForTimeout(500);
check('a sentinel that is out of view stays quiet', posts.length === before);

check('no page errors', errs.length === 0, errs.join(' | '));
await b.close();
console.log(out.join('\n'));
process.exit(out.some(l => l.startsWith('FAIL')) ? 1 : 0);
