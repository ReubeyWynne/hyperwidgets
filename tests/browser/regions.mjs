import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1200, height: 800 } });
const errors = [];
let expectedErrors = 0;
page.on('pageerror', e => errors.push(String(e)));
page.on('console', m => {
  if (m.type() !== 'error') return;
  if ((m.location().url ?? '').endsWith('/favicon.ico')) return;
  if (expectedErrors > 0 && m.text().includes('status of 500')) { expectedErrors--; return; }
  errors.push(m.text() + ' @ ' + (m.location().url || ''));
});
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);

const pathname = u => new URL(u).pathname;
const isUrl = (u, path, sort = undefined) => {
  const parsed = new URL(u);
  if (parsed.pathname !== path) return false;
  if (sort !== undefined) return parsed.searchParams.get('sort') === sort;
  return true;
};

// 1. TodosRegion: initial SSR, refresh, refresh cancellation by write command, focus preservation, and queued rapid deletes.
await page.goto(base + '/todos');
await page.waitForSelector('#todo-list');

const todosHostOk = await page.evaluate(() => {
  const el = document.getElementById('regions-todos');
  window.__todosHost = el;
  return Boolean(el && el.hasAttribute('data-hyper-region'));
});
check('todos region host mounted', todosHostOk);

// A similarly named page signal must stay out of the region's requests.
await page.evaluate(() => {
  const marker = document.createElement('span');
  marker.setAttribute('data-signals', '{newTitleExtra: "unrelated"}');
  marker.setAttribute('data-text', '$newTitleExtra');
  marker.id = 'signal-marker';
  marker.hidden = true;
  document.body.append(marker);
});
await page.waitForFunction(() => document.getElementById('signal-marker').textContent === 'unrelated');
const refreshWait = page.waitForResponse(r => isUrl(r.url(), '/regions/todos') && r.request().method() === 'GET');
await page.click('button:has-text("Refresh")');
const refreshResp = await refreshWait;
const query = new URL(refreshResp.url()).searchParams;
check('refresh sends no signals', !query.has('datastar') || query.get('datastar') === '{}');
check('refresh requests GET /regions/todos', refreshResp.status() === 200, String(refreshResp.status()));
await page.waitForTimeout(200);
check('refresh keeps outer region element mounted', await page.evaluate(() => document.getElementById('regions-todos') === window.__todosHost));

// Start a slow refresh and immediately send Add; the stale GET must abort and the appended item + input focus must survive.
let refreshIntercepted = null;
let releaseRefresh = null;
const refreshStarted = new Promise(resolve => { refreshIntercepted = resolve; });
const refreshGate = new Promise(resolve => { releaseRefresh = resolve; });
let abortedRefreshSeen = false;
const onRequestFailed = req => {
  if (pathname(req.url()) === '/regions/todos' && req.method() === 'GET') abortedRefreshSeen = true;
};
page.on('requestfailed', onRequestFailed);

const todosMatcher = url => url.pathname === '/regions/todos';
await page.route(todosMatcher, async (route, request) => {
  if (request.method() !== 'GET') {
    await route.continue();
    return;
  }
  refreshIntercepted();
  await refreshGate;
  try { await route.abort(); } catch {}
});

await page.click('button:has-text("Refresh")');
await refreshStarted;

await page.focus('input.ui-field');
await page.fill('input.ui-field', 'Abort test item');
const addAfterRefresh = page.waitForResponse(r => isUrl(r.url(), '/regions/todos') && r.request().method() === 'POST');
await page.press('input.ui-field', 'Enter');
const added = (await addAfterRefresh).request().postDataJSON();
check('Add sends only the signals declared on TodosRegion',
  added.newTitle === 'Abort test item' && Object.keys(added).every(key => ['newTitle', 'showDone'].includes(key)));
await page.waitForTimeout(150);
releaseRefresh();
await page.waitForTimeout(300);
page.off('requestfailed', onRequestFailed);
await page.unroute(todosMatcher);

