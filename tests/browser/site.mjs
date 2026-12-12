import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

// Drives samples/Site end to end and audits WCAG AA pixel contrast, horizontal overflow,
// decoded images, native table markup, and console/page errors at desktop, laptop, and phone widths.
const base = (process.env.BASE_URL ?? 'https://localhost:5085').replace(/\/$/, '');
const skipShowcaseImages = process.env.SKIP_SHOWCASE_IMAGES === '1';
const launchOpts = process.env.CHROME_PATH
  ? { executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] }
  : { args: ['--no-sandbox'] };

const browser = await chromium.launch(launchOpts);
const decoderCtx = await browser.newContext();
const decoderPage = await decoderCtx.newPage();
await decoderPage.setContent('<!doctype html><html><body></body></html>');

const VIEWPORTS = [
  { name: 'desktop', width: 1440, height: 900 },
  { name: 'laptop', width: 1366, height: 768 },
  { name: 'mobile', width: 390, height: 844 },
];

const results = [];
let failures = 0;

function record(ok, name, detail = '') {
  results.push(`${ok ? 'PASS' : 'FAIL'} ${name}${detail ? ' ' + detail : ''}`);
  if (!ok) failures++;
}

async function extractDiagnostics(page) {
  return page.evaluate(() => {
    const vw = window.innerWidth;
    const vh = window.innerHeight;
    const overflow = document.documentElement.scrollWidth > vw;

    const effectiveOpacity = el => {
      let cur = el;
      let op = 1;
      while (cur && cur.nodeType === 1) {
        const cs = getComputedStyle(cur);
        if (cs.display === 'none' || cs.visibility === 'hidden' || cs.visibility === 'collapse') return 0;
        op *= parseFloat(cs.opacity || '1');
        if (op <= 0) return 0;
        cur = cur.parentElement;
      }
      return op;
    };

    const isHiddenAncestor = el => {
      if (el.closest('dialog:not([open])')) return true;
      const pop = el.closest('[popover]');
      if (pop && !pop.matches(':popover-open') && getComputedStyle(pop).display === 'none') return true;
      const details = el.closest('details:not([open])');
      if (details && !el.closest('summary')) return true;
      return false;
    };

    const brokenImages = [];
    for (const img of document.querySelectorAll('img')) {
      if (isHiddenAncestor(img) || effectiveOpacity(img) === 0) continue;
      const rect = img.getBoundingClientRect();
      if (img.loading === 'lazy' && (rect.top >= vh || rect.bottom <= 0)) continue;
      if (!img.complete || img.naturalWidth === 0) {
        brokenImages.push(img.getAttribute('src') || img.id || 'img');
      }
    }

    const canvas = document.createElement('canvas');
    canvas.width = 1;
    canvas.height = 1;
    const ctx = canvas.getContext('2d', { willReadFrequently: true });
    const resolveRgba = (cssColor, extraOp = 1) => {
      ctx.fillStyle = '#010203';
      ctx.fillStyle = String(cssColor);
      ctx.clearRect(0, 0, 1, 1);
      ctx.fillRect(0, 0, 1, 1);
      const [r, g, b, aByte] = ctx.getImageData(0, 0, 1, 1).data;
      const a = Math.max(0, Math.min(1, (aByte / 255) * extraOp));
      return [r, g, b, a];
    };

    const modals = [...document.querySelectorAll('dialog:modal')];
    const activeModal = modals[modals.length - 1] ?? null;
    const root = activeModal ?? document;

    const boxes = [];
    const auditedControls = new Set();

    const addBox = (el, styleEl, labelText, inset = false) => {
      const effOp = effectiveOpacity(styleEl);
      if (effOp < 0.5) return;
      const cs = getComputedStyle(styleEl);
      if (cs.clipPath === 'inset(50%)') return;

      const r = el.getBoundingClientRect();
      if (r.width < 4 || r.height < 4 || r.right <= 0 || r.left >= vw || r.bottom <= 0 || r.top >= vh) return;
      const padX = inset && r.width >= 12 ? 3 : 0;
      const padY = inset && r.height >= 10 ? 2 : 0;
      const x0 = Math.max(0, Math.round(r.left + padX));
      const y0 = Math.max(0, Math.round(r.top + padY));
      const x1 = Math.min(vw, Math.round(r.right - padX));
      const y1 = Math.min(vh, Math.round(r.bottom - padY));
      if (x1 - x0 < 4 || y1 - y0 < 4) return;

      const [fr, fg, fb, fa] = resolveRgba(cs.color, effOp);
      if (fa < 0.5) return;
      boxes.push({
        label: `${el.tagName.toLowerCase()}: ${labelText.replace(/\s+/g, ' ').trim().slice(0, 36)}`,
        fg: [fr, fg, fb, fa],
        fontSize: parseFloat(cs.fontSize || '16'),
        fontWeight: parseInt(cs.fontWeight || '400', 10) || 400,
        x0, y0, x1, y1,
      });
    };

    for (const ctrl of root.querySelectorAll('button, a')) {
      if (ctrl.matches(':disabled') || isHiddenAncestor(ctrl) || effectiveOpacity(ctrl) < 0.5) continue;
      if (ctrl.querySelector('img, picture, h1, h2, h3, h4, p')) continue;
      const visibleSpans = [...ctrl.querySelectorAll('span.hw-t')].filter(s => effectiveOpacity(s) >= 0.5);
      if (visibleSpans.length > 1) continue;
      const text = (ctrl.innerText || ctrl.textContent || '').trim();
      if (!text) continue;
      auditedControls.add(ctrl);
      addBox(ctrl, visibleSpans[0] ?? ctrl, text, true);
    }

    for (const el of root.querySelectorAll('h1, h2, h3, h4, p, summary, label.ui-label, span.hw-t')) {
      if (isHiddenAncestor(el)) continue;
      const ctrlParent = el.closest('button, a');
      if (ctrlParent && auditedControls.has(ctrlParent)) continue;
      if (el.tagName === 'SPAN' && el.closest('h1, h2, h3, h4, p, summary')) continue;
      const text = (el.innerText || el.textContent || '').trim();
      if (!text) continue;
      addBox(el, el, text);
    }

    return { vw, vh, scrollWidth: document.documentElement.scrollWidth, overflow, brokenImages, boxes };
  });
}

