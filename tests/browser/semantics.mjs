import assert from 'node:assert/strict';
import { chromium, firefox, webkit } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const engines = { chromium, firefox, webkit };
const selected = process.env.PLAYWRIGHT_BROWSERS?.split(',') ?? Object.keys(engines);

for (const name of selected) {
  const engine = engines[name];
  assert.ok(engine, `Unknown browser: ${name}`);
  const browser = await engine.launch(name === 'chromium' && process.env.CHROME_PATH
    ? { executablePath: process.env.CHROME_PATH }
    : {});
  try {
    const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width: 390, height: 844 } });
    await page.goto(base + '/kit');
    await page.getByRole('columnheader', { name: 'Version', exact: true }).waitFor();

    // The data list is native table markup that CSS lays out as a grid. Each engine must still expose the table roles.
    const list = page.locator('#kit-releases table.ui-dl');
    assert.equal(await list.evaluate(element => element.tagName), 'TABLE');
    assert.equal(await list.locator('> thead > tr > th[scope="col"]').count() > 0, true);
    assert.equal(await list.locator('> tbody > tr > td').count() > 0, true);
    assert.match(await list.evaluate(element => getComputedStyle(element).display), /grid/);
    const roleTable = page.getByRole('table').filter({ has: page.getByRole('columnheader', { name: 'Version', exact: true }) });
    assert.equal(await roleTable.count(), 1);
    assert.ok(await roleTable.getByRole('rowgroup').count() >= 2);
    assert.ok(await roleTable.getByRole('row').count() >= 2);
    assert.ok(await roleTable.getByRole('cell').count() >= 1);
    assert.ok(await roleTable.getByRole('columnheader').count() >= 2);


    const trigger = page.getByRole('button', { name: 'Dialog', exact: true });
    await trigger.focus();
    await trigger.press('Enter');
    const dialog = page.getByRole('dialog', { name: 'Invite a teammate' });
    await dialog.waitFor();
    const email = dialog.getByRole('textbox', { name: 'Email' });
    const description = await email.getAttribute('aria-describedby');
    assert.ok(description);
    assert.match(await page.evaluate(id => document.getElementById(id)?.textContent, description), /works for 7 days/);
    await dialog.locator('label').filter({ hasText: 'Email' }).click();
    assert.ok(await email.evaluate(element => element === document.activeElement));
    await page.keyboard.press('Escape');
    await dialog.waitFor({ state: 'hidden' });
    assert.ok(await trigger.evaluate(element => element === document.activeElement));

    await trigger.press('Enter');
    await dialog.waitFor();
    await page.mouse.click(5, 5);
    await dialog.waitFor({ state: 'hidden' });

    const menuTrigger = page.locator('#kit-menu-trigger');
    await menuTrigger.focus();
    await menuTrigger.press('Enter');
    const menu = page.locator('#kit-menu');
    await menu.waitFor();
    assert.equal(await menuTrigger.getAttribute('aria-expanded'), 'true');
    assert.equal(await page.evaluate(() => document.activeElement?.textContent?.trim()), 'Duplicate');
    await page.keyboard.press('ArrowDown');
    assert.equal(await page.evaluate(() => document.activeElement?.textContent?.trim()), 'Archive');
    await page.keyboard.press('End');
    assert.equal(await page.evaluate(() => document.activeElement?.textContent?.trim()), 'Delete');
    await page.keyboard.press('Home');
    assert.equal(await page.evaluate(() => document.activeElement?.textContent?.trim()), 'Duplicate');
    await page.keyboard.press('Escape');
    await menu.waitFor({ state: 'hidden' });
    assert.equal(await menuTrigger.getAttribute('aria-expanded'), 'false');
    assert.ok(await menuTrigger.evaluate(element => element === document.activeElement));

    await page.locator('button[commandfor="kit-info"]').click();
    const popover = page.locator('#kit-info');
    await popover.waitFor();
    const popBox = await popover.boundingBox();
    assert.ok(popBox && popBox.x >= 0 && popBox.y >= 0 && popBox.x + popBox.width <= 390 && popBox.y + popBox.height <= 844);
    await page.keyboard.press('Escape');
    await popover.waitFor({ state: 'hidden' });

    const drawerBtn = page.locator('.ui-shell-menu');
    await drawerBtn.click();
    const drawer = page.locator('nav.ui-shell-nav');
    await drawer.waitFor();
    assert.equal(await page.evaluate(() => document.querySelector('main.ui-shell-body')?.inert === true), true);
    assert.equal(await drawerBtn.getAttribute('aria-expanded'), 'true');
    await page.keyboard.press('Escape');
    await drawer.waitFor({ state: 'hidden' });
    assert.equal(await page.evaluate(() => !document.querySelector('main.ui-shell-body')?.inert), true);
    assert.equal(await drawerBtn.getAttribute('aria-expanded'), 'false');

    await page.setViewportSize({ width: 1280, height: 900 });
    await page.goto(base + '/');
    await Promise.all([
      page.waitForRequest(request => new URL(request.url()).pathname === '/todos'
        && request.headers()['datastar-request'] === 'true'),
      page.getByRole('navigation').getByRole('link', { name: 'Todos', exact: true }).first().click(),
    ]);
    await page.waitForURL(base + '/todos');
    const todo = page.getByPlaceholder('What needs doing?');
    await todo.waitFor();
    const posts = [];
    page.on('request', request => {
      if (request.method() === 'POST' && new URL(request.url()).pathname === '/regions/todos') posts.push(request);
    });
    await page.route('**/regions/todos', route => route.request().method() === 'POST'
      ? route.fulfill({ status: 204 })
      : route.continue());
    await todo.fill('Compose a title');
    const compositionWasHandled = await todo.evaluate(element => !element.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Enter', isComposing: true, bubbles: true, cancelable: true }),
    ));
    assert.equal(compositionWasHandled, false);
    await Promise.all([
      page.waitForRequest(request => request.method() === 'POST' && new URL(request.url()).pathname === '/regions/todos'),
      todo.press('Enter'),
    ]);
    assert.equal(posts.length, 1);
    console.log(`PASS ${name} field, dialog, responsive headers, navigation and input composition`);
  } finally {
    await browser.close();
  }
}
