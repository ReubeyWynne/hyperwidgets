import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1000, height: 700 } });
const errors = [];
page.on('pageerror', e => errors.push(String(e)));
// Chrome requests /favicon.ico, which the demo doesn't serve. The console message names the URL only in its location.
page.on('console', m => { if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(m.text()); });
const progressRequests = [];
page.on('request', r => { if (r.url().includes('/progress')) progressRequests.push(r.url()); });
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);
const percent = async () => {
  const t = await page.locator('#import-percent').innerText().catch(() => '');
  const m = t.match(/(\d+)%/);
  return m ? Number(m[1]) : null;
};

await page.goto(base + '/import');
check('idle panel', (await page.locator('#import-panel').innerText()).includes('No import has run yet'));

await page.click('button:has-text("Start import")');
await page.waitForTimeout(1000);
const p1 = await percent();
await page.waitForTimeout(500);
const p2 = await percent();
check('progress streams', p1 > 0 && p2 > p1, `${p1} -> ${p2}`);
check('one progress stream', progressRequests.length === 1, String(progressRequests.length));
check('start button gone while running', (await page.locator('button:has-text("Start import")').count()) === 0);

progressRequests.length = 0;
await page.reload();
await page.waitForTimeout(800);
const p3 = await percent();
check('reload reconnects', p3 > p2 && progressRequests.length === 1, `${p3}, requests ${progressRequests.length}`);

await page.click('button:has-text("Cancel")');
await page.waitForTimeout(300);
const text = await page.locator('#import-panel').innerText();
check('cancelled', /Cancelled at \d+%/.test(text), text.replace(/\n/g, ' | '));
await page.waitForTimeout(600);
check('stays cancelled', (await page.locator('#import-panel').innerText()) === text);
await page.screenshot({ path: '/tmp/pwtest/import-cancelled.png' });

progressRequests.length = 0;
await page.click('button:has-text("Import again")');
await page.waitForTimeout(2000);
await page.screenshot({ path: '/tmp/pwtest/import-running.png' });
await page.waitForTimeout(3500);
const done = await page.locator('#import-panel').innerText();
check('completes', done.includes('Imported 1,250 rows'), done.replace(/\n/g, ' | '));
check('one stream for the run', progressRequests.length === 1, String(progressRequests.length));

check('no console errors', errors.length === 0, errors.join(' | '));
console.log(results.join('\n'));
await browser.close();
