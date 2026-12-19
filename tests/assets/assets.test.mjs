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
