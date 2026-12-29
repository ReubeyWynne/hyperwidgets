// Run against a fresh Demo with BASE_URL set, for example http://127.0.0.1:5198.
import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
try {
  const page = await browser.newPage({ ignoreHTTPSErrors: true });
  const external = [];
  const failures = [];
  page.on('pageerror', error => failures.push(String(error)));
  await page.route('**/*', route => {
    if (new URL(route.request().url()).origin !== new URL(base).origin) {
      external.push(route.request().url());
      return route.abort();
    }
    return route.continue();
  });
  const runtime = page.waitForResponse(response => /^\/_hyper\/[0-9a-f]{64}\/datastar\.js$/.test(new URL(response.url()).pathname));
  await page.goto(base + '/');
  const response = await runtime;
  assert.equal(response.status(), 200);
  assert.match(response.headers()['cache-control'], /immutable/);
  await page.getByRole('button', { name: 'Increase count' }).click();
  await page.waitForFunction(() => document.querySelectorAll('#counter span.hw-t')[1]?.textContent === '1');
  assert.deepEqual(external, []);
  assert.deepEqual(failures, []);
  console.log('Bundled Datastar loaded locally and patched the counter with third-party requests blocked.');
} finally {
  await browser.close();
}
