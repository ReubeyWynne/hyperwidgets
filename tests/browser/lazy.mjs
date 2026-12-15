import { chromium } from 'playwright-core';

// Checks Hyper.UI's LazyColumn on the demo's /lazy page, inside the scrolling AppShell body.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const out = [];
const check = (n, ok, d = '') => out.push(`${ok ? 'PASS' : 'FAIL'} ${n} ${d}`);

async function open(query = '', { delay = 0, fail = 0 } = {}) {
  const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 700 } });
  p.errors = [];
  p.on('pageerror', e => p.errors.push(String(e)));
  await p.request.post(`${base}/lazy/reset?fail=${fail}`, { ignoreHTTPSErrors: true });
  await p.goto(`${base}/lazy?query=${query}&delay=${delay}`);
  await p.waitForSelector('#numbers');
  await p.waitForTimeout(300);
  await p.evaluate(() => {
    let el = document.getElementById('numbers').parentElement;
    while (el && !(el.scrollHeight > el.clientHeight + 1 && /auto|scroll/.test(getComputedStyle(el).overflowY))) el = el.parentElement;
    window.__scroller = el;
  });
  return p;
}
const rows = p => p.evaluate(() => [...document.querySelectorAll('[id^=number-]')].map(e => e.id));
const control = p => p.evaluate(() => [...document.querySelectorAll('[id^=numbers-more-]')].map(e => e.id));
const stats = async p => (await p.request.get(`${base}/lazy/stats`, { ignoreHTTPSErrors: true })).json();
const toEnd = (p, behavior = 'instant') => p.evaluate(b => window.__scroller.scrollTo({ top: window.__scroller.scrollHeight, behavior: b }), behavior);
const toControl = p => p.evaluate(() => {
  const s = window.__scroller, c = document.querySelector('[id^=numbers-more-]');
  s.scrollTo({ top: s.scrollTop + c.getBoundingClientRect().top - s.getBoundingClientRect().top - 100, behavior: 'instant' });
});
const unique = ids => new Set(ids).size === ids.length;
const settle = (p, ms = 600) => p.waitForTimeout(ms);

// A page never reads the whole source, and its first batch is one batch.
{
  const p = await open();
  const s = await stats(p);
  const ids = await rows(p);
  check('the first render reads a few batches of the source, not all 100,000 items', s.produced > 0 && s.produced < 200, `produced=${s.produced}`);
  check('the first render has one batch of rows and one button', ids.length === 20 && (await control(p)).length === 1, `${ids.length} rows`);
  check('no request goes out until the button is pressed or seen', s.requests.length === 0);
  await p.close();
}

// Activation: a click loads one batch, once, and replaces the button under a new key.
{
  const p = await open();
  const [before] = await control(p);
  await p.locator(`#${before}`).click();
  await settle(p);
  const [after] = await control(p);
  const ids = await rows(p);
  check('a click appends the next batch after the first', ids.length === 40 && ids[20] === 'number-20' && unique(ids), `${ids.length} rows`);
  check('the button is replaced under a new key', after && after !== before && (await control(p)).length === 1, `${before} -> ${after}`);
  const s = await stats(p);
  check('a click reads the source only as far as the batch', s.produced < 400, `produced=${s.produced}`);
  check('the page has no errors', p.errors.length === 0, p.errors.join(' | '));
  await p.close();
}

// Intersection: scrolling to the end loads batches until the button stays out of view, and rapid scrolling never repeats a batch.
{
  const p = await open();
  for (let i = 0; i < 6; i++) { await toEnd(p); await p.waitForTimeout(60); }
  await settle(p, 900);
  const ids = await rows(p);
  const s = await stats(p);
  check('scrolling to the end loads further batches', ids.length >= 60, `${ids.length} rows`);
  check('rapid scrolling never repeats a row', unique(ids) && ids.every((id, i) => id === `number-${i}`), `${ids.length} rows`);
  check('rows come in order and every batch is whole', ids.length % 20 === 0 && (await control(p)).length === 1);
  const distinct = new Set(s.requests);
  check('each cursor is requested at most twice in a burst of scrolling', s.requests.length <= distinct.size * 2, JSON.stringify(s.requests));
  check('the page has no errors', p.errors.length === 0, p.errors.join(' | '));
  await p.close();
}

