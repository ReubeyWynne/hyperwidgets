import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5085';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox', '--ignore-certificate-errors'] });
try {
  const context = await browser.newContext({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true, ignoreHTTPSErrors: true });
  const page = await context.newPage();
  await page.goto(`${base}/drophouse`);
  await page.getByRole('button', { name: /Bolt on Floor 4/ }).click();
  await page.waitForSelector('#dh-floor-4 [data-dh-owned]');
  const viewer = await browser.newPage({ viewport: { width: 390, height: 844 }, ignoreHTTPSErrors: true });
  await viewer.goto(`${base}/drophouse`);
  await viewer.waitForSelector('#dh-floor-4');
  const part = page.locator('#dh-floor-4 [data-dh-owned]').first();
  const handle = part.locator('[data-dh-rotate]');
  await handle.scrollIntoViewIfNeeded();
  const box = await handle.boundingBox();
  const before = await part.getAttribute('transform');
  const cdp = await context.newCDPSession(page);
  const x = box.x + box.width / 2, y = box.y + box.height / 2;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: x + 1, y: y + 1 }] });
  assert.equal(await page.locator('[data-dh-preview]').count(), 0, 'subthreshold movement does not change the pose');
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: x + 4, y: y + 5 }] });
  const after = await page.locator('[data-dh-preview]').getAttribute('transform');
  const angle = value => Number(/rotate\(([-.\d]+)/.exec(value)[1]);
  assert.ok(Math.abs(angle(after) - angle(before)) < 25, `rotation starts at its grab angle: ${before} -> ${after}`);
  await viewer.getByRole('button', { name: /Bolt on Floor 5/ }).evaluate(button => button.click());
  await page.waitForSelector('#dh-floor-5');
  assert.equal(await page.locator('[data-dh-preview]').getAttribute('transform'), after, 'preview survives an unrelated streamed floor update');
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForFunction(() => !document.querySelector('[data-dh-preview]'));
  await page.route('**/drophouse/part/move', route => route.abort());
  const partBox = await part.boundingBox();
  const px = partBox.x + partBox.width / 2, py = partBox.y + partBox.height / 2;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: px, y: py }] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: px + 20, y: py + 10 }] });
  await page.waitForSelector('[data-dh-preview]');
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await page.waitForFunction(() => !document.querySelector('[data-dh-preview]'), null, { timeout: 2500 });
  await viewer.close();
  await context.close();
} finally {
  await browser.close();
}
