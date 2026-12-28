import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || '/usr/bin/google-chrome', args: ['--no-sandbox'] });
try {
  for (const viewport of [{ width: 390, height: 844 }, { width: 1440, height: 900 }]) {
    for (const reducedMotion of ['no-preference', 'reduce']) {
      const page = await browser.newPage({ viewport, reducedMotion });
      await page.route('**/*datastar*', route => route.abort());
      await page.goto((process.env.BASE_URL || 'http://127.0.0.1:5314') + '/drophouse', { waitUntil: 'domcontentloaded' });
      for (const [selector, property, expected] of [['.dh-bumper-body', 'scale', '1.18 0.84'], ['.dh-flipper-arm', 'rotate', '-34deg']]) {
        const node = page.locator(selector).first();
        await node.waitFor();
        const result = await node.evaluate(async (el, property) => {
          const placement = el.closest('[data-dh-part]');
          placement.setAttribute('transform', 'translate(123 45) rotate(37)');
          const before = placement.getAttribute('transform');
          const matrix = Array.from(['a', 'b', 'c', 'd', 'e', 'f'], key => placement.getCTM()[key]);
          el.classList.remove('dh-active');
          await new Promise(requestAnimationFrame);
          el.classList.add('dh-active');
          await new Promise(resolve => setTimeout(resolve, 200));
          const css = getComputedStyle(el);
          return { before, after: placement.getAttribute('transform'), matrix, afterMatrix: Array.from(['a', 'b', 'c', 'd', 'e', 'f'], key => placement.getCTM()[key]), value: css[property], durations: css.transitionDuration, origin: css.transformOrigin, box: css.transformBox };
        }, property);
        assert.equal(result.after, result.before);
        assert.deepEqual(result.afterMatrix, result.matrix);
        assert.equal(result.value, expected, JSON.stringify(result));
        if (property === 'scale') assert.equal(result.box, 'fill-box');
        else assert.ok(result.origin.startsWith('-24px 0px'), JSON.stringify(result));
        if (reducedMotion === 'reduce') assert.ok(result.durations.split(',').every(d => parseFloat(d) === 0), JSON.stringify(result));
        else assert.ok(result.durations.split(',').some(d => parseFloat(d) > 0), JSON.stringify(result));
        console.log(`PASS ${selector} ${viewport.width} ${reducedMotion}`);
      }
      await page.close();
    }
  }
} finally { await browser.close(); }