const hasAbortItem = await page.locator('#todo-list', { hasText: 'Abort test item' }).count() === 1;
const inputFocused = await page.evaluate(() => document.activeElement?.matches('input.ui-field'));
check('stale refresh aborted when Add fires', abortedRefreshSeen, `aborted=${abortedRefreshSeen}`);
check('appended todo preserved after Add supersedes refresh', hasAbortItem);
check('input keeps focus across command patch', inputFocused);

// Rapid consecutive deletes must run sequentially through the per-region queue without dropping mutations.
for (const title of ['Queue A', 'Queue B']) {
  const wait = page.waitForResponse(r => isUrl(r.url(), '/regions/todos') && r.request().method() === 'POST');
  await page.fill('input.ui-field', title);
  await page.press('input.ui-field', 'Enter');
  await wait;
}
await page.waitForTimeout(200);

const targetIds = await page.evaluate(() => {
  const rows = [...document.querySelectorAll('#todo-list > div')];
  const titles = new Set(['Abort test item', 'Queue A', 'Queue B']);
  return rows
    .filter(r => [...r.querySelectorAll('span')].some(s => titles.has(s.textContent?.trim() ?? '')))
    .map(r => r.id);
});
check('three queued targets added', targetIds.length === 3, JSON.stringify(targetIds));

let firstDeleteDelayed = false;
const deleteMatcher = url => url.pathname.startsWith('/regions/todos/') && url.pathname.endsWith('/delete');
await page.route(deleteMatcher, async route => {
  if (!firstDeleteDelayed) {
    firstDeleteDelayed = true;
    await new Promise(r => setTimeout(r, 150));
  }
  try { await route.continue(); } catch {}
});

const deleteResponses = [];
const deleteListener = r => {
  if (deleteMatcher(new URL(r.url())) && r.request().method() === 'POST') {
    check('Delete sends no signals', Object.keys(r.request().postDataJSON()).length === 0);
    deleteResponses.push(r.finished().then(() => r.status()));
  }
};
page.on('response', deleteListener);

await page.evaluate(ids => {
  for (const id of ids) {
    const row = document.getElementById(id);
    [...row?.querySelectorAll('button') ?? []].find(b => b.textContent?.trim() === 'Delete')?.click();
  }
}, targetIds);

await page.waitForTimeout(50);
const busyDuringQueue = await page.evaluate(() => document.getElementById('regions-todos')?.getAttribute('aria-busy'));
check('aria-busy set while queued commands run', busyDuringQueue === 'true', String(busyDuringQueue));

await page.waitForFunction(ids => ids.every(id => !document.getElementById(id)), targetIds);
await Promise.all(deleteResponses);
page.off('response', deleteListener);
await page.unroute(deleteMatcher);

await page.waitForTimeout(150);
const busyCleared = await page.evaluate(() => document.getElementById('regions-todos')?.hasAttribute('aria-busy') === false);
check('all rapid queued deletes completed', deleteResponses.length === 3, `responses=${deleteResponses.length}`);
check('aria-busy cleared after write queue drains', busyCleared);

// 2. ReleasesRegion shared across /kit and /releases, sorting in place via Actions.Refresh(this with { ... }).
await page.goto(base + '/kit');
await page.waitForSelector('#kit-releases');
const kitFirstDefault = await page.evaluate(() => {
  window.__kitReleases = document.getElementById('kit-releases');
  return document.querySelector('#kit-releases .ui-dl-row:not(.ui-dl-head)')?.id;
});
check('kit mounts ReleasesRegion in default version order', kitFirstDefault === 'release-2-4-0', String(kitFirstDefault));

const kitSortReq = page.waitForResponse(r => isUrl(r.url(), '/regions/releases/kit', 'size') && r.request().method() === 'GET');
await page.click('#kit-releases button:has-text("Size")');
check('kit sort triggers GET /regions/releases/kit?sort=size', (await kitSortReq).status() === 200);
await page.waitForTimeout(200);
const kitFirstBySize = await page.evaluate(() => document.querySelector('#kit-releases .ui-dl-row:not(.ui-dl-head)')?.id);
const kitHostKept = await page.evaluate(() => document.getElementById('kit-releases') === window.__kitReleases);
check('kit releases sorted by size', kitFirstBySize === 'release-2-2-0', String(kitFirstBySize));
check('kit outer region element preserved on sort', kitHostKept);

