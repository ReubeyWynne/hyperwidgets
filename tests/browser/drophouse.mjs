import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { chromium } from 'playwright-core';

const base = (process.env.BASE_URL ?? 'https://localhost:5085').replace(/\/$/, '');
const shotsDir = process.env.SHOTS ?? '';
const launchOpts = {
  ...(process.env.CHROME_PATH ? { executablePath: process.env.CHROME_PATH } : { executablePath: '/usr/bin/google-chrome' }),
  args: ['--no-sandbox', '--ignore-certificate-errors'],
};

const browser = await chromium.launch(launchOpts);
const failures = [];
const check = (ok, label, detail = '') => {
  console.log(`${ok ? 'PASS' : 'FAIL'} ${label}${detail ? ' — ' + detail : ''}`);
  if (!ok) failures.push(`${label}: ${detail}`);
};

try {
  // Tab 1: Desktop (1440x900)
  const ctx1 = await browser.newContext({ viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
  const page1 = await ctx1.newPage();
  const errors1 = [];
  page1.on('pageerror', (e) => errors1.push(e.message));
  page1.on('console', (m) => { if (m.type() === 'error') errors1.push(m.text()); });

  await page1.goto(`${base}/drophouse`, { waitUntil: 'load' });
  await page1.waitForSelector('#dh-house[data-sfx][data-svg-interp][data-svg-drag][data-drop-house-fx]');
  await page1.waitForSelector('.dh-m-slot:not([hidden])', { timeout: 5000 });

  const deskOverflow = await page1.evaluate(() => ({
    scrollW: document.documentElement.scrollWidth,
    innerW: window.innerWidth,
  }));
  check(deskOverflow.scrollW <= deskOverflow.innerW, 'desktop no horizontal overflow', `${deskOverflow.scrollW} <= ${deskOverflow.innerW}`);

  // Verify live marble moves via Patch.Signals(_dhFrame) + Datastar effect().
  const marbleA = await page1.locator('.dh-m-slot:not([hidden])').first().getAttribute('transform');
  await page1.waitForTimeout(450);
  const marbleB = await page1.locator('.dh-m-slot:not([hidden])').first().getAttribute('transform');
  check(marbleA !== marbleB, 'live SSE marble moves', `${marbleA} -> ${marbleB}`);

  // Tab 2: Phone (390x844) connected to the same live tower.
  const ctx2 = await browser.newContext({ viewport: { width: 390, height: 844 }, ignoreHTTPSErrors: true });
  const page2 = await ctx2.newPage();
  const errors2 = [];
  page2.on('pageerror', (e) => errors2.push(e.message));
  page2.on('console', (m) => { if (m.type() === 'error') errors2.push(m.text()); });

  await page2.goto(`${base}/drophouse`, { waitUntil: 'load' });
  await page2.waitForSelector('#dh-house');
  await page2.waitForTimeout(250);

  const phoneOverflow = await page2.evaluate(() => ({
    scrollW: document.documentElement.scrollWidth,
    innerW: window.innerWidth,
  }));
  check(phoneOverflow.scrollW <= phoneOverflow.innerW, 'phone no horizontal overflow', `${phoneOverflow.scrollW} <= ${phoneOverflow.innerW}`);

  // Tab 1 claims Floor 4 ("Bolt on Floor 4"), adds a Bumper, rotates it via Hyper +15° button, and drags it.
  await page1.getByRole('button', { name: /Bolt on Floor 4/i }).click();
  await page1.waitForSelector('#dh-floor-4', { timeout: 5000 });
  check(true, 'tab 1 claimed Floor 4');

  // Assert Tab 2 receives Floor 4 live over SSE!
  await page2.waitForSelector('#dh-floor-4', { timeout: 5000 });
  check(true, 'tab 2 received Floor 4 live over SSE');

  // Tab 1 adds a Bumper (which also selects it via signals).
  const initialCount = await page1.locator('#dh-floor-4 [data-dh-part]').count();
  await page1.getByRole('button', { name: 'Add Bumper to your floor' }).click();
  await page1.waitForFunction(
    (expected) => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === expected,
    initialCount + 1,
    { timeout: 5000 },
  );
  check(true, 'tab 1 added Bumper on Floor 4');

  // Tab 2 receives the new Bumper live over SSE!
  await page2.waitForFunction(
    (expected) => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === expected,
    initialCount + 1,
    { timeout: 5000 },
  );
  check(true, 'tab 2 received Bumper live over SSE');

  // Tab 1 clicks Hyper's +15° button on the selected Bumper.
  const rotBtn = page1.getByRole('button', { name: 'Rotate selected part right 15 degrees' });
  await rotBtn.waitFor({ state: 'visible', timeout: 5000 });
  const beforeRot = await page1.locator('#dh-floor-4 [data-dh-part]').last().getAttribute('transform');
  await rotBtn.click();
  await page1.waitForTimeout(300);
  const afterRot = await page1.locator('#dh-floor-4 [data-dh-part]').last().getAttribute('transform');
  check(beforeRot !== afterRot, 'Hyper +15° button rotates selected part', `${beforeRot} -> ${afterRot}`);

  // Tab 1 adds a Flipper and drags it slightly on the SVG canvas.
  await page1.getByRole('button', { name: 'Add Flipper to your floor' }).click();
  await page1.waitForFunction(
    (expected) => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === expected,
    initialCount + 2,
    { timeout: 5000 },
  );
  const dragTarget = page1.locator('#dh-floor-4 [data-dh-part]').last();
  const box = await dragTarget.boundingBox();
  if (box) {
    const beforeDrag = await dragTarget.getAttribute('transform');
    await page1.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    await page1.mouse.down();
    await page1.mouse.move(box.x + box.width / 2 + 28, box.y + box.height / 2 + 12, { steps: 5 });
    await page1.mouse.up();
    await page1.waitForTimeout(300);
    const afterDrag = await dragTarget.getAttribute('transform');
    check(beforeDrag !== afterDrag, 'SVG drag moves owned part', `${beforeDrag} -> ${afterDrag}`);
  }

  // Tab 2 pokes a Fan on seeded Floor 2 via the pure Hyper CoordinateSpace overlay button!
  const fanBtn = page2.getByRole('button', { name: /Boost fan on floor 2/i });
  await fanBtn.waitFor({ state: 'visible', timeout: 5000 });
  await fanBtn.click();
  await page2.waitForSelector('[data-dh-index="1"] [data-dh-pop].dh-pop', { timeout: 5000 });
  const burstPos = await page2.evaluate(() => {
    const svg = document.querySelector('[data-dh-index="1"] [data-dh-scene] svg');
    const inner = svg?.querySelector('[data-dh-pop].dh-pop');
    if (!svg || !inner) return null;
    const sr = svg.getBoundingClientRect();
    const br = inner.getBoundingClientRect();
    return {
      cx: Math.round(br.left + br.width / 2 - sr.left),
      cy: Math.round(br.top + br.height / 2 - sr.top),
      svgW: Math.round(sr.width),
      svgH: Math.round(sr.height),
      outerTransform: inner.parentElement?.getAttribute('transform') || '',
    };
  });
  check(
    Boolean(burstPos && burstPos.cx > 40 && burstPos.cy > 30 && burstPos.cx < burstPos.svgW && burstPos.cy < burstPos.svgH),
    'SFX burst renders inside floor at hit position',
    JSON.stringify(burstPos),
  );
  await page2.waitForTimeout(200);
  check(true, 'tab 2 poked Floor 2 fan via Hyper CoordinateSpace button');

  // Tab 1 adds each new part kind, and tab 2 sees them live.
  for (const [label, kind] of [['Peg', 'Peg'], ['Spring', 'Springboard'], ['Belt', 'Conveyor'], ['Magnet', 'Magnet']]) {
    const before = await page1.locator('#dh-floor-4 [data-dh-part]').count();
    await page1.getByRole('button', { name: `Add ${label} to your floor` }).click();
    await page1.waitForFunction((n) => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === n, before + 1, { timeout: 5000 });
    await page2.waitForSelector(`#dh-floor-4 [data-dh-kind="${kind}"]`, { timeout: 5000 });
    check(true, `${kind} added on Floor 4 and shown in tab 2`);
  }

  // Verify swappable Hyper themes and persistence across reload.
  const scrapbookBg = await page1.locator('#dh-house').evaluate((el) => getComputedStyle(el).backgroundColor);
  await page1.getByRole('button', { name: 'Blueprint', exact: true }).click();
  await page1.waitForSelector('#dh-house.hw-t-dh-blueprint', { timeout: 3000 });
  const blueprintBg = await page1.locator('#dh-house').evaluate((el) => getComputedStyle(el).backgroundColor);
  check(scrapbookBg !== blueprintBg, 'Blueprint theme swaps #dh-house background', `${scrapbookBg} -> ${blueprintBg}`);

  await page1.getByRole('button', { name: 'Arcade', exact: true }).click();
  await page1.waitForSelector('#dh-house.hw-t-dh-arcade', { timeout: 3000 });
  check(true, 'Arcade theme activates hw-t-dh-arcade');

  await page1.getByRole('button', { name: 'Greenhouse', exact: true }).click();
  await page1.waitForSelector('#dh-house.hw-t-dh-greenhouse', { timeout: 3000 });
  await page1.waitForTimeout(150);
  await page1.reload({ waitUntil: 'load' });
  await page1.waitForSelector('#dh-house.hw-t-dh-greenhouse', { timeout: 5000 });
  check(true, 'Greenhouse theme persists across reload');

  await page1.getByRole('button', { name: 'Scrapbook', exact: true }).click();
  await page1.waitForFunction(() => document.querySelector('#dh-house')?.getAttribute('data-dh-theme') === 'scrapbook', { timeout: 3000 });
  const themeBarOverflow = await page2.evaluate(() => ({
    scrollW: document.documentElement.scrollWidth,
    innerW: window.innerWidth,
  }));
  check(themeBarOverflow.scrollW <= themeBarOverflow.innerW, 'phone theme bar no horizontal overflow', `${themeBarOverflow.scrollW} <= ${themeBarOverflow.innerW}`);

  // Capture screenshots (desktop full page + phone full page).
  if (shotsDir) {
    fs.mkdirSync(shotsDir, { recursive: true });
    await page1.evaluate(() => window.scrollTo(0, 0));
    await page1.waitForTimeout(150);
    await page1.screenshot({ path: path.join(shotsDir, 'drophouse-desktop.png'), fullPage: true });
    await page2.evaluate(() => window.scrollTo(0, 0));
    await page2.waitForTimeout(150);
    await page2.screenshot({ path: path.join(shotsDir, 'drophouse-phone.png'), fullPage: true });
  }

  // Filter out expected self-signed cert warnings if any; flag JS/page errors.
  check(errors1.length === 0, 'tab 1 zero console/page errors', errors1.join(' | '));
  check(errors2.length === 0, 'tab 2 zero console/page errors', errors2.join(' | '));

  // Verify /showcase lists Drop House link cleanly.
  await page1.goto(`${base}/showcase`, { waitUntil: 'load' });
  const linkVisible = await page1.getByRole('link', { name: 'Open Drop House' }).isVisible();
  check(linkVisible, '/showcase links to Drop House');

  await ctx1.close();
  await ctx2.close();
} finally {
  await browser.close();
}

assert.equal(failures.length, 0, `Drop House browser checks failed:\n${failures.join('\n')}`);