async function evaluatePixelContrast(pngBuf, boxes, vw, vh) {
  const b64 = pngBuf.toString('base64');
  return decoderPage.evaluate(async ({ b64Str, boxList, viewW, viewH }) => {
    const bin = atob(b64Str);
    const bytes = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
    const bmp = await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
    const canvas = document.createElement('canvas');
    canvas.width = bmp.width;
    canvas.height = bmp.height;
    const ctx = canvas.getContext('2d', { willReadFrequently: true });
    ctx.drawImage(bmp, 0, 0);
    bmp.close();

    const imgW = canvas.width;
    const imgH = canvas.height;
    const sx = imgW / viewW;
    const sy = imgH / viewH;
    const rgba = ctx.getImageData(0, 0, imgW, imgH).data;

    const lin = c => {
      const s = c / 255;
      return s <= 0.04045 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
    };
    const luma = (r, g, b) => 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
    const ratio = (l1, l2) => (Math.max(l1, l2) + 0.05) / (Math.min(l1, l2) + 0.05);
    const pct = (sorted, q) => {
      if (sorted.length === 0) return 0;
      const idx = (q / 100) * (sorted.length - 1);
      const lo = Math.floor(idx);
      const hi = Math.ceil(idx);
      return lo === hi ? sorted[lo] : sorted[lo] + (idx - lo) * (sorted[hi] - sorted[lo]);
    };

    const failures = [];
    for (const box of boxList) {
      const [fr, fg, fb, fa] = box.fg;
      const px0 = Math.max(0, Math.min(imgW - 2, Math.round(box.x0 * sx)));
      const py0 = Math.max(0, Math.min(imgH - 2, Math.round(box.y0 * sy)));
      const px1 = Math.max(px0 + 2, Math.min(imgW, Math.round(box.x1 * sx)));
      const py1 = Math.max(py0 + 2, Math.min(imgH, Math.round(box.y1 * sy)));
      const fgLuma = luma(fr, fg, fb);

      const boxW = px1 - px0;
      const boxH = py1 - py0;
      const lineH = Math.max(12, Math.round(box.fontSize * 1.4 * sy));
      const rows = Math.max(1, Math.round(boxH / lineH));
      const tileW = Math.max(24, Math.round(box.fontSize * 2.2 * sx));
      const cols = Math.max(1, Math.round(boxW / tileW));

      const tileEstimates = [];
      for (let r = 0; r < rows; r++) {
        const ty0 = py0 + Math.floor((r * boxH) / rows);
        const ty1 = py0 + Math.floor(((r + 1) * boxH) / rows);
        for (let c = 0; c < cols; c++) {
          const tx0 = px0 + Math.floor((c * boxW) / cols);
          const tx1 = px0 + Math.floor(((c + 1) * boxW) / cols);
          if (tx1 - tx0 < 2 || ty1 - ty0 < 2) continue;

          const tileRatios = new Float64Array((tx1 - tx0) * (ty1 - ty0));
          let k = 0;
          for (let y = ty0; y < ty1; y++) {
            for (let x = tx0; x < tx1; x++) {
              const i = (y * imgW + x) * 4;
              const pr = rgba[i], pg = rgba[i + 1], pb = rgba[i + 2];
              const bgL = luma(pr, pg, pb);
              const effFgL = fa < 0.999
                ? luma(Math.round(fa * fr + (1 - fa) * pr), Math.round(fa * fg + (1 - fa) * pg), Math.round(fa * fb + (1 - fa) * pb))
                : fgLuma;
              tileRatios[k++] = ratio(effFgL, bgL);
            }
          }
          tileRatios.sort();
          tileEstimates.push(pct(tileRatios, 80));
        }
      }

      if (tileEstimates.length === 0) continue;
      tileEstimates.sort((a, b) => a - b);
      const med = pct(tileEstimates, 50);
      const worst = tileEstimates[0];
      const isLarge = box.fontSize >= 24 || (box.fontSize >= 18.66 && box.fontWeight >= 700);
      const req = isLarge ? 3.0 : 4.5;
      if (med < req || worst < req * 0.9) {
        failures.push({
          label: box.label,
          fg: [fr, fg, fb],
          fontSize: Math.round(box.fontSize),
          fontWeight: box.fontWeight,
          req,
          med: Number(med.toFixed(2)),
          worst: Number(worst.toFixed(2)),
          box: `${box.x0},${box.y0}..${box.x1},${box.y1}`,
        });
      }
    }
    return { checked: boxList.length, failures };
  }, { b64Str: b64, boxList: boxes, viewW: vw, viewH: vh });
}

