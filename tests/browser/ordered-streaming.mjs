import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'http://localhost:5091';
const variants = ['buffered', 'deferred-all', 'chain-10', 'ordered-w4'];
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });

function checkSections(text, count) {
  const ids = Array.from(text.matchAll(/\[end (\d+)\]/g), m => Number(m[1]));
  assert.deepEqual(ids, Array.from({ length: count }, (_, i) => i));
  assert.doesNotMatch(text, /Loading/);
}

async function measure(variant, count) {
  const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
  const session = await page.context().newCDPSession(page);
  await session.send('Performance.enable');
  await session.send('Network.enable');
  await session.send('Network.emulateNetworkConditions', {
    offline: false, latency: 0, downloadThroughput: 512 * 1024, uploadThroughput: -1,
  });
  await page.addInitScript(() => {
    const observe = () => {
      const el = document.getElementById('s0');
      if (el && el.innerText.includes('[end 0000]') && el.getBoundingClientRect().top < innerHeight) {
        performance.mark('first-section-in-viewport');
      } else requestAnimationFrame(observe);
    };
    requestAnimationFrame(observe);
  });
  const timeout = 30000 + count * 20;
  await page.goto(`${base}/article/${variant}?sections=${count}&latency=20`, { timeout });
  await page.waitForFunction(n => document.getElementById('s' + (n - 1))?.innerText.includes('[end ')
    && performance.getEntriesByName('first-section-in-viewport').length, count, { timeout });
  const stats = await page.evaluate(n => {
    let depth = 0;
    for (let el = document.getElementById('s' + (n - 1)); el; el = el.parentElement) depth++;
    return { depth, firstSectionFrameMs: performance.getEntriesByName('first-section-in-viewport')[0].startTime };
  }, count);
  checkSections(await page.locator('body').innerText(), count);
  const { metrics } = await session.send('Performance.getMetrics');
  const metric = name => metrics.find(m => m.name === name).value;
  console.log({ variant, count, ...stats, layoutMs: metric('LayoutDuration') * 1000, nodes: metric('Nodes') });
  await page.close();
}

async function checkNavigation(variant) {
  const url = `${base}/article/${variant}?sections=300&latency=20`;
  const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
  await page.goto(url + '#s150');
  await page.waitForFunction(() => {
    const top = document.getElementById('s150')?.getBoundingClientRect().top;
    return top >= -4 && top < innerHeight && !document.querySelector('template[for]');
  });
  checkSections(await page.locator('body').innerText(), 300);
  await page.close();

  const noScript = await browser.newPage({ javaScriptEnabled: false });
  await noScript.goto(url);
  checkSections(await noScript.locator('body').innerText(), 300);
  await noScript.close();

  const response = await fetch(url, { headers: { 'Datastar-Request': 'true' } });
  assert.equal(response.status, 200);
  const text = await response.text();
  assert.equal(new Set(text.match(/\[end \d{4}\]/g)).size, 300);
  if (variant === 'ordered-w4') {
    assert.match(response.headers.get('content-type'), /text\/html/);
    return;
  }
  assert.match(response.headers.get('content-type'), /text\/event-stream/);
  assert.match(text, /event: datastar-patch-elements/);
  const nav = await browser.newPage();
  await nav.goto(base + '/articles');
  const [patch] = await Promise.all([
    nav.waitForResponse(r => new URL(r.url()).pathname === new URL(url).pathname
      && r.request().headers()['datastar-request'] === 'true' && !r.request().isNavigationRequest()),
    nav.getByRole('link', { name: variant, exact: true }).click(),
  ]);
  assert.match(patch.headers()['content-type'], /text\/event-stream/);
  await nav.waitForFunction(() => document.body.innerText.includes('[end 0299]') && !document.body.innerText.includes('Loading'));
  assert.equal(nav.url(), url);
  assert.equal(await nav.title(), 'A long article');
  checkSections(await nav.locator('body').innerText(), 300);
  await nav.close();
}

try {
  for (const variant of variants) {
    await checkNavigation(variant);
    await measure(variant, 300);
  }
  for (const count of [1000, 3000]) {
    for (const variant of ['chain-10', 'ordered-w16']) await measure(variant, count);
  }
} finally {
  await browser.close();
}
