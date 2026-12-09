// Checks that the demo serves HTTP/2, that a page closes its stream when a link click leaves it, and that more tabs
// than HTTP/1.1's six connections to a site can each hold a live stream. Start the demo first: cd samples/Demo && dotnet run
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1000, height: 700 } });
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);
const percent = async page => {
  const txt = await page.locator('#import-percent').innerText({ timeout: 500 }).catch(() => '');
  const m = txt.match(/(\d+)%/);
  if (m) return Number(m[1]);
  const panel = await page.locator('#import-panel').innerText({ timeout: 500 }).catch(() => '');
  return panel.includes('Imported') ? 100 : null;
};

const page = await context.newPage();
const aborted = [];
page.on('requestfailed', r => { if (r.url().includes('/progress')) aborted.push(r.failure()?.errorText); });
await page.goto(base + '/import');
const protocol = await page.evaluate(() => performance.getEntriesByType('navigation')[0].nextHopProtocol);
check('page arrives over HTTP/2', protocol === 'h2', protocol);

// A link click shows another page as a patch. The import panel leaves the page, so its stream must close.
await page.click('button:has-text("Start import"), button:has-text("Import again")');
await page.waitForTimeout(800);
check('import streams', (await percent(page)) > 0);
await page.click('a[href="/"]');
await page.waitForTimeout(500);
check('link click closes the stream', aborted.length === 1 && aborted[0] === 'net::ERR_ABORTED', aborted.join(', '));
const pages = [page];

// With HTTP/1.1, the seventh tab would wait for one of the six connections that the streams hold.
for (let i = 0; i < 8; i++) {
  const tab = await context.newPage();
  const started = Date.now();
  const loaded = await tab.goto(base + '/import', { timeout: 3000 }).then(() => true, () => false);
  if (!loaded) { check(`tab ${i + 1} loads`, false, 'timed out'); break; }
  await tab.waitForSelector('#import-percent', { timeout: 2000 }).catch(() => {});
  pages.push(tab);
  if (i === 7) check('eighth tab loads', Date.now() - started < 2000, `${Date.now() - started} ms`);
}
const before = await Promise.all(pages.slice(1).map(percent));
await page.waitForTimeout(700);
const after = await Promise.all(pages.slice(1).map(percent));
check('every tab streams progress', after.every((p, i) => p > before[i]), `${before.join(',')} -> ${after.join(',')}`);

console.log(results.join('\n'));
await browser.close();
if (results.some(r => r.startsWith('FAIL'))) process.exit(1);
