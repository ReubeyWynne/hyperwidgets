// Start the demo in the Development environment first: cd samples/Demo && ASPNETCORE_ENVIRONMENT=Development dotnet run
// The /broken check needs the detailed layout error, which the demo shows only in Development.
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1000, height: 700 } });
const errors = [];
let expectedPageErrors = 0;
page.on('pageerror', e => {
  if (expectedPageErrors > 0 && String(e).includes('FetchFailed')) { expectedPageErrors--; return; }
  errors.push(String(e));
});
// Chrome requests /favicon.ico, which the demo doesn't serve, so that 404 isn't an error of the page.
let expectedErrors = 0;
page.on('console', m => {
  if (m.type() !== 'error') return;
  if (page.url().endsWith('/broken') || (m.location().url ?? '').endsWith('/favicon.ico')) return;
  if (expectedErrors > 0 && m.text().includes('Failed to load resource')) { expectedErrors--; return; }
  errors.push(m.text() + ' @ ' + (m.location().url || ''));
});
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);
const box = async sel => page.locator(sel).first().boundingBox();

const assetResponses = new Map();
page.on('response', r => {
  if (r.url().includes('/_hyper/')) assetResponses.set(new URL(r.url()).pathname, { status: r.status(), cache: r.headers()['cache-control'] ?? '' });
});

await page.goto(base + '/');
await page.waitForTimeout(500);

const cssAsset = assetResponses.get('/_hyper/styles.css');
const jsAsset = assetResponses.get('/_hyper/hyper.js');
const regionsAsset = assetResponses.get('/_hyper/hyper-regions.js');
check('styles.css served immutable', cssAsset?.status === 200 && cssAsset.cache.includes('immutable'), JSON.stringify(cssAsset));
check('hyper.js served immutable', jsAsset?.status === 200 && jsAsset.cache.includes('immutable'), JSON.stringify(jsAsset));
check('hyper-regions.js served immutable', regionsAsset?.status === 200 && regionsAsset.cache.includes('immutable'), JSON.stringify(regionsAsset));

// Layout: the shell fills the viewport, the bar spans the width, and the navigation sits beside the body that takes the rest.
const bar = await box('.ui-shell-bar');
const nav = await box('#shell-nav');
const scroll = await box('main.ui-shell-body');
check('bar spans width', bar.width === 1000, JSON.stringify(bar));
check('navigation is a column on a wide window', nav.x === 0 && Math.abs(nav.y - bar.height) < 1 && Math.abs(scroll.x - nav.width) < 1, JSON.stringify(nav));
check('scroll area fills remaining height', Math.abs(scroll.y + scroll.height - 700) < 1 && Math.abs(scroll.y - bar.height) < 1, JSON.stringify(scroll));
check('menu button hidden on a wide window', !(await page.locator('.ui-shell-menu').isVisible()));

// Counter: server state patched by key.
await page.evaluate(() => {
  const probe = document.createElement('span');
  probe.id = 'signal-transport-probe';
  probe.setAttribute('data-signals', '{transportProbe: "unrelated-test-value"}');
  probe.setAttribute('data-text', '$transportProbe');
  document.body.append(probe);
});
await page.waitForFunction(() => document.getElementById('signal-transport-probe')?.textContent === 'unrelated-test-value');
const counterWrite = page.waitForRequest(r => r.method() === 'POST' && new URL(r.url()).pathname === '/counter/inc');
await page.getByRole('button', { name: 'Increase count' }).click();
await page.getByRole('button', { name: 'Increase count' }).click();
await page.waitForTimeout(400);
const write = await counterWrite;
check('counter write leaves unrelated page signals out of body and query',
  Object.keys(write.postDataJSON() ?? {}).length === 0 && !new URL(write.url()).searchParams.has('datastar'));
const count = await page.locator('#counter span.hw-t').nth(1).innerText();
check('counter patched', count === '2', count);
await page.screenshot({ path: '/tmp/pwtest/home.png' });

