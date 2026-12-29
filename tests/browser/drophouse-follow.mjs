import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5085';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox', '--ignore-certificate-errors'] });
try {
  for (const width of [390, 1440]) {
    const page = await browser.newPage({ viewport: { width, height: 844 }, ignoreHTTPSErrors: true, bypassCSP: true });
    await page.route('**/drophouse/live**', route => route.abort());
    // The isolated interpolation fixture uses a stub, so its document must carry the stub's digest.
    const stub = `const listeners = new Set();
        export const root = new Proxy({}, { set(target, key, value) { target[key] = value; for (const fn of listeners) fn(); return true; } });
        export function effect(fn) { listeners.add(fn); fn(); return () => listeners.delete(fn); }
        export function attribute(plugin) { window.followPlugin = plugin; }`;
    const integrity = 'sha384-' + createHash('sha384').update(stub).digest('base64');
    await page.route('**/drophouse', async route => {
      const response = await route.fetch();
      const body = (await response.text()).replaceAll(/sha384-[A-Za-z0-9+/=]+/g, integrity);
      await route.fulfill({ response, body });
    });
    await page.route('**/datastar.js**', route => route.fulfill({
      contentType: 'text/javascript', headers: { 'access-control-allow-origin': '*' }, body: stub,
    }));
    await page.route('**/drophouse.js', route => route.abort());
    await page.goto(`${base}/drophouse`);
    await page.waitForSelector('[data-svg-interp]');
    await page.evaluate(async () => {
      window.dhRoot = (await import('datastar')).root;
      await import('/drophouse-interp.js');
      window.dhRoot._dhFrame = { rev: 1, marbles: [{ id: 1, floorIndex: 0, x: 86, y: 40, vx: 0, vy: 0, spin: 0, style: 0 }] };
      window.dhRoot._dhFollow = false;
      window.followPlugin.apply({ el: document.querySelector('#dh-house'), rx: () => ({
        source: '_dhFrame', followSignal: '_dhFollow', containerSelector: '[data-dh-index]',
        indexAttr: 'dhIndex', slotSelector: '.dh-m-slot', roomHeight: 280,
      }) });
      window.scrollCalls = [];
      const scroll = window.scrollTo.bind(window);
      window.scrollTo = options => { window.scrollCalls.push(options); scroll(options); };
    });
    await page.evaluate(() => { window.dhRoot._dhFollow = true; });
    await page.waitForFunction(() => window.scrollCalls.length > 0);
    const initial = await page.evaluate(() => window.scrollCalls.length);
    await page.evaluate(() => {
      const frame = window.dhRoot._dhFrame;
      window.dhRoot._dhFrame = { ...frame, rev: frame.rev + 1, marbles: frame.marbles.map(m => ({ ...m, y: m.y + 20 })) };
    });
    await page.waitForTimeout(150);
    assert.equal(await page.evaluate(() => window.scrollCalls.length), initial, 'movement within the floor does not scroll');
    await page.evaluate(() => {
      const frame = window.dhRoot._dhFrame;
      window.dhRoot._dhFrame = { ...frame, rev: frame.rev + 1, marbles: frame.marbles.map(m => ({ ...m, floorIndex: 1 })) };
    });
    await page.waitForFunction(n => window.scrollCalls.length === n + 1, initial);
    const result = await page.evaluate(() => ({
      calls: window.scrollCalls,
      floor: document.querySelector('[data-dh-index="1"]').getBoundingClientRect(),
      height: innerHeight,
    }));
    assert.ok(result.calls.every(call => call.behavior === 'instant'), 'follow snaps instantly');
    assert.ok(Math.abs(result.floor.top + result.floor.height / 2 - result.height / 2) < 2, 'active floor is centred');
    await page.close();
  }
} finally {
  await browser.close();
}
