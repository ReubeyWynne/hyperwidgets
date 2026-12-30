// Back, Forward and reload on the demo's data grids (issue #225).
//
// Each grid click patches the grid and its summary, then pushes the query to the address bar with Patch.PushUrl.
// These cases record what the browser does when the user walks that history: the URL, the rows, the sort,
// filter and page state, the scroll position and the focused element. A case that fails today is a `todo` that
// names issue #226, which will specify the behaviour. node:test reports it without failing the run.
//
// The file starts its own Demo on a free local port, so each run begins with fresh state. Set BASE_URL to use a Demo
// that is already running. `dotnet inlay test KitPage` runs it through the InlayTest item in samples/Demo/Demo.csproj,
// and `node --test grid-history.mjs` runs it alone after `dotnet build samples/Demo -c Release`.
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createServer } from 'node:net';
import { after, before, describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';

const root = fileURLToPath(new URL('../../', import.meta.url));
let base = process.env.BASE_URL;
let demo;
let browser;
const log = [];

const freePort = () => new Promise((resolve, reject) => {
  const probe = createServer().once('error', reject).listen(0, '127.0.0.1', () => {
    const { port } = probe.address();
    probe.close(() => resolve(port));
  });
});

async function startDemo() {
  const port = await freePort();
  base = `http://127.0.0.1:${port}`;
  demo = spawn('dotnet', ['run', '--project', 'samples/Demo', '-c', 'Release', '--no-build', '--no-launch-profile'], {
    cwd: root,
    env: { ...process.env, ASPNETCORE_URLS: base, ASPNETCORE_ENVIRONMENT: 'Development' },
  });
  for (const stream of [demo.stdout, demo.stderr]) stream.on('data', chunk => log.push(String(chunk)));
  let exited = false;
  demo.once('exit', () => { exited = true; });
  const tail = () => log.join('').split('\n').slice(-30).join('\n');
  for (const deadline = Date.now() + 90_000; Date.now() < deadline; await new Promise(r => setTimeout(r, 250))) {
    if (exited) throw new Error('The Demo exited early:\n' + tail());
    try {
      if ((await fetch(base + '/kit')).ok) return;
    } catch {}
  }
  throw new Error('The Demo did not answer within 90 seconds:\n' + tail());
}

before(async () => {
  if (!base) await startDemo();
  browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
});

after(async () => {
  await browser?.close();
  demo?.kill('SIGTERM');
});

const grids = {
  local: { id: 'kit-grid', meta: 'kit-grid-meta' },
  remote: { id: 'kit-remote-grid', meta: 'kit-remote-meta' },
};

/** What a person sees and what the browser holds at one moment. */
const snapshot = (page, grid) => page.evaluate(({ id, meta }) => {
  const a = document.activeElement;
  const active = !a || a === document.body ? 'body'
    : `${a.getAttribute('data-hw-part') ?? a.tagName.toLowerCase()}:${(a.textContent ?? '').trim().slice(0, 20)}`;
  return {
    url: location.pathname + location.search,
    meta: document.getElementById(meta)?.textContent.trim(),
    rows: [...document.querySelectorAll(`#${id} tbody tr[role="row"]`)].map(r => r.id),
    scrollY: Math.round(scrollY),
    active,
    activeInGrid: !!a && document.getElementById(id)?.contains(a),
  };
}, grid);

const sortLink = (page, grid, n) => page.locator(`#${grid.id} [data-hw-part="data-grid-sort"]`).nth(n);

async function open(viewport, path = '/kit') {
  const context = await browser.newContext({ viewport });
  const page = await context.newPage();
  const errors = [];
  page.on('pageerror', e => errors.push(String(e)));
  page.on('console', m => { if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(m.text()); });
  page.setDefaultTimeout(8000);
  await page.goto(base + path);
  await page.waitForSelector('#kit-remote-grid');
  await page.waitForTimeout(300);
  return { context, page, errors };
}

/** Waits until the grid's summary line shows the given text, which means that the patch has landed. */
const settled = (page, grid, text) => page.locator(`#${grid.meta}:has-text("${text}")`).waitFor();

/**
 * Waits for a click that patches the grid and then pushes its URL. The two arrive as separate events, so Back sent between
 * them would leave the page that was open before.
 */
const pushed = async (page, grid, text, url) => {
  await settled(page, grid, text);
  await page.waitForURL(url);
};

for (const viewport of [{ name: 'desktop', width: 1280, height: 900 }, { name: 'phone', width: 390, height: 844 }]) {
  describe(`remote grid history at ${viewport.name} width`, () => {
    const grid = grids.remote;
    let context, page, errors;
    before(async () => ({ context, page, errors } = await open(viewport)));
    after(() => context.close());

    const states = [];
    it('records the first page, a sort and the next page', async () => {
      states.push(await snapshot(page, grid));
      await sortLink(page, grid, 0).click();
      await pushed(page, grid, 'sort=Build (Ascending)', /sort=Build/);
      states.push(await snapshot(page, grid));
      await page.locator(`#${grid.id}`).getByRole('link', { name: /next/i }).first().click();
      await pushed(page, grid, 'cursor=o:5', /cursor=/);
      states.push(await snapshot(page, grid));
      assert.equal(states[1].url, '/kit/grid/remote?sort=Build&dir=asc&size=5');
    });

    it('Back returns to the sorted first page', async () => {
      await page.goBack();
      await settled(page, grid, 'cursor=start');
      const now = await snapshot(page, grid);
      assert.equal(now.url, states[1].url);
      assert.deepEqual(now.rows, states[1].rows);
      assert.match(now.meta, /sort=Build \(Ascending\)/);
    });

    it('Back again returns to the unsorted page that was loaded first', async () => {
      await page.goBack();
      await settled(page, grid, 'sort=none');
      const now = await snapshot(page, grid);
      assert.equal(now.url, states[0].url);
      assert.deepEqual(now.rows, states[0].rows);
    });

    it('Forward twice returns to the second page', async () => {
      await page.goForward();
      await page.goForward();
      await settled(page, grid, 'cursor=o:5');
      const now = await snapshot(page, grid);
      assert.equal(now.url, states[2].url);
      assert.deepEqual(now.rows, states[2].rows);
    });

    it('reload renders the same rows and summary that the patch produced', async () => {
      await page.reload();
      await settled(page, grid, 'cursor=o:5');
      const now = await snapshot(page, grid);
      assert.equal(now.url, states[2].url);
      assert.deepEqual(now.rows, states[2].rows);
      assert.equal(now.meta, states[2].meta);
    });

    it('keeps focus inside the grid after a keyboard click and Back', async () => {
      await page.goto(base + '/kit/grid/remote?sort=Build&dir=asc&size=5');
      await page.locator(`#${grid.id}`).getByRole('link', { name: /next/i }).first().focus();
      await page.keyboard.press('Enter');
      await pushed(page, grid, 'cursor=o:5', /cursor=/);
      assert.equal((await snapshot(page, grid)).activeInGrid, true);
      await page.goBack();
      await settled(page, grid, 'cursor=start');
      assert.equal((await snapshot(page, grid)).activeInGrid, true);
    });

    it('drops focus to the body after a reload, because the browser starts a new document', async () => {
      await page.reload();
      assert.equal((await snapshot(page, grid)).active, 'body');
    });

    it('raises no console errors', () => assert.deepEqual(errors, []));
  });

  describe(`scroll position after a grid click at ${viewport.name} width`, () => {
    const grid = grids.remote;
    let context, page;
    before(async () => ({ context, page } = await open(viewport)));
    after(() => context.close());

    it('a sort leaves the shell where it was and emits scope patch', async () => {
      await page.locator(`#${grid.id}`).scrollIntoViewIfNeeded();
      const before = await shellScroll(page);
      assert.ok(before > 0);
      await page.evaluate(() => {
        window.__navEvents = [];
        window.__navListener = e => window.__navEvents.push({ type: e.detail?.type, scope: e.detail?.scope });
        window.addEventListener('hyper:navigate', window.__navListener);
      });
      await sortLink(page, grid, 0).click();
      await pushed(page, grid, 'sort=Build (Ascending)', /sort=Build/);
      const navEvents = await page.evaluate(() => {
        window.removeEventListener('hyper:navigate', window.__navListener);
        return window.__navEvents;
      });
      assert.equal(await shellScroll(page), before);
      assert.deepEqual(navEvents, [{ type: 'push', scope: 'patch' }]);
    });

    it('Back does not move the shell once the user has scrolled', async () => {
      await page.locator(`#${grid.id}`).scrollIntoViewIfNeeded();
      await page.locator(`#${grid.id}`).getByRole('link', { name: /next/i }).first().click();
      await pushed(page, grid, 'cursor=o:5', /cursor=/);
      await page.locator(`#${grid.id}`).scrollIntoViewIfNeeded();
      const before = await shellScroll(page);
      await page.goBack();
      await settled(page, grid, 'cursor=start');
      assert.equal(await shellScroll(page), before);
    });

    it('a page link navigation emits scope page and resets shell scroll to 0', async () => {
      await page.locator(`#${grid.id}`).scrollIntoViewIfNeeded();
      assert.ok((await shellScroll(page)) > 0);
      await page.evaluate(() => {
        window.__navEvents = [];
        window.__navListener = e => window.__navEvents.push({ type: e.detail?.type, scope: e.detail?.scope });
        window.addEventListener('hyper:navigate', window.__navListener);
      });
      const menuBtn = page.locator('.ui-shell-menu');
      if (await menuBtn.isVisible()) await menuBtn.click();
      await page.click('#nav a[href="/todos"]');
      await page.waitForURL(url => url.pathname === '/todos');
      await page.waitForTimeout(200);
      const navEvents = await page.evaluate(() => {
        window.removeEventListener('hyper:navigate', window.__navListener);
        return window.__navEvents;
      });
      assert.deepEqual(navEvents, [{ type: 'push', scope: 'page' }]);
      assert.equal(await shellScroll(page), 0);
    });
  });
}

const shellScroll = page => page.evaluate(() => Math.round(document.querySelector('.ui-shell-body').scrollTop));

describe('local grid history with sort, filter and page', () => {
  const grid = grids.local;
  let context, page, errors;
  before(async () => ({ context, page, errors } = await open({ width: 1280, height: 900 })));
  after(() => context.close());

  const states = [];
  it('records a sort and then a filtered second page', async () => {
    states.push(await snapshot(page, grid));
    await sortLink(page, grid, 1).click();
    await pushed(page, grid, 'sort=Summary (Ascending)', /sort=Summary/);
    states.push(await snapshot(page, grid));
    await page.getByRole('button', { name: 'Page 2 (filtered)' }).click();
    await pushed(page, grid, 'page=2, filter=e', /filter=e/);
    states.push(await snapshot(page, grid));
    assert.match(states[2].url, /^\/kit\/grid\/view\?.*filter=e/);
    assert.match(states[2].url, /page=2/);
  });

  it('Back restores the sorted first page without the filter', async () => {
    await page.goBack();
    await settled(page, grid, 'sort=Summary (Ascending)');
    const now = await snapshot(page, grid);
    assert.equal(now.url, states[1].url);
    assert.deepEqual(now.rows, states[1].rows);
    assert.match(now.meta, /filter=none/);
  });

  it('Forward restores the filtered second page', async () => {
    await page.goForward();
    await settled(page, grid, 'page=2, filter=e');
    const now = await snapshot(page, grid);
    assert.equal(now.url, states[2].url);
    assert.deepEqual(now.rows, states[2].rows);
  });

  it('reload renders the same rows and summary that the patch produced', async () => {
    await page.reload();
    await settled(page, grid, 'page=2, filter=e');
    const now = await snapshot(page, grid);
    assert.deepEqual(now.rows, states[2].rows);
    assert.equal(now.meta, states[2].meta);
  });

  it('a link opened in a new tab shows the same filter, and closing it leaves the first tab unchanged', async () => {
    const before = await snapshot(page, grid);
    const second = await context.newPage();
    await second.goto(base + before.url);
    await second.waitForSelector('#kit-grid');
    const there = await snapshot(second, grid);
    assert.equal(there.meta, before.meta);
    assert.deepEqual(there.rows, before.rows);
    await second.close();
    assert.deepEqual(await snapshot(page, grid), before);
  });

  it('raises no console errors', () => assert.deepEqual(errors, []));
});

for (const width of [1280, 390]) {
  it(`filtered history works during a live import at ${width}px`, async t => {
    const { context, page, errors } = await open({ width, height: 844 });
    t.after(() => context.close());
    const grid = grids.local;

    // Mount the Demo's own panel outside the shell so grid navigation can
    // replace the shell without removing the owner of the progress stream.
    await page.evaluate(async () => {
      const html = await (await fetch('/import')).text();
      const panel = new DOMParser().parseFromString(html, 'text/html').querySelector('#import-panel');
      document.body.append(panel);
    });
    const panel = page.locator('#import-panel');
    const progress = panel.locator('#import-percent');
    if (!await progress.count()) await panel.getByRole('button', { name: /import/i }).click();
    await progress.waitFor();
    await sortLink(page, grid, 1).click();
    await pushed(page, grid, 'sort=Summary (Ascending)', /sort=Summary/);
    const sorted = await snapshot(page, grid);
    await page.getByRole('button', { name: 'Page 2 (filtered)' }).click();
    await pushed(page, grid, 'page=2, filter=e', /filter=e/);
    const filtered = await snapshot(page, grid);
    const verify = async expected => {
      await page.waitForURL(base + expected.url);
      await settled(page, grid, expected.meta);
      assert.deepEqual((await snapshot(page, grid)).rows, expected.rows);
    };
    await page.goBack();
    await verify(sorted);
    await page.goForward();
    await verify(filtered);
    // A subsequent server patch proves navigation left the stream running.
    const current = await progress.textContent();
    await page.waitForFunction(value => {
      const percent = document.getElementById('import-percent');
      return percent && percent.textContent !== value;
    }, current, { timeout: 3000 });
    await panel.getByRole('button', { name: 'Cancel' }).click();
    await panel.getByText(/Cancelled at/).waitFor();
    await page.reload();
    await verify(filtered);
    assert.deepEqual(errors, []);
  });
}

describe('URL-bound grid journey', () => {
  it('restores descending sort, keyboard sort, filters and paging through browser history', async t => {
    const { context, page } = await open({ width: 1280, height: 900 }, '/kit/grid/view?sort=Version&dir=desc&size=2');
    t.after(() => context.close());
    const grid = grids.local;
    assert.match((await snapshot(page, grid)).meta, /sort=Version \(Descending\)/);
    const sort = sortLink(page, grid, 1);
    await sort.focus();
    await page.keyboard.press('Enter');
    await pushed(page, grid, 'sort=Summary (Ascending)', /sort=Summary/);
    await page.locator('#kit-grid input[name="filter"]').fill('e');
    await page.locator('#kit-grid button[type="submit"]').click();
    await pushed(page, grid, 'filter=e', /filter=e/);
    const filtered = await snapshot(page, grid);
    await page.locator('#kit-grid').getByRole('link', { name: /next/i }).first().click();
    await pushed(page, grid, 'page=2, filter=e', /page=2/);
    const paged = await snapshot(page, grid);
    await page.goBack();
    await settled(page, grid, 'page=1, filter=e');
    assert.deepEqual((await snapshot(page, grid)).rows, filtered.rows);
    await page.goForward();
    await settled(page, grid, 'page=2, filter=e');
    assert.deepEqual((await snapshot(page, grid)).rows, paged.rows);
    await page.reload();
    await settled(page, grid, 'page=2, filter=e');
    assert.deepEqual((await snapshot(page, grid)).rows, paged.rows);
  });

  it('uses native sort and filter navigation without JavaScript', async t => {
    const context = await browser.newContext({ javaScriptEnabled: false });
    t.after(() => context.close());
    const page = await context.newPage();
    await page.goto(base + '/kit/grid/view?sort=Version&dir=desc&size=2');
    await sortLink(page, grids.local, 1).click();
    assert.match(page.url(), /sort=Summary/);
    await page.locator('#kit-grid input[name="filter"]').fill('e');
    await page.locator('#kit-grid button[type="submit"]').click();
    assert.match(page.url(), /filter=e/);
    assert.match(await page.locator('#kit-grid-meta').innerText(), /filter=e/);
  });
});