await page.goto(base + '/releases');
await page.waitForSelector('#releases-all');
const allFirstDefault = await page.evaluate(() => {
  window.__allReleases = document.getElementById('releases-all');
  return document.querySelector('#releases-all .ui-dl-row:not(.ui-dl-head)')?.id;
});
check('releases page mounts shared ReleasesRegion', allFirstDefault === 'release-2-4-0', String(allFirstDefault));

const allSortReq = page.waitForResponse(r => isUrl(r.url(), '/regions/releases/all', 'size') && r.request().method() === 'GET');
await page.click('#releases-all button:has-text("Size")');
check('releases sort triggers GET /regions/releases/all?sort=size', (await allSortReq).status() === 200);
await page.waitForTimeout(200);
const allFirstBySize = await page.evaluate(() => document.querySelector('#releases-all .ui-dl-row:not(.ui-dl-head)')?.id);
const allHostKept = await page.evaluate(() => document.getElementById('releases-all') === window.__allReleases);
check('releases sorted by size', allFirstBySize === 'release-2-2-0', String(allFirstBySize));
check('releases outer region element preserved on sort', allHostKept);

const allResetReq = page.waitForResponse(r => isUrl(r.url(), '/regions/releases/all', null) && r.request().method() === 'GET');
await page.click('#releases-all button:has-text("Version")');
check('releases reset sort triggers GET /regions/releases/all', (await allResetReq).status() === 200);
await page.waitForTimeout(200);
const allResetFirst = await page.evaluate(() => document.querySelector('#releases-all .ui-dl-row:not(.ui-dl-head)')?.id);
check('releases restored to version order', allResetFirst === 'release-2-4-0', String(allResetFirst));

// 3. Failed GET refresh renders a retry alert, stays isolated while another region updates, and retries cleanly.
await page.goto(base + '/releases');
await page.waitForSelector('#releases-all');
await page.waitForSelector('#releases-recent');

let allSortCalls = 0;
let retryStartedResolve = null;
let releaseRetry = null;
const retryStarted = new Promise(resolve => { retryStartedResolve = resolve; });
const retryGate = new Promise(resolve => { releaseRetry = resolve; });
const allSortMatcher = url => url.pathname === '/regions/releases/all' && url.searchParams.get('sort') === 'size';
await page.route(allSortMatcher, async route => {
  allSortCalls++;
  if (allSortCalls === 1) {
    expectedErrors++;
    await route.fulfill({ status: 500, contentType: 'text/plain', body: 'boom' });
    return;
  }
  if (allSortCalls === 2) {
    retryStartedResolve();
    await retryGate;
  }
  await route.continue();
});

await page.click('#releases-all button:has-text("Size")');
const alert = page.locator('#releases-all > [data-hyper-error]').getByRole('alert');
const retry = alert.getByRole('button', { name: 'Retry', exact: true });
await retry.waitFor();
check('failed region GET shows a core retry button with room for its label', await retry.evaluate(button => {
  const style = getComputedStyle(button);
  return button.className === 'w layout-error-retry' && style.flexShrink === '0' &&
    parseFloat(style.borderTopWidth) > 0 && button.scrollWidth <= button.clientWidth;
}));

const recentSortReq = page.waitForResponse(r => isUrl(r.url(), '/regions/releases/recent', 'size') && r.request().method() === 'GET');
await page.click('#releases-recent button:has-text("Size")');
check('sibling region updates while another shows error', (await recentSortReq).status() === 200);
await page.waitForTimeout(200);
const recentSorted = await page.evaluate(() => document.querySelector('#releases-recent .ui-dl-row:not(.ui-dl-head)')?.id);
const errorStillShown = await page.locator('#releases-all > [data-hyper-error] button').isVisible();
check('sibling sort updates rows and preserves failed region retry', recentSorted === 'recent-release-2-2-0' && errorStillShown, String(recentSorted));

