// Run through tests/package-smoke/run.sh with SMOKE_BROWSER=1.
import assert from 'node:assert/strict';
import { setTimeout } from 'node:timers/promises';
import { chromium } from 'playwright-core';

const browser = await chromium.launch({
  executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome',
  args: ['--no-sandbox'],
});
try {
  const page = await browser.newPage();
  const requests = [];
  const responses = [];
  const isFeed = url => new URL(url).pathname === '/terminal/feed';
  page.on('request', request => {
    if (isFeed(request.url())) requests.push(request.headers());
  });
  page.on('response', response => {
    if (isFeed(response.url())) responses.push(response.status());
  });

  await page.goto(new URL('/terminal', process.env.BASE_URL).href);
  const stopped = page.waitForResponse(response => isFeed(response.url()) && response.status() === 204);
  await page.getByRole('button', { name: 'Open stream' }).click();
  await page.getByText('Checkpoint', { exact: true }).waitFor();
  await page.getByText('Complete', { exact: true }).waitFor();
  const stopResponse = await stopped;
  assert.equal(stopResponse.headers()['cache-control'], 'no-store');
  assert.equal(stopResponse.headers()['content-type'], undefined);
  assert.equal(await stopResponse.finished(), null);

  // An unexpected open would normally occur within Datastar's 0.5–1.5 s initial retry window.
  await setTimeout(1800);
  assert.deepEqual(responses, [200, 200, 204]);
  assert.deepEqual(requests.map(headers => headers['last-event-id']), [undefined, 'checkpoint', '~hyper-session-ended']);
  assert.ok(requests.every(headers => headers['datastar-request'] === 'true'));
  console.log('Packed Datastar resumed from checkpoint, applied the final patch, received 204 and stopped reconnecting.');
} finally {
  await browser.close();
}
