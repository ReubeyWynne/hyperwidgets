import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

// Audits rendered WCAG pixel contrast, horizontal overflow, broken images, and console/page errors
// across Demo routes, light/dark modes, interactive overlays, and reduced motion.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const launchOpts = process.env.CHROME_PATH
  ? { executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] }
  : {};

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
        if (cur.tagName === 'DETAILS' && !cur.open) {
          // Only summary stays visible inside closed details.
        }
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
      const text = (ctrl.innerText ?? ctrl.textContent ?? '').trim();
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

async function auditFrame(page, label, errors) {
  await page.evaluate(() => document.fonts.ready);
  await page.evaluate(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))));
  const png = await page.screenshot({ type: 'png', animations: 'disabled' });
  const diag = await extractDiagnostics(page);
  const contrast = await evaluatePixelContrast(png, diag.boxes, diag.vw, diag.vh);

  record(errors.length === 0, `${label}: no page or console errors`, errors.join(' | '));
  record(!diag.overflow, `${label}: no horizontal overflow`, `scrollWidth=${diag.scrollWidth} vw=${diag.vw}`);
  record(diag.brokenImages.length === 0, `${label}: all images decoded`, diag.brokenImages.join(', '));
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

async function runRoute(vp, colorScheme, path, { reducedMotion = 'no-preference', afterLoad = null, tag = '' } = {}) {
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
      await Promise.all([...document.images].filter(i => !i.complete).map(i => new Promise(r => { i.onload = r; i.onerror = r; })));
      await document.fonts.ready;
    });
    if (afterLoad) await afterLoad(page);
    await auditFrame(page, label, errors);
  } finally {
    await page.close();
  }
}

async function checkSummary(vp, scheme) {
  const ctx = await getContext(scheme, 'reduce');
  const page = await ctx.newPage();
  const errors = [];
  page.on('pageerror', e => errors.push(String(e)));
  await page.setViewportSize({ width: vp.width, height: vp.height });
  const summary = page.locator('#streams-deferred-summary');
  const label = 'Deferred summary ' + vp.name + ' ' + scheme;
  try {
    await page.route('**/streams', async route => {
      const response = await route.fetch();
      const [shell, content] = (await response.text()).split('<template for="streams-deferred-summary">');
      assert.ok(content, 'the response must stream the summary');
      await route.fulfill({ response, body: shell + '</body></html>' });
    }, { times: 1 });
    await page.goto(base + '/streams');
    await summary.scrollIntoViewIfNeeded();
    assert.equal(await summary.getAttribute('aria-busy'), 'true');
    assert.equal(await summary.locator('[inert][aria-hidden="true"] .hw-placeholder-text').count(), 2);
    assert.equal(await summary.locator('button,a,input,img').count(), 0);
    await auditFrame(page, label + ' loading', errors);
    const loading = await summary.boundingBox();
    await page.reload();
    await summary.scrollIntoViewIfNeeded();
    assert.equal(await summary.getAttribute('aria-busy'), null);
    assert.equal(await summary.locator('[inert],.hw-placeholder-text').count(), 0);
    assert.match(await summary.innerText(), /Streamed after initial HTML shell/);
    await auditFrame(page, label + ' loaded', errors);
    const loaded = await summary.boundingBox();
    record(Math.abs(loading.height - loaded.height) <= 32, label + ' height', loading.height + ' -> ' + loaded.height);
  } finally {
    await page.close();
  }
}

async function captureRail(page, name) {
  if (process.env.RAIL_SHOTS) {
    await page.screenshot({ path: `${process.env.RAIL_SHOTS}/${name}.png` });
  }
}

