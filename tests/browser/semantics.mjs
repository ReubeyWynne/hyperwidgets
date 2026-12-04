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
      if (request.method() === 'POST' && new URL(request.url()).pathname === '/todos') posts.push(request);
    });
    await page.route('**/todos', route => route.request().method() === 'POST'
      ? route.fulfill({ status: 204 })
      : route.continue());
    await todo.fill('Compose a title');
    const compositionWasHandled = await todo.evaluate(element => !element.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Enter', isComposing: true, bubbles: true, cancelable: true }),
    ));
    assert.equal(compositionWasHandled, false);
    await Promise.all([
      page.waitForRequest(request => request.method() === 'POST' && new URL(request.url()).pathname === '/todos'),
      todo.press('Enter'),
    ]);
    assert.equal(posts.length, 1);
    console.log(`PASS ${name} field, dialog, responsive headers, navigation and input composition`);
  } finally {
    await browser.close();
  }
}
