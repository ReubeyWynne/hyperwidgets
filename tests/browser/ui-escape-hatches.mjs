import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL;
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
try {
  const context = await browser.newContext({ permissions: ['clipboard-read', 'clipboard-write'] });
  const page = await context.newPage();
  const response = await page.goto(base + '/docs/architecture');
  assert.match(response.headers()['content-security-policy'], /script-src 'nonce-/);
  assert.equal(await page.locator('a[aria-current="page"][href="/docs/architecture"]').count(), 1);
  const copy = page.getByRole('button', { name: 'Copy Markdown' });
  await copy.focus();
  await page.keyboard.press('Enter');
  await page.getByRole('button', { name: 'Copied Markdown' }).waitFor();
  assert.match(await page.evaluate(() => navigator.clipboard.readText()), /Hyper/i);
  console.log('PASS keyboard clipboard and active route under nonce CSP');

  await page.goto(base + '/drophouse');
  const house = page.locator('#dh-house');
  const before = await house.evaluate(el => getComputedStyle(el).getPropertyValue('--dh-paper'));
  const theme = page.getByRole('button', { name: 'Blueprint', exact: true });
  await theme.focus();
  await page.keyboard.press('Enter');
  await page.waitForFunction(() => document.querySelector('#dh-house')?.getAttribute('data-dh-theme') === 'blueprint');
  assert.notEqual(await house.evaluate(el => getComputedStyle(el).getPropertyValue('--dh-paper')), before);
  console.log('PASS keyboard named theme changes tokens');
  await context.close();

  const plain = await browser.newContext({ javaScriptEnabled: false });
  const plainPage = await plain.newPage();
  await plainPage.goto(base + '/docs/architecture');
  assert.equal(await plainPage.locator('a[aria-current="page"][href="/docs/architecture"]').count(), 1);
  assert.ok(await plainPage.getByRole('heading', { name: /architecture/i }).count());
  assert.equal(await plainPage.getByRole('link', { name: 'View .md' }).getAttribute('href'), '/docs/architecture.md');
  await plainPage.goto(base + '/drophouse');
  assert.ok(await plainPage.locator('#dh-house').count());
  console.log('PASS navigation and default theme without script');
  await plain.close();
} finally {
  await browser.close();
}