async function checkCssContract(page) {
  const values = await page.evaluate(() => {
    const part = name => document.querySelector('[data-hw-part="' + name + '"]');
    const bar = part('app-shell-bar');
    const nav = part('app-shell-navigation');
    const dialog = document.querySelector('#site-settings[data-hw="dialog"]');
    const style = document.createElement('style');
    style.textContent = `@layer hw.app {
      [data-hw-part="app-shell-bar"] { --hw-shell-bar-gap: 9px; --hw-shell-bar-padding: 7px }
      [data-hw-part="app-shell-actions"] { --hw-shell-actions-gap: 11px }
      [data-hw="app-shell"] { --hw-shell-nav-width: 211px }
      [data-hw-part="app-shell-navigation"] { --hw-shell-drawer-width: 211px }
      #site-settings { --hw-dialog-width: 300px; --hw-dialog-padding: 3px }
    }`;
    document.head.append(style);
    try {
      return [
        getComputedStyle(bar).columnGap,
        getComputedStyle(bar).paddingInlineStart,
        getComputedStyle(part('app-shell-actions')).columnGap,
        getComputedStyle(nav).width,
        getComputedStyle(dialog).width,
        getComputedStyle(dialog.querySelector('[data-hw-part="dialog-body"]')).paddingInlineStart,
      ];
    } finally {
      style.remove();
    }
  });
  assert.deepEqual(values, ['9px', '7px', '11px', '211px', '300px', '3px']);
}