const allRetryReq = page.waitForResponse(r => isUrl(r.url(), '/regions/releases/all', 'size') && r.request().method() === 'GET');
await retry.focus();
await page.keyboard.press('Tab');
await page.keyboard.press('Shift+Tab');
check('retry has visible keyboard focus', await retry.evaluate(button =>
  button.matches(':focus-visible') && getComputedStyle(button).outlineStyle !== 'none'));
await page.keyboard.press('Enter');
await retryStarted;

const recentResetReq = page.waitForResponse(r => isUrl(r.url(), '/regions/releases/recent', null) && r.request().method() === 'GET');
await page.click('#releases-recent button:has-text("Version")');
check('concurrent sibling reset succeeds', (await recentResetReq).status() === 200);

releaseRetry();
check('retry sends GET /regions/releases/all?sort=size', (await allRetryReq).status() === 200);
await page.waitForFunction(() => document.querySelector('#releases-all .ui-dl-row:not(.ui-dl-head)')?.id === 'release-2-2-0');
await page.waitForFunction(() => document.querySelector('#releases-recent .ui-dl-row:not(.ui-dl-head)')?.id === 'recent-release-2-4-0');
check('retried region recovers concurrently with sibling region', true);
await page.unroute(allSortMatcher);

// 4. Failed POST write never renders a retry button and never replays.
await page.goto(base + '/todos');
await page.waitForSelector('#todo-list');
let failedPosts = 0;
await page.route(todosMatcher, async (route, request) => {
  if (request.method() === 'POST') {
    failedPosts++;
    expectedErrors++;
    await route.fulfill({ status: 500, contentType: 'text/plain', body: 'write failed' });
    return;
  }
  await route.continue();
});
await page.fill('input[placeholder="What needs doing?"]', 'Should not replay');
await page.click('#regions-todos button:has-text("Add")');
await page.waitForTimeout(1500);
const writeRetryCount = await page.locator('#regions-todos [data-hyper-retry]:visible').count();
const preservedDraft = await page.inputValue('input[placeholder="What needs doing?"]');
check('failed write never renders retry or replays and preserves input',
  failedPosts === 1 && writeRetryCount === 0 && preservedDraft === 'Should not replay',
  `posts=${failedPosts} retries=${writeRetryCount} input=${JSON.stringify(preservedDraft)}`);
await page.unroute(todosMatcher);

// A lazy region arrives as a placeholder, reads itself once, and offers Retry when that read fails.
const lazyMatcher = url => url.pathname === '/regions/releases/lazy';
let lazyReads = 0;
let failLazy = false;
await page.route(lazyMatcher, async route => {
  lazyReads++;
  if (!failLazy) return route.continue();
  expectedErrors++;
  await route.fulfill({ status: 500, contentType: 'text/plain', body: 'read failed' });
});
const lazyHtml = await (await page.request.get(base + '/releases', { ignoreHTTPSErrors: true })).text();
const lazyRow = '#releases-lazy [id^="lazy-release-"]';
check('lazy region is absent from the page response', !lazyHtml.includes('id="lazy-release-'));
await page.goto(base + '/releases');
await page.waitForSelector(lazyRow);
await page.waitForTimeout(300);
check('lazy region reads itself once', lazyReads === 1, `reads=${lazyReads}`);

failLazy = true;
await page.reload();
await page.waitForSelector('#releases-lazy [data-hyper-retry]');
failLazy = false;
await page.click('#releases-lazy [data-hyper-retry]');
await page.waitForSelector(lazyRow);
check('failed lazy read recovers through Retry', lazyReads === 3, `reads=${lazyReads}`);
await page.unroute(lazyMatcher);

check('no console errors', errors.length === 0, errors.join(' | '));
console.log(results.join('\n'));
await browser.close();
if (results.some(r => r.startsWith('FAIL'))) process.exit(1);
