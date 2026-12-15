// Loads the long article from the benchmark server in Chromium and checks how each streaming variant behaves for a
// reader: a fragment link into the middle of the article, a document load with scripts off, and a Datastar navigation.
// Start the server first: cd Benchmarks && dotnet run -c Release -- serve http://localhost:5091
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'http://localhost:5091';
const sections = 300;
const query = `sections=${sections}&latency=20`;
const variants = ['buffered', 'deferred-all', 'chain-10', 'ordered-w4'];
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/opt/pw-browsers/chromium', args: ['--no-sandbox'] });

const inView = (page, id) => page.evaluate(id => {
  const el = document.getElementById(id);
  if (!el) return 'missing';
  const r = el.getBoundingClientRect();
  return r.top >= -4 && r.top < innerHeight ? 'in view' : `off screen (top ${Math.round(r.top)}px)`;
}, id);
const present = page => page.evaluate(() => (document.body.innerText.match(/\[end \d{4}\]/g) ?? []).length);

for (const variant of variants) {
  const url = `${base}/article/${variant}?${query}`;
  const row = { variant };

  // Scripts on, fragment into the middle of the article. Wait for the whole article, then see where the page is.
  {
    const context = await browser.newContext({ viewport: { width: 1000, height: 700 } });
    const page = await context.newPage();
    const start = Date.now();
    await page.goto(`${url}#s150`, { waitUntil: 'commit' });
    await page.waitForFunction(n => (document.body?.innerText.match(/\[end \d{4}\]/g) ?? []).length >= n && !document.querySelector('template[for]'), sections, { timeout: 30000 });
    row.loadMs = Date.now() - start;
    row.fragmentAfterLoad = await inView(page, 's150');
    row.sectionsWithScripts = await present(page);
    await context.close();
  }

  // Scripts off: a streamed section sits in a template that only the browser's own support, or hyper.js, can move.
  {
    const context = await browser.newContext({ javaScriptEnabled: false, viewport: { width: 1000, height: 700 } });
    const page = await context.newPage();
    await page.goto(url, { waitUntil: 'load', timeout: 60000 });
    row.sectionsWithoutScripts = await present(page);
    row.placeholdersWithoutScripts = await page.evaluate(() => (document.body.innerText.match(/Loading/g) ?? []).length);
    await context.close();
  }

  // A Datastar navigation asks for the same URL with a header and receives element events.
  {
    const response = await fetch(url, { headers: { 'Datastar-Request': 'true' } });
    const text = await response.text();
    const events = (text.match(/event: datastar-patch-elements/g) ?? []).length;
    row.datastarEvents = events;
    row.datastarSections = (text.match(/\[end \d{4}\]/g) ?? []).length;
  }
  
  // A click on a link from another page is a real Datastar navigation: the article replaces the page's app element.
  if (variant !== 'ordered-w4') {
    const context = await browser.newContext({ viewport: { width: 1000, height: 700 } });
    const page = await context.newPage();
    await page.goto(`${base}/articles`);
    await page.getByRole('link', { name: variant, exact: true }).click();
    await page.waitForFunction(n => (document.body.innerText.match(/\[end \d{4}\]/g) ?? []).length >= n, sections, { timeout: 30000 });
    row.datastarNavigation = {
      sections: await present(page),
      placeholders: await page.evaluate(() => (document.body.innerText.match(/Loading/g) ?? []).length),
      url: new URL(page.url()).pathname,
      title: await page.title(),
    };
    await context.close();
  }
  console.log(JSON.stringify(row));
}
await browser.close();
