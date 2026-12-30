import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
import { mkdirSync } from 'node:fs';
import { setTimeout as delay } from 'node:timers/promises';

const base = process.env.BASE_URL;
const shots = process.env.SHOTS;
if (shots) mkdirSync(shots, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH || '/usr/bin/google-chrome', args: ['--no-sandbox'] });

try {
  // The existing default has one drawer, and Escape restores the invoker.
  const drawerPage = await browser.newPage({ viewport: { width: 390, height: 844 } });
  assert.equal((await drawerPage.goto(base + '/layout-lab')).status(), 200);
  const menu = drawerPage.getByRole('button', { name: 'Open navigation' });
  assert.equal(await drawerPage.locator('nav[popover]').isVisible(), false);
  await menu.focus();
  await drawerPage.keyboard.press('Enter');
  await drawerPage.waitForFunction(() => {
    const nav = document.querySelector('nav[popover]');
    const main = document.querySelector('main');
    return nav.matches(':popover-open') && nav.contains(document.activeElement) && main.inert;
  });
  await drawerPage.keyboard.press('Escape');
  await drawerPage.waitForFunction(() => document.activeElement.matches('.ui-shell-menu') &&
    document.activeElement.getAttribute('aria-expanded') === 'false' &&
    !document.querySelector('main').inert);
  if (shots) await drawerPage.screenshot({ path: `${shots}/390-default.png` });
  await drawerPage.keyboard.press('Enter');
  await drawerPage.waitForFunction(() => document.querySelector('nav[popover]').matches(':popover-open'));
  await drawerPage.setViewportSize({ width: 1440, height: 900 });
  await drawerPage.waitForFunction(() => {
    const nav = document.querySelector('nav[popover]');
    return !nav.matches(':popover-open') && getComputedStyle(nav).display === 'flex' &&
      getComputedStyle(document.querySelector('.ui-shell-menu')).display === 'none' &&
      !document.querySelector('main').inert;
  });
  if (shots) await drawerPage.screenshot({ path: `${shots}/1440-default.png` });
  console.log('PASS default drawer opens, restores keyboard focus and becomes a column when widened');
  await drawerPage.close();

  for (const viewport of [{ width: 360, height: 800 }, { width: 390, height: 844 }, { width: 1440, height: 900 }]) {
    for (const bounded of [false, true]) {
      const narrow = viewport.width < 900;
      const page = await browser.newPage({ viewport, javaScriptEnabled: false, isMobile: narrow, hasTouch: narrow });
      page.setDefaultTimeout(10000);
      const inset = viewport.width === 360 ? 34 : 0;
      if (inset) {
        const cdp = await page.context().newCDPSession(page);
        await cdp.send('Emulation.setSafeAreaInsetsOverride', { insets: { bottom: inset } });
      }
      const path = '/workspace-shell' + (bounded ? '?bounded=true' : '');
      assert.equal((await page.goto(base + path)).status(), 200);
      assert.equal(await page.locator('script').count(), 0);
      const nav = page.getByRole('navigation', { name: 'Workspace', exact: true });
      const main = page.getByRole('main');
      const field = page.getByRole('textbox', { name: 'Workspace note' });
      assert.equal(await nav.count(), 1);
      assert.equal(await nav.getByRole('link').count(), 5);
      assert.equal(await nav.locator('[aria-current=page]').innerText(), 'Overview');
      assert.equal(await page.locator('.ui-shell-menu').count(), 0);
      assert.equal(await main.getAttribute('tabindex'), bounded ? '0' : null);
      const geometry = await nav.evaluate(el => {
        const nav = el.getBoundingClientRect();
        const main = document.querySelector('main').getBoundingClientRect();
        const root = document.documentElement;
        const items = [...el.querySelectorAll('a')].map(link => {
          const rect = link.getBoundingClientRect();
          const icon = link.querySelector('svg').getBoundingClientRect();
          const label = link.querySelector('.hw-t').getBoundingClientRect();
          return { width: rect.width, height: rect.height, left: rect.left, right: rect.right,
            stacked: icon.bottom <= label.top, aligned: Math.abs(icon.left + icon.right - label.left - label.right) <= 1 };
        });
        return { nav: nav.toJSON(), main: main.toJSON(), items, width: root.scrollWidth, height: root.scrollHeight, navOverflow: el.scrollWidth - el.clientWidth };
      });
      assert.ok(geometry.width <= viewport.width, JSON.stringify(geometry));
      assert.equal(geometry.height > viewport.height, !bounded);
      for (const item of geometry.items) {
        assert.ok(item.width >= 44 && item.height >= 44, JSON.stringify(item));
        if (narrow) assert.ok(item.stacked && item.aligned && item.left >= 0 && item.right <= viewport.width, JSON.stringify(item));
      }
      if (narrow) {
        assert.equal(geometry.navOverflow, 0);
        assert.equal(await nav.evaluate(el => parseInt(getComputedStyle(el).paddingBottom, 10)), inset);
        assert.ok(Math.abs(geometry.nav.bottom - viewport.height) <= 1, JSON.stringify(geometry));
      } else {
        assert.equal(geometry.nav.width, 248);
        assert.ok(geometry.nav.right <= geometry.main.left);
      }
      if (shots) await page.screenshot({ path: `${shots}/${viewport.width}-${bounded ? 'bounded' : 'document'}.png` });

      // The bar and heading action stay reachable using the source order. A full document link updates aria-current.
      await page.keyboard.press('Tab');
      assert.equal(await page.evaluate(() => document.activeElement.textContent.trim()), 'Studio');
      await page.keyboard.press('Tab');
      assert.equal(await page.evaluate(() => document.activeElement.textContent.trim()), 'Overview');
      await page.keyboard.press('Tab');
      await Promise.all([page.waitForURL(/area=Work/), page.keyboard.press('Enter')]);
      assert.equal(await nav.locator('[aria-current=page]').innerText(), 'Work');
      if (bounded) {
        await main.focus();
        await page.keyboard.press('End');
        await waitFor(() => main.evaluate(el => el.scrollTop >= el.scrollHeight - el.clientHeight - 1), 'End scrolls main');
      }
      const action = page.getByRole('link', { name: 'Add a note' });
      await action.focus();
      await page.keyboard.press('Enter');
      await page.waitForURL(/#workspace-note$/);
      await waitFor(() => page.evaluate(({ narrow, bounded }) => {
        const input = document.querySelector('input');
        const body = document.querySelector('main');
        const nav = document.querySelector('nav');
        const fieldBottom = input.getBoundingClientRect().bottom;
        const visibleBottom = narrow ? nav.getBoundingClientRect().top : innerHeight;
        return fieldBottom <= visibleBottom + 1 && (bounded ? body.scrollTop > 0 && scrollY === 0 : scrollY > 0 && body.scrollTop === 0);
      }, { narrow, bounded }), "the fragment reaches the field above the navigation");
      assert.equal(await field.evaluate(el => el === document.activeElement), true);
      await page.keyboard.type('A note');
      assert.equal(await field.inputValue(), 'A note');

      if (narrow) {
        // Emulate a reduced layout viewport. Real keyboard and device insets require a device check.
        const keyboardHeight = 350;
        await page.setViewportSize({ ...viewport, height: keyboardHeight });
        await action.focus();
        await page.keyboard.press('Tab');
        await waitFor(() => page.evaluate(() => {
          const field = document.activeElement;
          const bar = document.querySelector('nav').getBoundingClientRect();
          const rect = field.getBoundingClientRect();
          return field.id === 'workspace-note' && rect.top >= 0 && rect.bottom <= bar.top + 1 &&
            Math.abs(bar.bottom - innerHeight) <= 1;
        }), "Tab keeps the field above the bar in a reduced viewport");
      }
      const notice = new URL(path, base);
      notice.searchParams.set('notice', 'true');
      assert.equal((await page.goto(notice.href)).status(), 200);
      const toast = await page.getByText('Workspace ready').boundingBox();
      const bar = await nav.boundingBox();
      assert.ok(toast && bar && toast.y + toast.height <= (narrow ? bar.y : viewport.height));

      console.log(`PASS ${viewport.width}px ${bounded ? 'bounded' : 'document'} shell, no scripts, active link and end field`);
      await page.close();
    }
  }
} finally {
  await browser.close();
}


// Poll from Node so scroll animations can settle even when the browser context disables JavaScript.
async function waitFor(check, description) {
  for (let attempt = 0; attempt < 40; attempt++) {
    if (await check()) return;
    await delay(75);
  }
  assert.fail(description);
}
