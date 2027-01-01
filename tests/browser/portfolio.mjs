import { join } from 'node:path';
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch(process.env.CHROME_PATH
  ? { executablePath: process.env.CHROME_PATH }
  : {});

try {
  for (const width of [390, 1440]) {
    const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width, height: width === 390 ? 844 : 900 }, javaScriptEnabled: false });
    try {
      await page.goto(`${base}/portfolio`);
      await page.getByRole('heading', { name: 'Landscape photography' }).waitFor();
      const hero = page.locator('picture img');
      await hero.evaluate(img => img.decode());
      assert.equal(await hero.getAttribute('fetchpriority'), 'high');
      assert.match(await hero.evaluate(img => img.currentSrc), width === 390
        ? /salt-and-stone-portrait\.svg$/
        : /salt-and-stone\.jpg$/);
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), width);
      if (width === 390) {
        const menu = page.locator('summary').filter({ hasText: 'Menu' });
        assert.ok(await menu.isVisible());
        await menu.press('Enter');
      }
      assert.equal(await page.getByRole('banner').count(), 1);
      assert.equal(await page.getByRole('contentinfo').count(), 1);
      const primary = page.getByRole('navigation', { name: 'Primary' });
      assert.equal(await primary.getByRole('link', { name: 'Work' }).getAttribute('aria-current'), 'page');

      assert.equal(await primary.count(), 1);
      const gallery = page.getByRole('list').filter({ has: page.getByRole('link', { name: /Above the Clouds/ }) });
      assert.equal(await gallery.getByRole('listitem').count(), 3);
      const items = await gallery.getByRole('listitem').evaluateAll(nodes =>
        nodes.map(node => node.getBoundingClientRect().left));
      assert.equal(items[0] === items[1], width === 390);

      if (process.env.PORTFOLIO_SHOTS) {
        await page.screenshot({ path: join(process.env.PORTFOLIO_SHOTS, `portfolio-${width}.png`), fullPage: true });
      }

      const project = page.getByRole('link', { name: /Above the Clouds/ });
      const [request] = await Promise.all([
        page.waitForRequest(request => new URL(request.url()).pathname === '/portfolio/work/above-the-clouds'),
        project.click(),
      ]);
      assert.ok(request.isNavigationRequest());
      await page.getByRole('heading', { name: 'Above the Clouds' }).waitFor();
      assert.equal(await page.title(), 'Above the Clouds | Fieldwork Studio');
      assert.match(await page.locator('head meta[property="og:image"]').getAttribute('content'), /above-the-clouds\.jpg$/);
      assert.match(await page.locator('head link[rel="canonical"]').getAttribute('href'), /\/portfolio\/work\/above-the-clouds$/);
      assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), width);
      await page.goBack();
      await page.getByRole('heading', { name: 'Landscape photography' }).waitFor();
      if (width === 1440) {
        await page.setViewportSize({ width: 1366, height: 768 });
        assert.equal(await page.evaluate(() => document.documentElement.scrollWidth), 1366);
        assert.equal(await primary.count(), 1);
      }
      console.log(`PASS portfolio at ${width}px: image selection, script-free landmarks, responsive gallery and document navigation`);
    } finally {
      await page.close();
    }
  }
} finally {
  await browser.close();
}
