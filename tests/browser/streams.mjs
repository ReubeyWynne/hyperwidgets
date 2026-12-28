// Checks that the demo serves HTTP/2, that a page closes its stream when a link click leaves it, and that more tabs
// than HTTP/1.1's six connections to a site can each hold a live stream. The write-race fixture needs Development.
// Start the demo first: cd samples/Demo && ASPNETCORE_ENVIRONMENT=Development dotnet run
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1000, height: 700 } });
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);
const percent = async page => {
  const txt = await page.locator('#import-percent').innerText({ timeout: 500 }).catch(() => '');
  const m = txt.match(/(\d+)%/);
  if (m) return Number(m[1]);
  const panel = await page.locator('#import-panel').innerText({ timeout: 500 }).catch(() => '');
  return panel.includes('Imported') ? 100 : null;
};

const page = await context.newPage();
const aborted = [];
page.on('requestfailed', r => { if (r.url().includes('/progress')) aborted.push(r.failure()?.errorText); });
await page.goto(base + '/import');
const protocol = await page.evaluate(() => performance.getEntriesByType('navigation')[0].nextHopProtocol);
check('page arrives over HTTP/2', protocol === 'h2', protocol);

// A link click shows another page as a patch. The import panel leaves the page, so its stream must close.
await page.click('button:has-text("Start import"), button:has-text("Import again")');
await page.waitForTimeout(800);
check('import streams', (await percent(page)) > 0);
await page.click('a[href="/"]');
await page.waitForTimeout(500);
check('link click closes the stream', aborted.length === 1 && aborted[0] === 'net::ERR_ABORTED', aborted.join(', '));
const pages = [page];

// With HTTP/1.1, the seventh tab would wait for one of the six connections that the streams hold.
for (let i = 0; i < 8; i++) {
  const tab = await context.newPage();
  const started = Date.now();
  const loaded = await tab.goto(base + '/import', { timeout: 3000 }).then(() => true, () => false);
  if (!loaded) { check(`tab ${i + 1} loads`, false, 'timed out'); break; }
  await tab.waitForSelector('#import-percent', { timeout: 2000 }).catch(() => {});
  pages.push(tab);
  if (i === 7) check('eighth tab loads', Date.now() - started < 2000, `${Date.now() - started} ms`);
}
const before = await Promise.all(pages.slice(1).map(percent));
await page.waitForTimeout(700);
const after = await Promise.all(pages.slice(1).map(percent));
check('every tab streams progress', after.every((p, i) => p > before[i]), `${before.join(',')} -> ${after.join(',')}`);

// Let Playwright forward the authenticated command to Demo and read the complete SSE
// response, then discard it. Only the replacement's fresh feed can reveal the commit.
const race = await context.newPage();
const racePath = '/write-race';
const origin = new URL(base).origin;
const command = url => /^\/write-race\/\d+\/save$/.test(url.pathname);
const anonymous = await race.request.post(base + racePath + '/0/save', {
  headers: { origin }, data: {}, maxRedirects: 0,
});
assert.ok([302, 401].includes(anonymous.status()), 'the child command requires authentication');
const signedIn = await race.request.post(base + racePath + '/sign-in', { headers: { origin } });
assert.ok(signedIn.ok(), `fixture sign-in returned ${signedIn.status()}`);

const title = `Committed draft ${randomUUID()}`;
const rows = generation => race.locator(`#write-race-feed-${generation}`).getByText(title, { exact: true });
const connected = generation => race.locator(`#write-race-feed-${generation}`).getByText('Feed connected', { exact: true });
let posts = 0;
const { promise: committed, resolve: confirmCommit, reject: rejectCommit } = Promise.withResolvers();
const { promise: discardResponse, resolve: discard } = Promise.withResolvers();
await race.route(command, async route => {
  posts++;
  if (posts !== 1) return route.continue();
  try {
    const response = await route.fetch({ maxRedirects: 0, maxRetries: 0 });
    assert.equal(response.status(), 200);
    assert.match(await response.text(), /datastar-patch-signals/);
    confirmCommit();
  } catch (error) {
    rejectCommit(error);
  }
  await discardResponse;
  await route.abort('failed');
});

try {
  await race.goto(base + racePath);
  await connected(0).waitFor();
  const oldParent = race.locator('#write-race-parent-0');
  const oldChild = await oldParent.locator('[data-hyper-region]').elementHandle();
  await race.locator('#write-race-draft').fill(title);
  await Promise.all([
    committed,
    race.waitForRequest(req => command(new URL(req.url()))),
    race.getByRole('button', { name: 'Save draft' }).click(),
  ]);
  check('authenticated write response is withheld while its child is busy',
    await oldChild.getAttribute('aria-busy') === 'true'
      && await rows(0).count() === 0);

  const oldFeedClosed = race.waitForEvent('requestfailed', {
    predicate: req => new URL(req.url()).pathname === racePath + '/0/live',
  });
  await race.getByRole('button', { name: 'Replace parent' }).click();
  await oldParent.waitFor({ state: 'detached' });
  await oldFeedClosed;
  await connected(1).waitFor();

  const writeFailed = race.waitForEvent('requestfailed', { predicate: req => command(new URL(req.url())) });
  discard();
  await writeFailed;
  await race.waitForFunction(child => !child.hasAttribute('aria-busy'), oldChild);
  check('replacement reconnects the feed and renders the committed draft once', await rows(1).count() === 1);
  check('replacement preserves the input after the write response is lost',
    await race.locator('#write-race-draft').inputValue() === title);

  await race.reload();
  await connected(0).waitFor();
  check('reload renders one committed draft with no automatic POST replay', await rows(0).count() === 1 && posts === 1,
    `posts=${posts}`);
} finally {
  discard();
  await race.unrouteAll({ behavior: 'wait' });
}

console.log(results.join('\n'));
await browser.close();
if (results.some(r => r.startsWith('FAIL'))) process.exit(1);