async function checkSettings(vp) {
  const touch = vp.name === 'mobile';
  const page = await browser.newPage({ viewport: { width: vp.width, height: vp.height }, colorScheme: 'light', hasTouch: touch });
  page.setDefaultTimeout(5000);
  const dialog = page.locator('#site-settings');
  const section = dialog.getByLabel('Theme section');
  const footer = dialog.locator('[data-hw-part="dialog-actions"]');
  const showCode = async () => {
    await footer.getByRole('button', { name: 'Show C#' }).click();
    await dialog.locator('.site-skin-code[data-ready]').waitFor();
  };
  const back = () => footer.getByRole('button', { name: 'Back to editor' }).click();
  const open = async () => {
    const trigger = page.getByRole('button', { name: 'Open settings' });
    assert.equal((await trigger.innerText()).trim(), '');
    await trigger.click();
    await dialog.locator('[data-section]:visible').first().waitFor();
  };
  try {
    await page.goto(base + '/');
    await page.evaluate(() => localStorage.setItem('site-skin', JSON.stringify({
      vars: { '--ui-site-hero-ratio': '5 / 2' },
    })));
    await page.goto(base + '/kit');
    await open();
    await section.selectOption('Site layout');
    assert.equal(await dialog.getByLabel('Hero ratio', { exact: true }).inputValue(), '5 / 2');
    assert.equal(await page.locator('.marketing-hero-split .marketing-hero-media img').evaluate(img =>
      getComputedStyle(img).aspectRatio), '5 / 2');
    await showCode();
    assert.match(await dialog.locator('.site-skin-code').textContent(), /SiteLayoutTokens\.SiteHeroRatio, "5 \/ 2"/);
    await back();
    await footer.getByRole('button', { name: 'Reset', exact: true }).click();
    await page.goto(base + '/');
    await open();
    await checkCssContract(page);
    const names = await section.locator('option').allTextContents();
    assert.ok(!names.includes('C#'));
    for (const name of ['Reset', 'Preview', 'Show C#', 'Copy C#', 'Done']) {
      const button = footer.getByRole('button', { name, exact: true });
      assert.equal(await button.locator('.ui-adaptive-label').isVisible(), !touch);
      assert.equal(await button.locator('.ui-adaptive-icon-primary').isVisible(), touch);
      const box = await button.boundingBox();
      assert.ok(!touch || (box.width >= 44 && box.height >= 44), name);
    }
    for (const name of names) {
      await section.selectOption({ label: name });
      const panel = dialog.locator('[data-section]:visible');
      assert.equal(await panel.getAttribute('data-section'), name);
      assert.ok(await dialog.evaluate(d => d.scrollWidth <= d.clientWidth + 1 && d.scrollHeight <= d.clientHeight + 1),
        `Settings overflow on ${vp.name} in ${name}`);
      assert.ok(await panel.evaluate(p => p.scrollWidth <= p.clientWidth + 1), name);
    }
    await showCode();
    await dialog.locator('.site-skin-code').waitFor();
    const compact = await dialog.boundingBox();
    await back();
    assert.equal(await section.inputValue(), 'Site layout');
    await section.selectOption('Actions and status');
    assert.ok(compact.height < (await dialog.boundingBox()).height, 'Short sections should shrink the dialog');
    const light = dialog.getByLabel('Accent (light)', { exact: true });
    const dark = dialog.getByLabel('Accent (dark)', { exact: true });
    assert.equal(await dark.inputValue(), '#2dd4bf');
    await light.fill('#123456');
    assert.equal(await dark.inputValue(), '#2dd4bf');
    assert.equal(await dialog.getByLabel('Focus (light)').inputValue(), '#123456');
    await dark.fill('#abcdef');
    const preview = dialog.getByRole('button', { name: 'Preview', exact: true });
    const overlay = page.locator('#site-preview');
    await preview.click();
    await overlay.waitFor();
    assert.ok(await dialog.evaluate(d => getComputedStyle(d).opacity === '0'
      && getComputedStyle(d, '::backdrop').backgroundColor === 'rgba(0, 0, 0, 0)'));
    if (touch) await page.touchscreen.tap(5, 5);
    else await page.mouse.click(5, 5);
    await overlay.waitFor({ state: 'hidden' });
    assert.equal(await dialog.isVisible(), true);
    assert.equal(await section.inputValue(), 'Actions and status');
    assert.equal(await dark.inputValue(), '#abcdef');
    await preview.click();
    await page.keyboard.press('Escape');
    assert.equal(await overlay.isVisible(), false);
    assert.ok(await preview.evaluate(el => el === document.activeElement));
    await section.selectOption('Typography');
    await dialog.getByLabel('Headline weight').selectOption('800');
    await section.selectOption('Corners and spacing');
    const radius = dialog.getByLabel('Medium radius (px)');
    const affix = dialog.locator('[data-hw="field-affix"]').filter({ has: page.getByLabel('Medium radius (px)') });
    assert.equal(await affix.locator('[data-hw-part="field-suffix"]').textContent(), 'px');
    assert.deepEqual(await affix.evaluate(el => [
      getComputedStyle(el.parentElement).display,
      getComputedStyle(el).gridColumnStart,
    ]), ['grid', 'span 2']);
    await radius.fill('11');
    assert.equal(await dialog.getByLabel('Large radius (px)').inputValue(), '2');
    await section.selectOption('Motion');
    const profile = dialog.getByLabel('Motion profile', { exact: true });
    const trigger = dialog.getByRole('button', { name: 'Choose frequency' });
    const duration = () => trigger.evaluate(el => getComputedStyle(el).transitionDuration);
    assert.equal(await profile.inputValue(), 'Precise');
    await profile.selectOption('Instant');
    assert.ok((await duration()).split(',').every(t => parseFloat(t) === 0));
    await profile.selectOption('Fluid');
    assert.ok((await duration()).includes('0.38s'));
    const toggle = dialog.getByRole('checkbox', { name: 'Notifications' });
    await toggle.click();
    assert.equal(await toggle.evaluate(el => getComputedStyle(el, '::before').transitionDuration), '0.42s');
    await trigger.click();
    await dialog.getByLabel('Weekly', { exact: true }).click();
    await page.keyboard.press('Escape');
    await page.emulateMedia({ reducedMotion: 'reduce' });
    assert.equal(await duration(), '0s');
    assert.equal(await toggle.evaluate(el => getComputedStyle(el, '::before').transitionDuration), '0s');
    await page.emulateMedia({ reducedMotion: 'no-preference' });
    await page.reload();
    await open();
    assert.equal(await section.inputValue(), 'Motion');
    await showCode();
    const code = await dialog.locator('.site-skin-code').textContent();
    assert.ok(code.includes('.With(MotionStyles.Fluid)'), code);
    assert.ok(await page.getByRole('button', { name: 'Open settings', includeHidden: true })
      .evaluate(el => getComputedStyle(el).transitionDuration.includes('0.38s')));
    assert.ok(code.includes('.With(Colors.Accent, "#123456", "#abcdef")'), code);
    assert.ok(code.includes('Drafting.Theme.Text[TextRoles.Headline].Size, FontWeight.W800'), code);
    assert.ok(code.includes('.With(CoreTokens.RadiusMd, Length.Px(11))'), code);
    await dialog.getByRole('button', { name: 'Reset', exact: true }).click();
    await dialog.locator('.site-skin-code[data-ready]').waitFor();
    assert.equal(await dialog.locator('.site-skin-code').textContent(), 'var mine = Drafting.Theme.Named("mine");');
    const output = dialog.locator('.site-skin-code');
    for (const preset of ['soft', 'terminal', 'blueprint', 'editorial', 'warm']) {
      await back();
      await section.selectOption('Themes');
      await dialog.locator(`[data-skin="${preset}"]`).click();
      await showCode();
      const definition = await output.textContent();
      assert.ok(definition.startsWith(`var ${preset} = Drafting.Theme.Named("${preset}")`), definition);
      assert.ok(definition.includes('.With(Colors.Accent,') && !definition.includes('SiteUi.'), definition);
      if (preset === 'soft' || preset === 'terminal') {
        await back();
        await section.selectOption('Motion');
        assert.equal(await profile.inputValue(), preset === 'soft' ? 'Fluid' : 'Instant');
        await profile.selectOption('Gentle');
        await dialog.getByRole('button', { name: 'Reset Motion profile' }).click();
        assert.equal(await profile.inputValue(), preset === 'soft' ? 'Fluid' : 'Instant');
        await showCode();
      }
      if (preset === 'editorial') {
        await back();
        await section.selectOption('Typography');
        await dialog.getByLabel('Display weight').selectOption('800');
        await showCode();
        const edited = await output.textContent();
        assert.ok(edited.includes('Length.Clamp(') && edited.includes('editorial.Text[TextRoles.Display].Size, FontWeight.W800'), edited);
      }
    }
    const warm = `var warm = Drafting.Theme.Named("warm")
    .With(MotionStyles.Relaxed)
    .With(Colors.Accent, "#c2410c", "#fb923c");`;
    assert.equal(await output.textContent(), warm);
    await back();
    await section.selectOption('Corners and spacing');
    await dialog.getByLabel('Medium radius (px)').fill('12');
    await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
    await dialog.getByRole('button', { name: 'Copy C#' }).click();
    await footer.getByRole('button', { name: 'Copied' }).waitFor();
    const copied = await page.evaluate(() => navigator.clipboard.readText());
    await showCode();
    assert.equal(copied, await output.textContent());
    assert.equal(copied, warm + '\n\nvar mine = warm.Named("mine")\n    .With(CoreTokens.RadiusMd, Length.Px(12));');
    await back();
    assert.equal(await section.inputValue(), 'Corners and spacing');
    await page.evaluate(() => Object.defineProperty(navigator, 'clipboard', { value: undefined }));
    await footer.getByRole('button', { name: 'Copy C#' }).click();
    await output.waitFor();
    await page.waitForFunction(() => document.getSelection().toString().length > 0);
    assert.equal(await page.evaluate(() => document.getSelection().toString()), copied);
    await page.keyboard.press('Escape');
    assert.equal(await dialog.isVisible(), false);
    await page.keyboard.press('/');
    const search = page.locator('#site-search');
    const query = search.locator('[data-search-input]');
    await search.locator('[data-search-input]:focus').waitFor();
    const hits = search.getByRole('option');
    await page.keyboard.press('ArrowUp');
    assert.equal(await query.getAttribute('aria-activedescendant'), await hits.last().getAttribute('id'));
    await page.keyboard.press('ArrowDown');
    assert.equal(await query.getAttribute('aria-activedescendant'), await hits.first().getAttribute('id'));
    await page.keyboard.press('Escape');
    await search.waitFor({ state: 'hidden' });
  } finally {
    await page.close();
  }
}