// Write actions emit retry: 'never', retryMaxCount: 0 and must not resend after a network error.
let abortedPosts = 0;
const incMatcher = url => url.pathname === '/counter/inc';
await page.route(incMatcher, async (route, request) => {
  if (request.method() === 'POST') {
    abortedPosts++;
    expectedErrors++;
    expectedPageErrors++;
    await route.abort('failed');
    return;
  }
  await route.continue();
});
await page.evaluate(() => {
  window.__fetchEvents = { retrying: 0, retriesFailed: 0 };
  window.__fetchListener = e => {
    if (e.detail?.type === 'retrying') window.__fetchEvents.retrying++;
    if (e.detail?.type === 'retries-failed') window.__fetchEvents.retriesFailed++;
  };
  document.addEventListener('datastar-fetch', window.__fetchListener);
});
await page.getByRole('button', { name: 'Increase count' }).click();
await page.waitForTimeout(2200);
const fetchEvents = await page.evaluate(() => {
  document.removeEventListener('datastar-fetch', window.__fetchListener);
  return window.__fetchEvents;
});
await page.unroute(incMatcher);
check('aborted POST write is sent only once', abortedPosts === 1, `posts=${abortedPosts}`);
check('aborted POST does not retry and emits retries-failed once', fetchEvents.retrying === 0 && fetchEvents.retriesFailed === 1, JSON.stringify(fetchEvents));

// Navigation: link click morphs the page and pushes the URL.
await page.click('#nav a[href="/todos"]');
await page.waitForTimeout(500);
check('url pushed', page.url() === base + '/todos', page.url());
check('title updated', (await page.title()) === 'Todos', await page.title());
check('nav link active', (await page.getAttribute('#nav a[href="/todos"]', 'aria-current')) === 'page');
check('nav link idle', (await page.getAttribute('#nav a[href="/"]', 'aria-current')) === null);

// Expanded TextField fills the row next to the button.
const field = await box('input.ui-field');
const addBtn = await box('button:has-text("Add")');
check('textfield fills row', Math.abs(field.x + field.width + 8 - addBtn.x) < 1 && field.width > 600, `${JSON.stringify(field)} ${JSON.stringify(addBtn)}`);

// Add a todo with Enter: list patched, input cleared via patched signal.
const before = await page.locator('#todo-list > div').count();
await page.fill('input.ui-field', 'Write README');
const addResponse = page.waitForResponse(r => r.url() === base + '/regions/todos' && r.request().method() === 'POST');
await page.press('input.ui-field', 'Enter');
const addEvents = await (await addResponse).text();
await page.waitForTimeout(500);
const after = await page.locator('#todo-list > div').count();
check('todo added', after === before + 1, `${before} -> ${after}`);
check('add sends one row to the existing list',
  addEvents.includes('data: selector #todo-list\ndata: mode append') &&
  (addEvents.match(/id="todo-\d+"/g) ?? []).length === 1 &&
  !addEvents.includes('id="todo-list"') && addEvents.includes('id="todo-summary"'));
check('input cleared', (await page.inputValue('input.ui-field')) === '');

// Toggle the new todo: it becomes done and is hidden because showDone is false.
const newest = page.locator('#todo-list > div').last();
const id = await newest.getAttribute('id');
await newest.locator('button:has-text("Done")').click();
await page.waitForTimeout(500);
check('done item hidden', !(await page.locator('#' + id).isVisible()));
await page.check('input[type=checkbox]');
await page.waitForTimeout(200);
check('show completed reveals it', await page.locator('#' + id).isVisible());
check('summary patched', (await page.locator('#todo-summary').innerText()).includes('done'), await page.locator('#todo-summary').innerText());
await page.screenshot({ path: '/tmp/pwtest/todos.png' });

// Delete it.
await page.locator('#' + id + ' button:has-text("Delete")').click();
await page.waitForTimeout(500);
check('todo deleted', (await page.locator('#' + id).count()) === 0);

