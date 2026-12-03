import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'http://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
const errors = [];
page.on('pageerror', e => errors.push(String(e)));
// Chrome requests /favicon.ico, which the demo doesn't serve, so that 404 isn't an error of the page.
page.on('console', m => { if (m.type() === 'error' && !page.url().endsWith('/broken') && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(m.text() + ' @ ' + (m.location().url || '')); });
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
check('styles.css served immutable', cssAsset?.status === 200 && cssAsset.cache.includes('immutable'), JSON.stringify(cssAsset));
check('hyper.js served immutable', jsAsset?.status === 200 && jsAsset.cache.includes('immutable'), JSON.stringify(jsAsset));

// Layout: the shell fills the viewport, the nav spans the width, the scroll area takes the rest.
const nav = await box('#nav');
const scroll = await box('#app > div > div:nth-child(2)');
check('nav spans width', nav.width === 1000, JSON.stringify(nav));
check('scroll area fills remaining height', Math.abs(scroll.y + scroll.height - 700) < 1 && Math.abs(scroll.y - nav.height) < 1, JSON.stringify(scroll));

// Stack + Positioned: badge overlaps the tile's top-right corner by 8px.
const tile = await page.locator('text=Inbox').locator('xpath=../..').boundingBox();
const badge = await page.locator('span.hw-t', { hasText: /^3$/ }).locator('xpath=..').boundingBox();
check('badge right edge', Math.abs((badge.x + badge.width) - (tile.x + tile.width + 8)) < 1, `${badge.x + badge.width} vs ${tile.x + tile.width + 8}`);
check('badge top edge', Math.abs(badge.y - (tile.y - 8)) < 1, `${badge.y} vs ${tile.y - 8}`);
check('tile size', tile.width === 180 && tile.height === 96, JSON.stringify(tile));

// Counter: server state patched by key.
await page.click('button:has-text("+")');
await page.click('button:has-text("+")');
await page.waitForTimeout(400);
const count = await page.locator('#counter span.hw-t').nth(1).innerText();
check('counter patched', count === '2', count);
await page.screenshot({ path: '/tmp/pwtest/home.png' });

// Navigation: link click morphs the page and pushes the URL.
await page.click('#nav a[href="/todos"]');
await page.waitForTimeout(500);
check('url pushed', page.url() === base + '/todos', page.url());
check('title updated', (await page.title()) === 'Todos', await page.title());
const activeColor = await page.locator('#nav a[href="/todos"] span').evaluate(e => getComputedStyle(e).color);
// The nav bar is always dark, so the active link takes the dark primary colour (#a5b4fc) in either mode.
check('nav link active', activeColor === 'rgb(165, 180, 252)', activeColor);
const idleColor = await page.locator('#nav a[href="/"] span').evaluate(e => getComputedStyle(e).color);
check('nav link idle', idleColor === 'rgb(148, 163, 184)', idleColor);

// Expanded TextField fills the row next to the button.
const field = await box('input.field');
const addBtn = await box('button:has-text("Add")');
check('textfield fills row', Math.abs(field.x + field.width + 8 - addBtn.x) < 1 && field.width > 700, JSON.stringify(field));

// Add a todo with Enter: list patched, input cleared via patched signal.
const before = await page.locator('#todo-list > div').count();
await page.fill('input.field', 'Write README');
await page.press('input.field', 'Enter');
await page.waitForTimeout(500);
const after = await page.locator('#todo-list > div').count();
check('todo added', after === before + 1, `${before} -> ${after}`);
check('input cleared', (await page.inputValue('input.field')) === '');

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
const sidebar = await page.locator('text=Settings').nth(1).locator('xpath=../..').boundingBox();
check('sidebar width 180', sidebar.width === 180, JSON.stringify(sidebar));
await page.fill('input.field', 'Ada');
await page.waitForTimeout(200);
check('bound text updates', (await page.locator('text=Hello, Ada').count()) === 1);
await page.click('a[href="/settings/about"]');
await page.waitForTimeout(500);
check('nested nav', page.url() === base + '/settings/about' && (await page.title()) === 'About');
const settingsActive = await page.locator('#nav a[href="/settings/profile"] span').evaluate(e => getComputedStyle(e).color);
check('settings nav active', settingsActive === 'rgb(165, 180, 252)', settingsActive);
check('rich text renders inline markup', (await page.locator('p.hw-prose strong').count()) === 1 && (await page.locator('p.hw-prose code').count()) === 1);

// @layer hw.app overrides Container(color: ...) cleanly without !important.
const layerOverride = await page.evaluate(() => {
  const card = document.querySelector('.hw-bg.hw-bd');
  const style = document.createElement('style');
  style.textContent = '@layer hw.app { .test-layer-override { background: rgb(1, 2, 3); } }';
  document.head.append(style);
  card.classList.add('test-layer-override');
  const bg = getComputedStyle(card).backgroundColor;
  card.classList.remove('test-layer-override');
  style.remove();
  return bg;
});
check('app layer overrides container background without !important', layerOverride === 'rgb(1, 2, 3)', layerOverride);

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
check('layout error shown', (await page.locator('.layout-error').innerText()).includes('Expanded is inside a Column'));
await page.screenshot({ path: '/tmp/pwtest/broken.png' });

check('no console errors', errors.length === 0, errors.join(' | '));
console.log(results.join('\n'));
await browser.close();
if (results.some(r => r.startsWith('FAIL'))) process.exit(1);