async function checkViewerIsolation() {
  const context = await getContext('light', 'no-preference');
  const pages = await Promise.all([context.newPage(), context.newPage()]);
  const [desk, observer] = pages;
  try {
    await Promise.all(pages.map(async page => {
      page.setDefaultTimeout(8000);
      page.on('pageerror', err => console.error(err.message.slice(0, 360)));
      const response = await page.goto(base + '/hyperrail');
      assert.ok(response.ok(), 'HyperRail failed to load');
      await page.waitForFunction(() => document.querySelector('#rail-zoom')?.innerText === '100%');
    }));
    await captureRail(desk, 'initial');
    const requests = [];
    desk.on('request', req => { if (req.method() === 'POST') requests.push(req.url()); });
    const map = desk.locator('#rail-view');
    await map.press('+');
    await desk.waitForFunction(() => document.querySelector('#rail-zoom').innerText === '125%');
    const layer = map.locator(':scope > div').first();
    const before = await layer.evaluate(el => el.style.transform);
    // Live train buttons can move over any fixed point. Start on exposed map art, away from controls.
    const point = await map.evaluate(view => {
      const box = view.getBoundingClientRect();
      const offsets = [[0, 0], [-12, 0], [12, 0], [0, -12], [0, 12]];
      for (const fy of [.46, .3, .6, .2, .75]) {
        for (const fx of [.5, .35, .65, .2, .8]) {
          const x = box.left + box.width * fx, y = box.top + box.height * fy;
          if (offsets.every(([dx, dy]) => {
            const hit = document.elementFromPoint(x + dx, y + dy);
            return hit && view.contains(hit) && !hit.closest('a,button,input,select,textarea');
          })) return { x, y };
        }
      }
      return null;
    });
    assert.ok(point, 'No unobstructed map surface for the pan gesture');
    const { x, y } = point;
    await desk.mouse.move(x, y);
    await desk.mouse.down();
    await desk.mouse.move(x + 32, y + 10, { steps: 4 });
    await desk.mouse.up();
    await desk.waitForFunction(original => document.querySelector('#rail-view > div').style.transform !== original, before);
    assert.equal(requests.length, 0);
    assert.equal(await observer.locator('#rail-zoom').innerText(), '100%');
    // The railway is shared and runs at 8x real time, so pause it while the test picks a departure.
    // Otherwise the train can reach its next stop before the click and the server rejects the hold.
    await desk.locator('#rail-speed-0').click();
    await desk.waitForSelector('#rail-speed-0[aria-pressed=true]');
    const row = desk.locator('[id^=rail-row-]').filter({ hasNotText: 'From ' }).last();
    const id = (await row.getAttribute('id')).slice('rail-row-'.length);
    await desk.locator('#rail-row-' + id).click();
    await desk.waitForSelector('#rail-forecast');
    await captureRail(desk, 'forecast');
    await desk.locator('#rail-hold').click();
    await desk.waitForSelector('#rail-release');
    const observed = observer.locator('#rail-row-' + id);
    await observer.waitForFunction(id => document.querySelector('#rail-row-' + id)?.innerText.includes('Held'), id);
    await observed.click();
    await observer.locator('#rail-release').click();
    await desk.waitForSelector('#rail-release', { state: 'detached' });
    await desk.locator('#rail-speed-8').click();
    assert.equal(await desk.locator('#rail-zoom').innerText(), '125%');
    await desk.locator('#rail-follow').click();
    await desk.waitForFunction(() => document.querySelector('#rail-zoom').innerText === '300%');
    await desk.waitForFunction(id => {
      const target = document.querySelector('#rail-marker-' + id);
      const box = target.getBoundingClientRect();
      const view = document.querySelector('#rail-view').getBoundingClientRect();
      return target.innerText.trim() && box.x >= view.x && box.right <= view.right && box.y >= view.y && box.bottom <= view.bottom;
    }, id);
    await captureRail(desk, 'tracking');
    await map.press('Home');
    await desk.waitForFunction(() => document.querySelector('#rail-zoom').innerText === '100%');
    assert.equal(await observer.locator('#rail-zoom').innerText(), '100%');
  } catch (err) {
    await captureRail(desk, 'desk-error');
    await captureRail(observer, 'observer-error');
    console.error((await desk.locator('body').innerText()).slice(-1100));
    throw err;
  } finally {
    await Promise.all(pages.map(page => page.close()));
  }
}

