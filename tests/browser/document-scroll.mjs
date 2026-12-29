import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';

const base = process.env.BASE_URL;
const site = process.env.DOCUMENT_SITE === '1';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || '/usr/bin/google-chrome', args: ['--no-sandbox'] });
try {
  for (const viewport of [{ width: 390, height: 844 }, { width: 1440, height: 900 }, { width: 1366, height: 768 }]) {
    const page = await browser.newPage({ viewport });
    const path = site ? '/drophouse' : '/document-scroll';
    const background = site ? '#dh-house' : '#document-background';
    // Measure after stylesheets load, including on pages without scripts to delay DOMContentLoaded.
    assert.equal((await page.goto(base + path, { waitUntil: 'load' })).status(), 200);
    const tall = await page.evaluate(selector => {
      const app = document.querySelector('#app');
      const bg = document.querySelector(selector);
      const rect = bg.getBoundingClientRect();
      return { app: app.getBoundingClientRect().height, height: rect.height, bottom: rect.bottom,
        documentHeight: document.documentElement.scrollHeight, colour: getComputedStyle(bg).backgroundColor,
        image: getComputedStyle(bg).backgroundImage, rootClass: app.className };
    }, background);
    assert.ok(tall.rootClass.includes('hw-document'));
    assert.ok(tall.height > viewport.height, JSON.stringify(tall));
    assert.ok(Math.abs(tall.app - tall.height) < 2, JSON.stringify(tall));
    assert.ok(tall.height >= tall.documentHeight - 2, JSON.stringify(tall));
    assert.notEqual(tall.colour, 'rgba(0, 0, 0, 0)');
    if (site) assert.notEqual(tall.image, 'none');
    if (site) {
      await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
    } else {
      assert.equal(await page.locator('script').count(), 0);
      await page.keyboard.press('End');
      await page.waitForFunction(() => scrollY + innerHeight >= document.documentElement.scrollHeight - 2);
    }
    assert.ok(await page.evaluate(() => window.scrollY) > 0);
    const reachesBottom = await page.locator(background).evaluate(el => el.getBoundingClientRect().bottom >= innerHeight - 2);
    assert.ok(reachesBottom);
    console.log(`PASS ${path} paints and scrolls through the document at ${viewport.width}`);

    const fixed = site ? '/clockwork' : '/layout-lab';
    assert.equal((await page.goto(base + fixed, { waitUntil: 'load' })).status(), 200);
    const sizes = await page.evaluate(() => ({
      app: document.querySelector('#app').getBoundingClientRect().height,
      shell: document.querySelector('.ui-shell')?.getBoundingClientRect().height,
      bodyOverflow: document.querySelector('.ui-shell-body') && getComputedStyle(document.querySelector('.ui-shell-body')).overflowY,
      bodyHeight: document.querySelector('.ui-shell-body')?.clientHeight,
      bodyScroll: document.querySelector('.ui-shell-body')?.scrollHeight,
      documentHeight: document.documentElement.scrollHeight,
      classes: document.querySelector('#app').className,
    }));
    assert.ok(!sizes.classes.includes('hw-document'));
    assert.ok(Math.abs(sizes.app - viewport.height) < 2, JSON.stringify(sizes));
    assert.ok(sizes.documentHeight <= viewport.height + 2, JSON.stringify(sizes));
    if (!site) {
      assert.ok(Math.abs(sizes.shell - viewport.height) < 2, JSON.stringify(sizes));
      assert.equal(sizes.bodyOverflow, 'auto');
      assert.ok(sizes.bodyScroll > sizes.bodyHeight);
      await page.locator('.ui-shell-body').evaluate(el => { el.scrollTop = el.scrollHeight; });
      assert.ok(await page.locator('.ui-shell-body').evaluate(el => el.scrollTop) > 0);
    }
    console.log(`PASS ${fixed} retains viewport sizing at ${viewport.width}`);
    await page.close();
  }
} finally { await browser.close(); }
