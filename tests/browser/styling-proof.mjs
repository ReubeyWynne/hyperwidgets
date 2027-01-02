import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || '/usr/bin/google-chrome', args: ['--no-sandbox'] });
try {
  const page = await browser.newPage({ ignoreHTTPSErrors: true, reducedMotion: 'reduce' });
  const result = await page.goto(process.env.BASE_URL + '/kit');
  assert.equal(result.status(), 200);
  const card = page.locator('#proof-vault');
  assert.equal(await card.getAttribute('data-palette'), 'vault');
  assert.equal(await card.getAttribute('data-hw'), 'card');
  for (const id of ['kit-root-label', 'kit-inherited-label'])
    assert.equal(await page.locator('#' + id).evaluate(e => getComputedStyle(e).textTransform), 'uppercase');
  for (const id of ['kit-root-nav', 'kit-inherited-nav'])
    assert.equal(await page.locator('#' + id).evaluate(e => getComputedStyle(e).borderInlineStartColor), 'rgba(0, 0, 0, 0)');
  const inherited = await card.evaluate(e => {
    const parent = e.parentElement;
    const before = parent.getAttribute('style');
    try {
      parent.style.color = 'rgb(10, 70, 100)';
      parent.style.fontFamily = 'monospace';
      const style = getComputedStyle(e);
      return [style.color, style.fontFamily];
    } finally {
      if (before === null) parent.removeAttribute('style');
      else parent.setAttribute('style', before);
    }
  });
  assert.deepEqual(inherited, ['rgb(10, 70, 100)', 'monospace']);
  const appearance = await card.evaluate(e => {
    const style = getComputedStyle(e);
    return [style.backgroundColor, style.borderBlockStartWidth, style.borderBlockEndWidth,
      style.borderInlineStartWidth, style.paddingBlockStart, style.paddingInlineStart, style.borderRadius, style.boxShadow];
  });
  assert.deepEqual(appearance.slice(0, 6), ['rgb(237, 232, 222)', '1px', '1px', '1px', '14px', '14px']);
  assert.equal(appearance[7], 'none');
  const ruled = await page.locator('#proof-ruled').evaluate(e => {
    const s = getComputedStyle(e);
    return [s.backgroundColor, s.borderBlockStartWidth, s.borderInlineStartWidth, s.borderRadius, s.paddingInlineStart];
  });
  assert.deepEqual(ruled, ['rgba(0, 0, 0, 0)', '1px', '0px', '0px', '0px']);
  for (const [id, colour] of [['proof-outer-dark', 'rgb(33, 29, 25)'], ['proof-inner-light', 'rgb(237, 232, 222)']])
    assert.equal(await page.locator('#' + id).evaluate(e => getComputedStyle(e).backgroundColor), colour);

  for (const fallback of [false, true]) {
    if (fallback) {
      await page.route('**/_hyper/styles.css?*', async route => {
        const response = await route.fetch({ ignoreHTTPSErrors: true });
        const body = (await response.text()).replace(/@property --hw-(?:bg|fg)\s*\{[^}]*\}/g, '');
        await route.fulfill({ response, body });
      });
      await page.reload();
    }
    for (const mode of ['light', 'dark']) {
      await page.locator('html').evaluate((e, mode) => { e.dataset.theme = mode; }, mode);
      for (const id of ['proof-primary', 'proof-danger']) {
        const contrast = await page.locator('#' + id).evaluate(e => {
          const ctx = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
          const style = getComputedStyle(e);
          const luminance = value => {
            ctx.clearRect(0, 0, 1, 1);
            ctx.fillStyle = value;
            ctx.fillRect(0, 0, 1, 1);
            const [r, g, b] = [...ctx.getImageData(0, 0, 1, 1).data].slice(0, 3)
              .map(channel => channel / 255)
              .map(channel => channel <= .04045 ? channel / 12.92 : ((channel + .055) / 1.055) ** 2.4);
            return .2126 * r + .7152 * g + .0722 * b;
          };
          const [a, b] = [luminance(style.color), luminance(style.backgroundColor)].sort((a, b) => b - a);
          return (a + .05) / (b + .05);
        });
        assert.ok(contrast >= 4.5, `${id} ${mode} default contrast: ${contrast}`);
      }
      for (const id of ['proof-ghost', 'proof-accent-ghost', 'proof-outline']) {
        const button = page.locator('#' + id);
        const colours = () => button.evaluate(e => {
          const s = getComputedStyle(e);
          return [s.backgroundColor, s.color, s.filter, s.transitionDuration];
        });
        const before = await colours();
        assert.equal(before[0], 'rgba(0, 0, 0, 0)');
        await button.hover();
        const hover = await colours();
        assert.notEqual(hover[0], before[0]);
        assert.equal(hover[1], before[1]);
        assert.equal(hover[2], 'none');
        assert.equal(hover[3], '0s');
        await page.mouse.move(0, 0);
      }
    }
  }
  const primary = page.locator('#proof-primary');
  await primary.evaluate(e => e.addEventListener('click', () => { e.dataset.keyboardActivated = 'yes'; }, { once: true }));
  await primary.focus();
  await page.keyboard.press('Space');
  assert.equal(await primary.getAttribute('data-keyboard-activated'), 'yes');
  await primary.hover();
  const hoverFill = await primary.evaluate(e => getComputedStyle(e).backgroundColor);
  await page.mouse.down();
  assert.notEqual(await primary.evaluate(e => getComputedStyle(e).backgroundColor), hoverFill);
  await page.mouse.up();
  await page.mouse.move(0, 0);
  const disabled = page.getByRole('button', { name: 'Unavailable', exact: true }).first();
  assert.equal(await disabled.isDisabled(), true);
  await page.addStyleTag({ content: '@layer hw.app { #proof-primary { --hw-bg: rgb(80, 120, 160) } #proof-primary:hover { background-color: rgb(51, 102, 153) } #proof-primary:focus-visible { outline-color: rgb(51, 102, 153) } }' });
  assert.equal(await primary.evaluate(e => getComputedStyle(e).backgroundColor), 'rgb(80, 120, 160)');
  await primary.hover();
  assert.equal(await primary.evaluate(e => getComputedStyle(e).backgroundColor), 'rgb(51, 102, 153)');
  await page.emulateMedia({ forcedColors: 'active' });
  await page.locator('#proof-primary').focus();
  assert.equal(await page.locator('#proof-primary').evaluate(e => getComputedStyle(e).outlineWidth), '2px');
  console.log('PASS Card geometry, Vault root, ghost state and forced-colours focus');
} finally {
  await browser.close();
}
