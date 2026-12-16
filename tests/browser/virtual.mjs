import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
const errors = [], requests = [];
let delay = 0, fail = false;
page.on('pageerror', error => errors.push(error.message));
await page.route('**/virtual/range?*', async route => {
  const query = new URL(route.request().url()).searchParams;
  requests.push(Number(query.get('first')));
  if (fail) {
    fail = false;
    return route.fulfill({ status: 503, body: '' });
  }
  if (delay) await page.waitForTimeout(delay);
  await route.continue();
});

async function jump(index) {
  await page.locator('#vscroll').evaluate((el, i) => el.scrollTop = i * 48, index);
}

async function verify(index) {
  await page.waitForFunction(i => {
    const row = document.querySelector('#vwin > [data-vi="' + i + '"]');
    const list = document.getElementById('vwin');
    return row && !list.hasAttribute('aria-busy');
  }, index, { timeout: 8000 });
  const state = await page.locator('#vscroll').evaluate(el => {
    const rows = [...el.querySelectorAll('#vwin > [data-vi]')];
    const box = el.getBoundingClientRect();
    return {
      height: el.scrollHeight,
      indices: rows.map(row => Number(row.dataset.vi)),
      covered: rows[0].getBoundingClientRect().top <= box.top + 1 && rows.at(-1).getBoundingClientRect().bottom >= box.bottom - 1,
    };
  });
  assert.equal(state.height, 100000 * 48);
  assert.ok(state.covered, 'viewport has a gap at ' + index);
  assert.ok(state.indices.length <= 150);
  assert.ok(state.indices.every((n, k) => n === state.indices[0] + k));
}

try {
  await page.goto(base + '/virtual');
  await page.waitForTimeout(300);
  await verify(0);
  assert.equal(requests.length, 0);
  await page.locator('#star-10').focus();
  await jump(6);
  await page.waitForTimeout(100);
  assert.equal(await page.evaluate(() => document.activeElement.id), 'star-10');

  delay = 1800;
  await jump(4000);
  await verify(4000);
  assert.deepEqual(requests, [3980]);
  assert.equal(await page.evaluate(() => document.activeElement.id), 'vwin');
  delay = 0;
  await jump(4050);
  await verify(4050);
  const before = requests.length;
  await jump(4010);
  await verify(4010);
  // A fast jump back may prefetch rows behind the view, because the list loads ahead in the direction of travel. No request
  // may ask for the rows in view, which the cache already holds.
  assert.ok(requests.slice(before).every(n => n + 128 <= 4010 || n >= 4030), 'a cached jump asked for visible rows: ' + requests.slice(before));
  await page.locator('#star-4010').click();
  await page.getByText('Stars: 1', { exact: true }).waitFor({ timeout: 3000 });

  delay = 500;
  await jump(2000);
  await page.waitForTimeout(100);
  await jump(8000);
  await verify(8000);
  assert.equal(await page.locator('#star-2000').count(), 0);
  delay = 0;
  await jump(99999);
  await verify(99999);
  fail = true;
  await jump(20000);
  await page.getByRole('button', { name: 'Retry loading rows' }).click();
  await verify(20000);
  await page.reload();
  await page.waitForTimeout(200);
  const previous = requests.length;
  await page.locator('#vscroll').evaluate(el => {
    el.style.cssText += ';height:2200px!important;min-height:2200px!important;max-height:none!important';
  });
  await verify(45);
  assert.ok(requests.length > previous, 'resizing needs more rows without a scroll event');

  await page.reload();
  await page.waitForTimeout(300);
  delay = 100;
  const sample = await page.evaluate(() => new Promise(resolve => {
    const viewport = document.querySelector('#vscroll');
    const { left, top, height } = viewport.getBoundingClientRect();
    let frames = 0, blank = 0, max = 0;
    const times = [];
    function step(time) {
      times.push(time);
      max = Math.max(max, document.querySelectorAll('#vwin > [data-vi]').length);
      if (!document.elementFromPoint(left + 10, top + height / 2)?.closest('[data-vi]')) blank++;
      if (++frames === 240) {
        const intervals = times.slice(1).map((t, i) => t - times[i]).sort((a, b) => a - b);
        const p95 = intervals[Math.ceil(intervals.length * 0.95) - 1];
        return resolve({ frames, blank, max, p95ms: Number(p95.toFixed(2)) });
      }
      viewport.scrollTop += 96;
      requestAnimationFrame(step);
    }
    requestAnimationFrame(step);
  }));
  console.log('100 ms scroll sample', sample);
  assert.ok(sample.max <= 150 && sample.blank < 3);
  await verify(478);
  delay = 0;
  await page.goto(base + '/virtual?Mode=messages');
  await page.waitForSelector('#vwin[data-ui-virtual-sizing="measured"]');
  const scroll = page.locator('#vscroll');
  const settle = () => page.evaluate(async () => {
    for (let i = 0; i < 5; i++) await new Promise(requestAnimationFrame);
  });
  const anchor = () => scroll.evaluate(el => {
    const { top } = el.getBoundingClientRect();
    const rows = [...el.querySelectorAll('#vwin > [data-vi]')];
    const row = rows.find(r => r.getBoundingClientRect().bottom > top + 1);
    return { index: Number(row.dataset.vi), y: row.getBoundingClientRect().top - top, count: rows.length };
  });
  await settle();
  await scroll.evaluate(el => { el.scrollTop = 3200000; });
  await page.waitForFunction(() => [...document.querySelectorAll('#vwin > [data-vi]')].some(r => +r.dataset.vi > 39000));
  await settle();
  const initial = await anchor();
  assert.ok(initial.count <= 150);
  const preceding = page.locator('#vwin > [data-vi="' + (initial.index - 2) + '"]');
  await preceding.evaluate(row => { row.style.paddingBottom = '137px'; });
  await settle();
  const expanded = await anchor();
  assert.equal(expanded.index, initial.index);
  assert.ok(Math.abs(expanded.y - initial.y) <= 1);
  await preceding.evaluate(row => { row.style.paddingBottom = ''; });
  await settle();
  assert.ok(Math.abs((await anchor()).y - initial.y) <= 1);
  await page.setViewportSize({ width: 390, height: 844 });
  await settle();
  const narrow = await anchor();
  assert.equal(narrow.index, initial.index);
  assert.ok(Math.abs(narrow.y - initial.y) <= 1);
  assert.ok(await scroll.evaluate(el => new Set([...el.querySelectorAll('#vwin > [data-vi]')].map(r => r.offsetHeight)).size > 1));
  await scroll.evaluate(el => { el.scrollTop = el.scrollHeight; });
  await page.waitForSelector('#vwin > [data-vi="99999"]');
  await settle();
  await scroll.evaluate(el => { el.scrollTop = 0; });
  await page.waitForSelector('#vwin > [data-vi="0"]');
  await settle();
  assert.equal((await anchor()).index, 0);
  console.log('Measured rows before expansion, after expansion and on mobile', initial, expanded, narrow);
  assert.deepEqual(errors, []);
  console.log('Virtual column checks passed', requests);
} finally {
  await browser.close();
}