async function auditFrame(page, label, errors, { checkImages = true } = {}) {
  await page.evaluate(() => document.fonts.ready);
  await page.evaluate(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))));
  const png = await page.screenshot({ type: 'png', animations: 'disabled' });
  const diag = await extractDiagnostics(page);
  const contrast = await evaluatePixelContrast(png, diag.boxes, diag.vw, diag.vh);

  record(errors.length === 0, `${label}: no page or console errors`, errors.join(' | '));
  record(!diag.overflow, `${label}: no horizontal overflow`, `scrollWidth=${diag.scrollWidth} vw=${diag.vw}`);
  if (checkImages) {
    record(diag.brokenImages.length === 0, `${label}: all images decoded`, diag.brokenImages.join(', '));
  }
  record(
    contrast.checked > 0 && contrast.failures.length === 0,
    `${label}: pixel contrast (${contrast.checked} text boxes)`,
    contrast.failures.map(f => `${f.label} (${f.fontSize}px w${f.fontWeight} ${f.box}) med=${f.med}:1 worst=${f.worst}:1 < ${f.req}:1`).join('; ')
  );
}

const contexts = new Map();
async function getContext(colorScheme, reducedMotion) {
  const key = `${colorScheme}:${reducedMotion}`;
  let ctx = contexts.get(key);
  if (!ctx) {
    ctx = await browser.newContext({ ignoreHTTPSErrors: true, colorScheme, reducedMotion });
    contexts.set(key, ctx);
  }
  return ctx;
}

