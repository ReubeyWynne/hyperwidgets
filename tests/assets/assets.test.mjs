import { test, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';
import { fileURLToPath } from 'node:url';
import { checkSelectors } from './selectors.mjs';

let browser;
before(async () => {
  browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
});
after(async () => {
  await browser?.close();
});

async function fixture(t, html, asset) {
  const page = await browser.newPage();
  const errors = [];
  page.on('pageerror', (error) => errors.push(error.message));
  t.after(async () => {
    await page.close();
    assert.deepEqual(errors, []);
  });
  page.setDefaultTimeout(3000);
  await page.setContent(html);
  await page.addScriptTag({ path: fileURLToPath(new URL('../../' + asset, import.meta.url)) });
  return page;
}

test('search wraps keyboard selection and leaves typing alone', async (t) => {
  const page = await fixture(
    t,
    `<input id="outside"><dialog data-search-dialog>
    <input data-search-input><div role="listbox">
    <button id="first" role="option">First</button><button id="last" role="option">Last</button>
    </div></dialog>`,
    'Hyper.UI/Scripts/search.js',
  );
  await page.focus('#outside');
  await page.keyboard.press('/');
  assert.equal(await page.inputValue('#outside'), '/');
  await page.keyboard.press('Control+k');
  const query = page.locator('[data-search-input]:focus');
  await query.waitFor();
  await page.keyboard.press('ArrowUp');
  assert.equal(await query.getAttribute('aria-activedescendant'), 'last');
  await page.keyboard.press('ArrowDown');
  assert.equal(await query.getAttribute('aria-activedescendant'), 'first');
  await page.keyboard.press('Enter');
  await page.locator('dialog').waitFor({ state: 'hidden' });
});

test('command palette skips disabled commands and blocks activation', async (t) => {
  const page = await fixture(
    t,
    `<button id="opener" command="show-modal" commandfor="pal">Open</button>
    <dialog id="pal" data-search-dialog>
      <input data-search-input>
      <div role="listbox">
        <button id="first" role="option" aria-disabled="true">Disabled aria</button>
        <button id="second" role="option">Enabled one</button>
        <button id="third" role="option" disabled>Disabled native</button>
        <button id="fourth" role="option">Enabled two</button>
      </div>
    </dialog>`,
    'Hyper.UI/Scripts/search.js',
  );
  await page.evaluate(() => {
    globalThis.hits = [];
    for (const el of globalThis.document.querySelectorAll('[role="option"]')) {
      el.addEventListener('click', () => globalThis.hits.push(el.id));
    }
  });
  await page.focus('#opener');
  await page.keyboard.press('Control+k');
  const query = page.locator('[data-search-input]:focus');
  await query.waitFor();
  await page.keyboard.press('ArrowDown');
  assert.equal(await query.getAttribute('aria-activedescendant'), 'second');
  await page.keyboard.press('ArrowDown');
  assert.equal(await query.getAttribute('aria-activedescendant'), 'fourth');
  await page.keyboard.press('ArrowUp');
  assert.equal(await query.getAttribute('aria-activedescendant'), 'second');
  await page.click('#first', { force: true });
  assert.equal(await page.evaluate(() => globalThis.document.getElementById('pal').open), true);
  assert.deepEqual(await page.evaluate(() => globalThis.hits), []);
  await page.focus('[data-search-input]');
  await page.keyboard.press('Escape');
  await page.locator('dialog').waitFor({ state: 'hidden' });
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'opener');
});