try {
  if (process.env.SITE_SUMMARY) await checkViewerIsolation();
  for (const vp of VIEWPORTS) {
    if (process.env.SITE_SUMMARY) {
      await checkSettings(vp);
      for (const scheme of ['light', 'dark']) await runRoute(vp, scheme, '/clockwork');
      for (const scheme of ['light', 'dark']) await checkSummary(vp, scheme);
      for (const scheme of ['light', 'dark']) {
        await runRoute(vp, scheme, '/hyperrail', {
          reducedMotion: scheme === 'light' ? 'reduce' : 'no-preference',
          afterLoad: async page => {
            page.setDefaultTimeout(6500);
            const view = page.locator('#rail-view');
            const markers = page.locator('[id^=rail-marker-]');
            assert.ok(await markers.count() >= 10);
            assert.equal(await page.locator('[id^=rail-station-]').count(), 15);
            const bounds = await page.locator('#rail-map').boundingBox();
            const route = await page.locator('#rail-route').boundingBox();
            assert.ok(Math.abs(bounds.width - 1.25 * bounds.height) < 1);
            assert.ok(Math.abs(bounds.y - route.y) < 1 && Math.abs(bounds.height - route.height) < 1);
            if (scheme === 'dark') {
              await page.waitForFunction(() => [...document.querySelectorAll('[id^=rail-marker-]')].some(el =>
                el.getAnimations().some(a => a.transitionProperty === 'left' && a.playState === 'running')));
            }
            const duration = await markers.first().evaluate(el => getComputedStyle(el).transitionDuration);
            assert.equal(duration.includes('0.5s'), scheme === 'dark');
            await page.waitForFunction(() => document.querySelector('#rail-zoom').innerText === '100%');
            await page.locator('#rail-station-Oxford').click();
            await page.waitForFunction(() => document.querySelector('#rail-panel h2')?.textContent === 'Oxford Road');
            await page.getByRole('button', { name: 'Stream stats' }).click();
            await page.waitForFunction(() => parseInt(document.querySelector('#rail-report').innerText) > 0);
            await page.getByRole('button', { name: 'Stream stats' }).click();
            await view.press('+');
            await page.waitForFunction(() => document.querySelector('#rail-zoom').innerText === '125%');
            await page.getByRole('button', { name: 'Overview', exact: true }).click();
            await page.waitForFunction(() => document.querySelector('#rail-zoom').innerText === '100%');
            await page.locator('#rail-desk').evaluate(el => {
              for (let p = el.parentElement; p; p = p.parentElement) p.scrollTop = 0;
            });
            if (process.env.RAIL_SHOTS) {
              await page.screenshot({ path: `${process.env.RAIL_SHOTS}/${vp.name}-${scheme}.png` });
            }
          },
        });
      }
      continue;
    }
    if (process.env.VIRTUAL_ONLY) {
      for (const scheme of ['light', 'dark']) await runRoute(vp, scheme, '/virtual?Mode=messages');
      continue;
    }
    for (const scheme of ['light', 'dark']) {
      await runRoute(vp, scheme, '/');
      await runRoute(vp, scheme, '/kit');
      await runRoute(vp, scheme, '/virtual?Mode=messages');
      await runRoute(vp, scheme, '/settings/about');
    }
    await runRoute(vp, 'light', '/portfolio');
    await runRoute(vp, 'light', '/portfolio/work/above-the-clouds');
  }

  for (const vp of process.env.VIRTUAL_ONLY || process.env.SITE_SUMMARY ? [] : [VIEWPORTS[0], VIEWPORTS[2]]) {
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
    await runRoute(vp, 'light', '/kit', { reducedMotion: 'reduce' });
    await runRoute(vp, 'light', '/portfolio', { reducedMotion: 'reduce' });
  }
} finally {
  for (const ctx of contexts.values()) await ctx.close();
  await decoderCtx.close();
  await browser.close();
}

console.log(results.join('\n'));
if (failures > 0) process.exit(1);