async function runRoute(vp, colorScheme, path, { reducedMotion = 'no-preference', afterLoad = null, tag = '', checkImages = true } = {}) {
  const ctx = await getContext(colorScheme, reducedMotion);
  const page = await ctx.newPage();
  await page.setViewportSize({ width: vp.width, height: vp.height });
  const errors = [];
  page.on('pageerror', e => errors.push(String(e)));
  page.on('console', m => {
    if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(m.text());
  });
  const label = `${path}${tag ? ' ' + tag : ''} [${vp.name} ${colorScheme}${reducedMotion === 'reduce' ? ' reduced-motion' : ''}]`;
  try {
    const resp = await page.goto(base + path, { waitUntil: 'load' });
    assert.ok(resp && resp.ok(), `HTTP ${resp?.status()} on ${path}`);
    await page.waitForSelector('#app');
    await page.evaluate(async () => {
      const vh = window.innerHeight;
      const eagerOrNear = [...document.images].filter(i =>
        !i.complete && (i.loading !== 'lazy' || i.getBoundingClientRect().top < vh));
      await Promise.all(eagerOrNear.map(i => new Promise(r => { i.onload = r; i.onerror = r; })));
      await document.fonts.ready;
    });
    if (afterLoad) await afterLoad(page);
    await auditFrame(page, label, errors, { checkImages });
  } finally {
    await page.close();
  }
}

