import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({
  executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome',
  args: ['--no-sandbox'],
});

try {
  const page = await browser.newPage({ ignoreHTTPSErrors: true });
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.goto(base + '/todos');
  const field = page.locator('input.ui-field');
  await field.waitFor();

  const refreshPath = '/todos/_regions/todos';
  const refreshButton = page.getByRole('button', { name: 'Refresh', exact: true });
  const refreshResponse = page.waitForResponse(r => new URL(r.url()).pathname === refreshPath);
  await refreshButton.click();
  const initialRefresh = await (await refreshResponse).text();
  assert.match(initialRefresh, /id="\/todos:todos-content"/);

  let deliverRefresh;
  let capturedRefresh;
  const captured = new Promise(resolve => { capturedRefresh = resolve; });
  const delivery = new Promise(resolve => { deliverRefresh = resolve; });
  const refreshPattern = '**/todos/_regions/todos?*';
  await page.route(refreshPattern, async route => {
    const older = await route.fetch();
    capturedRefresh(await older.text());
    await delivery;
    await route.fulfill({ response: older }).catch(error => {
      if (page.isClosed()) return;
      throw error;
    });
  }, { times: 1 });

  const aborted = page.waitForEvent('requestfailed', {
    predicate: request => new URL(request.url()).pathname === refreshPath,
  });
  await refreshButton.click();
  assert.doesNotMatch(await captured, /Added during refresh/);
  await field.fill('Added during refresh');
  const addResponse = page.waitForResponse(r => r.request().method() === 'POST' && new URL(r.url()).pathname === '/todos');
  await field.press('Enter');
  const sse = await (await addResponse).text();
  assert.match(sse, /data: selector #todo-list\ndata: mode append/);
  assert.equal((sse.match(/id="todo-\d+"/g) ?? []).length, 1);
  assert.doesNotMatch(sse, /id="todo-list"/);
  assert.match((await aborted).failure()?.errorText ?? '', /ABORTED/);
  deliverRefresh();
  await page.unrouteAll({ behavior: 'wait' });
  const newRow = page.getByText('Added during refresh', { exact: true });
  await newRow.waitFor();
  await page.waitForFunction(() => document.activeElement?.value === '');
  assert.equal(await field.evaluate(el => document.activeElement === el), true);
  const rowId = await newRow.locator('xpath=ancestor::div[starts-with(@id, "todo-")][1]').getAttribute('id');
  await field.fill('Second queued row');
  await field.press('Enter');
  const anotherRow = page.getByText('Second queued row', { exact: true });
  await anotherRow.waitFor();
  const another = await anotherRow.locator('xpath=ancestor::div[starts-with(@id, "todo-")][1]').getAttribute('id');
  const deleteUrl = id => `${base}/todos/${id.replace('todo-', '')}/delete`;
  let releaseFirstDelete;
  let captureFirstDelete;
  const firstDeleteCaptured = new Promise(resolve => { captureFirstDelete = resolve; });
  const firstDeleteReleased = new Promise(resolve => { releaseFirstDelete = resolve; });
  await page.route(deleteUrl(rowId), async route => {
    const first = await route.fetch();
    captureFirstDelete();
    await firstDeleteReleased;
    await route.fulfill({ response: first });
  }, { times: 1 });
  await page.locator(`#${rowId}`).getByRole('button', { name: 'Delete' }).click();
  await firstDeleteCaptured;
  const secondDelete = page.waitForResponse(r => r.url() === deleteUrl(another));
  await page.locator(`#${another}`).getByRole('button', { name: 'Delete' }).click();
  releaseFirstDelete();
  assert.equal((await secondDelete).status(), 200);
  await newRow.waitFor({ state: 'detached' });
  await page.locator(`#${another}`).waitFor({ state: 'detached' });
  assert.deepEqual(errors, []);
  console.log('Page lifecycle refresh, cancellation, sparse add, and queued deletes passed.');
} finally {
  await browser.close();
}