// A click and an intersection together add one batch.
{
  const p = await open('', { delay: 400 });
  await toControl(p);
  await p.waitForTimeout(100);
  await p.locator('[id^=numbers-more-]').click();
  await settle(p, 1200);
  const ids = await rows(p);
  check('a click during an intersection request adds the batch once', ids.length === 40 && unique(ids), `${ids.length} rows`);
  check('the button is single after both', (await control(p)).length === 1);
  await p.close();
}

// Failure: Datastar doesn't retry an error response, so the button stays, and pressing it again loads the batch once.
{
  const p = await open('', { fail: 1 });
  const [first] = await control(p);
  await p.locator(`#${first}`).dispatchEvent('click');
  await settle(p, 1500);
  check('a failed load keeps the button and adds no rows', (await control(p))[0] === first && (await rows(p)).length === 20);
  await p.locator(`#${first}`).dispatchEvent('click');
  await settle(p);
  const ids = await rows(p);
  check('pressing the button again after a failure loads the batch once', ids.length === 40 && unique(ids) && (await control(p)).length === 1, `${ids.length} rows`);
  await p.close();
}

// Failure and scrolling away: the same button asks again when it next enters the view.
{
  const p = await open('', { fail: 1 });
  await toControl(p);
  await settle(p, 800);
  check('a failed intersection load adds no rows', (await rows(p)).length === 20);
  await p.evaluate(() => window.__scroller.scrollTo({ top: 0, behavior: 'instant' }));
  await settle(p, 300);
  await toControl(p);
  await settle(p, 800);
  check('the button asks again when it re-enters the view', (await rows(p)).length >= 40);
  await p.close();
}

// A filter change during a request discards the old response.
{
  const p = await open('', { delay: 700 });
  await p.locator('[id^=numbers-more-]').click();
  await p.waitForTimeout(150);
  await p.locator('#filter-few').click();
  await settle(p, 1800);
  const ids = await rows(p);
  check('a response to a replaced list is discarded', ids.length === 5 && ids[4] === 'number-4' && (await control(p)).length === 0, `${ids.length} rows`);
  check('the filter label shows the new query', (await p.locator('#lazy-query').textContent()).includes('few'));
  await p.close();
}

// Keyboard focus moves to the new button, and to the list after the last batch.
{
  const p = await open('sixty');
  const [first] = await control(p);
  await p.locator(`#${first}`).focus();
  await p.keyboard.press('Enter');
  await settle(p);
  const active = await p.evaluate(() => document.activeElement?.id);
  const [second] = await control(p);
  check('focus moves to the new button after a keyboard press', second && active === second, `active=${active}`);
  await p.keyboard.press('Enter');
  await settle(p);
  const endActive = await p.evaluate(() => document.activeElement?.id);
  check('focus moves to the list after the last batch', endActive === 'numbers' && (await control(p)).length === 0 && (await rows(p)).length === 60, `active=${endActive}`);
  await p.close();
}

// A mouse click does not take focus from another element.
{
  const p = await open('', { delay: 300 });
  await toControl(p);
  await p.locator('#filter-all').focus();
  await settle(p, 1000);
  const active = await p.evaluate(() => document.activeElement?.id);
  check('a load that no keyboard press asked for leaves focus alone', active === 'filter-all', `active=${active}`);
  await p.close();
}

// Short sources: no button when the first batch is also the last, and the empty text when there is nothing.
for (const [query, count] of [['few', 5], ['exact', 20]]) {
  const p = await open(query);
  check(`a source of ${count} shows its rows and no button`, (await rows(p)).length === count && (await control(p)).length === 0, `${(await rows(p)).length} rows`);
  await p.close();
}
{
  const p = await open('none');
  check('an empty source shows the empty text', (await p.locator('#numbers-empty').count()) === 1 && (await rows(p)).length === 0);
  await p.close();
}

await b.close();
console.log(out.join('\n'));
process.exit(out.some(l => l.startsWith('FAIL')) ? 1 : 0);