test('command palette filters locally, hides empty groups and skips hidden options', async (t) => {
  const page = await fixture(
    t,
    `<button id="trigger">Trigger</button>
    <dialog id="pal" data-search-dialog data-palette-filter="local">
      <input data-search-input>
      <div data-palette-status role="status">3 commands</div>
      <div role="listbox">
        <div data-palette-group id="g-actions">
          <button id="a1" role="option" data-command-search="Archive release Actions">Archive release</button>
          <button id="a2" role="option" data-command-search="Publish release Actions" disabled>Publish release</button>
        </div>
        <div data-palette-group id="g-nav">
          <button id="n1" role="option" data-command-search="Todos list Navigate">Todos</button>
        </div>
      </div>
      <p data-palette-empty hidden>No matching commands.</p>
    </dialog>`,
    'Hyper.UI/Scripts/search.js',
  );
  await page.focus('#trigger');
  await page.keyboard.press('Control+k');
  const query = page.locator('[data-search-input]:focus');
  await query.waitFor();
  await query.fill('todos');
  assert.equal(await page.locator('#g-actions').evaluate((el) => el.hidden), true);
  assert.equal(await page.locator('#g-nav').evaluate((el) => el.hidden), false);
  assert.equal(await page.locator('[data-palette-empty]').evaluate((el) => el.hidden), true);
  assert.equal(await page.locator('[data-palette-status]').textContent(), '1 matching command');
  await page.keyboard.press('ArrowDown');
  assert.equal(await query.getAttribute('aria-activedescendant'), 'n1');
  await query.fill('zzzzz');
  assert.equal(await page.locator('[data-palette-empty]').evaluate((el) => el.hidden), false);
  assert.equal(await page.locator('[data-palette-status]').textContent(), '0 matching commands');
  assert.equal(await query.getAttribute('aria-activedescendant'), null);
  await page.keyboard.press('Escape');
  await page.locator('dialog').waitFor({ state: 'hidden' });
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'trigger');
});

test('command palette restores focus when opened with commandfor button', async (t) => {
  const page = await fixture(
    t,
    `<button id="cmd-btn" command="show-modal" commandfor="pal">Open palette</button>
    <dialog id="pal" data-search-dialog>
      <input data-search-input autofocus>
      <div role="listbox"><button id="opt" role="option">Go</button></div>
    </dialog>`,
    'Hyper.UI/Scripts/search.js',
  );
  await page.click('#cmd-btn');
  await page.locator('[data-search-input]:focus').waitFor();
  await page.keyboard.press('Escape');
  await page.locator('dialog').waitFor({ state: 'hidden' });
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'cmd-btn');
});

test('copy reports successful writes and denied permission', async (t) => {
  const page = await fixture(
    t,
    '<button data-copy="a &amp; b"><span data-copy-label>Copy</span></button>',
    'Hyper/Scripts/hyper-clipboard.js',
  );
  await page.evaluate(() =>
    Object.defineProperty(navigator, 'clipboard', {
      configurable: true,
      value: {
        writeText: async (text) => {
          globalThis.copied = text;
        },
      },
    }),
  );
  await page.click('button');
  await page.getByText('Copied').waitFor();
  assert.equal(await page.evaluate(() => globalThis.copied), 'a & b');
  await page.evaluate(() => {
    navigator.clipboard.writeText = async () => {
      throw new Error('denied');
    };
  });
  await page.click('button');
  await page.getByText('Copy failed').waitFor();
});

test('consumer styles can use public hooks but cannot target private classes', () => {
  checkSelectors('[data-hw-part="dialog-body"] {color:var(--hw-ink)}', 'app.css');
  for (const selector of ['.ui-btn', ':where(.hw-t)', '[class~="ui-btn"]', String.raw`.ui\2d btn`]) {
    assert.throws(
      () => checkSelectors('@media screen { ' + selector + ' {color:red}}', 'app.css'),
      /public data-hw/,
    );
  }
});

test('keyboard focus opens a kit tooltip and moving focus closes it', async (t) => {
  const page = await fixture(
    t,
    '<button data-ui-tip="hint">Details</button><div id="hint" popover="hint">Explanation</div><button>Next</button>',
    'Hyper.UI/Scripts/kit.js',
  );
  await page.keyboard.press('Tab');
  const tip = page.locator('#hint');
  await tip.waitFor();
  await page.keyboard.press('Tab');
  await tip.waitFor({ state: 'hidden' });
});

test('the kit stylesheet accepts a consumer override without private selectors', async (t) => {
  const page = await fixture(
    t,
    '<div data-hw="code-block"><pre data-hw-part="code-block-pre"></pre></div>',
    'Hyper.UI/Scripts/kit.js',
  );
  const css = fileURLToPath(new URL('../../Hyper.UI/Styles/kit.css', import.meta.url));
  await page.addStyleTag({ path: css });
  const pre = page.locator('pre');
  assert.equal(await pre.evaluate((el) => globalThis.getComputedStyle(el).overflowX), 'auto');
  await page.addStyleTag({ content: '[data-hw-part="code-block-pre"] { padding-inline: 7px; }' });
  assert.equal(await pre.evaluate((el) => globalThis.getComputedStyle(el).paddingInlineStart), '7px');
});