// Nested layouts: settings sidebar inside the shell.
await page.click('#nav a[href="/settings/profile"]');
await page.waitForTimeout(500);
const sidebar = await page.locator('a[href="/settings/about"]').locator('xpath=..').boundingBox();
check('sidebar width 200', sidebar.width === 200, JSON.stringify(sidebar));
await page.fill('input.ui-field', 'Ada');
await page.waitForTimeout(200);
check('bound text updates', (await page.locator('text="Ada"').count()) === 1);
await page.click('a[href="/settings/about"]');
await page.waitForTimeout(500);
check('nested nav', page.url() === base + '/settings/about' && (await page.title()) === 'About');
check('settings nav active', (await page.getAttribute('#nav a[href="/settings/profile"]', 'aria-current')) === 'page');


// @layer hw.app overrides the kit's card background without !important.
const layerOverride = await page.evaluate(() => {
  const card = document.querySelector('.ui-card');
  const style = document.createElement('style');
  style.textContent = '@layer hw.app { .test-layer-override { background: rgb(1, 2, 3); } }';
  document.head.append(style);
  card.classList.add('test-layer-override');
  const bg = getComputedStyle(card).backgroundColor;
  card.classList.remove('test-layer-override');
  style.remove();
  return bg;
});
check('app layer overrides card background without !important', layerOverride === 'rgb(1, 2, 3)', layerOverride);

// Wrap reflows cards onto multiple rows on a narrow viewport.
await page.setViewportSize({ width: 520, height: 700 });
await page.waitForTimeout(100);
const cardTops = await page.locator('.hw-wrap > div').evaluateAll(els => els.map(e => Math.round(e.getBoundingClientRect().top)));
check('wrap moves cards onto multiple rows when narrow', new Set(cardTops).size > 1, JSON.stringify(cardTops));
await page.setViewportSize({ width: 1000, height: 700 });
await page.screenshot({ path: '/tmp/pwtest/about.png' });

const historyLength = await page.evaluate(() => history.length);
// A Ctrl or Cmd click opens the link in a new tab and leaves this page where it is.
const opened = page.context().waitForEvent('page');
await page.click('#nav a[href="/todos"]', { modifiers: ['ControlOrMeta'] });
const tab = await opened;
await tab.waitForLoadState();
check('modified click opens a new tab', tab.url() === base + '/todos', tab.url());
check('modified click leaves the page', page.url() === base + '/settings/about', page.url());
await tab.close();

// Back and Forward patch the page in place instead of reloading it, so a value set on window stays.
await page.evaluate(() => { window.notReloaded = true; });
await page.goBack();
await page.waitForTimeout(800);
check('back works', page.url() === base + '/settings/profile', page.url());
check('back patches the page', (await page.title()) === 'Profile', await page.title());
check('back keeps the document', await page.evaluate(() => window.notReloaded === true));
await page.goForward();
await page.waitForTimeout(800);
check('forward works', page.url() === base + '/settings/about' && (await page.title()) === 'About', page.url());
check('forward keeps the document', await page.evaluate(() => window.notReloaded === true));
await page.goBack();
await page.waitForTimeout(800);
check('back adds no history entry', await page.evaluate(() => history.length) === historyLength, String(await page.evaluate(() => history.length)));

// Broken page shows the layout error.
await page.goto(base + '/broken');
const layoutError = await page.locator('.layout-error').innerText();
check('layout error shown', layoutError.includes('Expanded is inside a Column'),
  layoutError.includes('Layout error') ? layoutError : 'The demo is not running in Development. Start it with ASPNETCORE_ENVIRONMENT=Development.');
await page.screenshot({ path: '/tmp/pwtest/broken.png' });

check('no console errors', errors.length === 0, errors.join(' | '));
console.log(results.join('\n'));
await browser.close();
if (results.some(r => r.startsWith('FAIL'))) process.exit(1);
