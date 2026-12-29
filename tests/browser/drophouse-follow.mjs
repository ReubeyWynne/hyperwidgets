import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5085';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox', '--ignore-certificate-errors'] });
try {
  for (const width of [390, 1440]) {
    const page = await browser.newPage({ viewport: { width, height: 844 }, ignoreHTTPSErrors: true });
    await page.route('**/drophouse/live**', route => route.abort());
    await page.goto(`${base}/drophouse`);
    await page.waitForSelector('[data-svg-interp]');
    await page.evaluate(async () => {
      window.dhRoot = (await import('datastar')).root;
      window.scrollCalls = [];
      const scroll = window.scrollTo.bind(window);
      window.scrollTo = options => { window.scrollCalls.push(options); scroll(options); };
    });
    await page.getByRole('button', { name: 'Follow', exact: true }).click();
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