async function runFunctionalChecks() {
  const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 800 } });
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', e => errors.push(String(e)));
  page.on('console', m => {
    if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(m.text());
  });

  try {
    // 1. Home workbench: counter patch, region table sort, overlays, scoped theme
    await page.goto(base + '/', { waitUntil: 'load' });
    await page.locator('#playground-counter').waitFor();
    const initialCount = await page.locator('#playground-counter').innerText();
    await page.getByRole('button', { name: 'Increase count' }).click();
    await page.waitForFunction(prev => document.querySelector('#playground-counter')?.innerText !== prev, initialCount);
    record(true, 'functional: home counter patches over SSE');

    await page.getByRole('button', { name: 'Region table', exact: true }).click();
    await page.locator('#site-releases-playground-content table').waitFor();
    await page.locator('#site-releases-playground-content').getByRole('button', { name: 'Size', exact: true }).click();
    await page.waitForFunction(() => {
      const firstRow = document.querySelector('#site-releases-playground-content tbody tr');
      return firstRow?.textContent?.includes('0.1.0-alpha.1');
    });
    record(true, 'functional: home Region table sorts via SSE and emits native table');

    await page.getByRole('button', { name: 'Overlays', exact: true }).click();
    await page.locator('button[command="show-modal"][commandfor="pg-dialog"]').waitFor();
    await page.getByRole('button', { name: 'Scoped theme', exact: true }).click();
    await page.getByText('Warm ruled scope', { exact: true }).waitFor();
    record(true, 'functional: home workbench switches across all four tabs');

    // 2. Kit gallery overlays & table
    await page.goto(base + '/kit', { waitUntil: 'load' });
    await page.getByRole('columnheader', { name: 'Version', exact: true }).waitFor();
    await page.getByRole('button', { name: 'Dialog', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Invite a teammate' });
    await dialog.waitFor();
    await page.getByRole('button', { name: 'Send invite', exact: true }).click();
    await dialog.waitFor({ state: 'hidden' });
    await page.getByText('Last action: Invited').waitFor();
    record(true, 'functional: /kit dialog opens, runs action, and closes');

    // 3. Forms validation & reset
    await page.goto(base + '/forms', { waitUntil: 'load' });
    const tagInput = page.locator('input[name="tag"]');
    await tagInput.fill('0.0.0');
    await page.getByRole('button', { name: 'Submit release', exact: true }).click();
    await page.getByText('Server validation rejected 0.0.0').waitFor();
    await page.getByRole('button', { name: 'Reset', exact: true }).click();
    await page.waitForFunction(() => document.querySelector('input[name="tag"]')?.value === '0.1.0-preview.1');
    await page.getByRole('button', { name: 'Submit release', exact: true }).click();
    await page.getByText('Validated release 0.1.0-preview.1').waitFor();
    record(true, 'functional: /forms server validation, reset, and submission pass');

    // 4. Streams: Deferred SSR, live progress job, keyed todos
    await page.goto(base + '/streams', { waitUntil: 'load' });
    await page.getByText('Streamed after initial HTML shell').waitFor();
    await page.getByRole('button', { name: 'Start job', exact: true }).click();
    await page.getByText(/Imported 1,250 rows/).waitFor({ timeout: 10000 });
    await page.getByPlaceholder('Add a task...').fill('Verify browser SSE append');
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await page.getByText('Verify browser SSE append').waitFor();
    await page.getByRole('button', { name: 'Reset', exact: true }).click();
    record(true, 'functional: /streams Deferred SSR, live Patch.Stream job, and keyed todos pass');

    // 5. Docs navigation & 404
    await page.goto(base + '/docs/regions', { waitUntil: 'load' });
    await page.locator('#site-releases-docs-regions-content table').waitFor();
    record(errors.length === 0, 'functional: zero console or page errors', errors.join(' | '));

    const notFoundPage = await ctx.newPage();
    try {
      const notFoundResp = await notFoundPage.goto(base + '/docs/does-not-exist', { waitUntil: 'load' });
      assert.equal(notFoundResp?.status(), 404);
      record(true, 'functional: /docs renders embedded Region and returns 404 for unknown slug');
    } finally {
      await notFoundPage.close();
    }
  } finally {
    await ctx.close();
  }
}

try {
  await runFunctionalChecks();

  const routes = ['/', '/kit', '/forms', '/streams', '/benchmarks', '/docs/layout', '/docs/kit', '/docs/regions', '/docs/hyper-ui-api'];
  for (const vp of VIEWPORTS) {
    for (const scheme of ['light', 'dark']) {
      for (const path of routes) {
        await runRoute(vp, scheme, path, {
          checkImages: !(skipShowcaseImages && path === '/benchmarks'),
        });
      }
    }
  }

  for (const vp of [VIEWPORTS[0], VIEWPORTS[2]]) {
    for (const scheme of ['light', 'dark']) {
      await runRoute(vp, scheme, '/kit', {
        tag: 'dialog-open',
        afterLoad: async page => {
          await page.click('button[command=show-modal][commandfor=kit-dialog]');
          await page.waitForTimeout(150);
        },
      });
      await runRoute(vp, scheme, '/kit', {
        tag: 'menu-open',
        afterLoad: async page => {
          await page.click('button[commandfor=kit-menu]');
          await page.waitForTimeout(150);
        },
      });
    }
    await runRoute(vp, 'light', '/', { reducedMotion: 'reduce' });
    await runRoute(vp, 'light', '/kit', { reducedMotion: 'reduce' });
  }
} finally {
  for (const ctx of contexts.values()) await ctx.close();
  await decoderCtx.close();
  await browser.close();
}

console.log(results.join('\n'));
if (failures > 0) process.exit(1);
