import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL;
const start = base + '/navigation-fixture';
const destination = start + '/destination';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
try {
  for (const javaScriptEnabled of [true, false]) {
    const page = await browser.newPage({ javaScriptEnabled });
    const initial = await page.goto(start);
    assert.equal(initial.status(), 200);
    const link = page.getByRole('link', { name: 'Open destination' });
    assert.equal(await link.getAttribute('data-on:click'), null);
    const [document] = await Promise.all([
      page.waitForResponse(r => new URL(r.url()).pathname === new URL(destination).pathname),
      javaScriptEnabled ? link.press('Enter') : link.click(),
    ]);
    assert.equal(document.request().method(), 'GET');
    assert.equal(document.request().isNavigationRequest(), true);
    assert.equal(document.request().headers()['datastar-request'], undefined);
    assert.match(document.headers()['content-type'], /text\/html/);
    await page.getByText('All results', { exact: true }).waitFor();
    if (javaScriptEnabled) {
      const filter = page.getByRole('link', { name: 'Filter results' });
      const [patch] = await Promise.all([
        page.waitForResponse(r => r.url().startsWith(destination) && r.request().headers()['datastar-request'] === 'true'),
        filter.click(),
      ]);
      assert.equal(patch.request().isNavigationRequest(), false);
      assert.match(patch.headers()['content-type'], /text\/event-stream/);
      await page.getByText('Filtered results', { exact: true }).waitFor();
      await page.reload();
      await page.getByText('Filtered results', { exact: true }).waitFor();
      await page.goBack();
      await page.getByText('All results', { exact: true }).waitFor();
      await page.goForward();
      await page.getByText('Filtered results', { exact: true }).waitFor();
    }
    await page.goto(start);
    const [redirect] = await Promise.all([
      page.waitForResponse(r => r.url().startsWith(destination + '?') && r.status() === 303),
      page.getByRole('link', { name: 'Open via redirect' }).click(),
    ]);
    assert.equal(redirect.request().headers()['datastar-request'], undefined);
    await page.getByText('All results', { exact: true }).waitFor();
    await page.close();
    console.log(`PASS native document and redirect with JavaScript ${javaScriptEnabled ? 'enabled (with filter patch)' : 'disabled'}`);
  }
} finally {
  await browser.close();
}
