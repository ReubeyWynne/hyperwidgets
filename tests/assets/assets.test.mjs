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

test('tree supports nested arrows, Home, End, Enter selection and focus after collapse', async (t) => {
  const page = await fixture(
    t,
    `<ul data-tree role="tree" aria-label="Files">
      <li data-tree-node role="none">
        <div id="src" role="treeitem" aria-expanded="true" aria-selected="false" tabindex="0">
          <button data-tree-toggle tabindex="-1">▸</button><span>src</span>
        </div>
        <ul data-tree-group role="group">
          <li data-tree-node role="none">
            <div id="sub" role="treeitem" aria-expanded="false" aria-selected="false" tabindex="-1">
              <button data-tree-toggle tabindex="-1">▸</button><span>sub</span>
            </div>
            <ul data-tree-group role="group" hidden>
              <li data-tree-node role="none">
                <div id="leaf" role="treeitem" aria-selected="false" tabindex="-1"><span>leaf.cs</span></div>
              </li>
            </ul>
          </li>
          <li data-tree-node role="none">
            <div id="main" role="treeitem" aria-selected="false" tabindex="-1"><span>main.cs</span></div>
          </li>
        </ul>
      </li>
      <li data-tree-node role="none">
        <div id="readme" role="treeitem" aria-selected="false" tabindex="-1"><span>README.md</span></div>
      </li>
    </ul>`,
    'Hyper.UI/Scripts/tree.js',
  );
  const active = () => page.evaluate(() => globalThis.document.activeElement?.id);
  await page.focus('#src');
  await page.keyboard.press('ArrowDown');
  assert.equal(await active(), 'sub');
  await page.keyboard.press('ArrowRight');
  assert.equal(await page.locator('#sub').getAttribute('aria-expanded'), 'true');
  await page.keyboard.press('ArrowRight');
  assert.equal(await active(), 'leaf');
  await page.keyboard.press('ArrowLeft');
  assert.equal(await active(), 'sub');
  await page.keyboard.press('ArrowRight');
  assert.equal(await active(), 'leaf');
  await page.keyboard.press('End');
  assert.equal(await active(), 'readme');
  await page.keyboard.press('Home');
  assert.equal(await active(), 'src');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  assert.equal(await active(), 'leaf');
  await page.click('#sub [data-tree-toggle]');
  assert.equal(await page.locator('#sub').getAttribute('aria-expanded'), 'false');
  assert.equal(await page.locator('#sub').getAttribute('tabindex'), '0');
  await page.focus('#sub');
  await page.keyboard.press('Enter');
  assert.equal(await page.locator('#sub').getAttribute('aria-selected'), 'true');
  await page.keyboard.press('ArrowLeft');
  assert.equal(await active(), 'src');
  await page.keyboard.press('ArrowLeft');
  assert.equal(await page.locator('#src').getAttribute('aria-expanded'), 'false');
  assert.equal(await active(), 'src');
});

test('lazy tree ignores stale response after collapsing during load', async (t) => {
  const page = await fixture(
    t,
    `<ul data-tree role="tree" aria-label="Lazy">
      <li data-tree-node role="none">
        <div id="branch" role="treeitem" aria-expanded="false" aria-selected="false" tabindex="0">
          <button data-tree-toggle tabindex="-1">▸</button><span>services</span>
        </div>
        <ul id="branch-group" data-tree-group role="group" data-tree-load-url="/tree/services" data-tree-load-method="GET" hidden></ul>
      </li>
    </ul>`,
    'Hyper.UI/Scripts/tree.js',
  );
  await page.evaluate(() => {
    globalThis.fetchCalls = 0;
    globalThis.fetch = () => {
      globalThis.fetchCalls += 1;
      return new Promise((resolve) => {
        globalThis.resolveFetch = () =>
          resolve({
            ok: true,
            status: 200,
            headers: { get: () => 'text/event-stream' },
            text: async () =>
              'data: elements <ul id="branch-group" data-tree-group><li data-tree-node role="none"><div id="stale-child" role="treeitem" tabindex="-1">stale</div></li></ul>\n\n',
          });
      });
    };
  });
  await page.focus('#branch');
  await page.keyboard.press('ArrowRight');
  await page.waitForFunction(() => globalThis.fetchCalls === 1);
  assert.equal(await page.locator('#branch').getAttribute('aria-busy'), 'true');
  await page.keyboard.press('ArrowLeft');
  assert.equal(await page.locator('#branch').getAttribute('aria-expanded'), 'false');
  await page.evaluate(() => globalThis.resolveFetch());
  await page.waitForTimeout(80);
  assert.equal(await page.locator('#branch').getAttribute('aria-expanded'), 'false');
  assert.equal(await page.locator('#branch-group').evaluate((el) => el.hidden), true);
  assert.equal(await page.locator('#stale-child').count(), 0);
});

test('lazy tree isolates failures per branch and supports retry', async (t) => {
  const page = await fixture(
    t,
    `<ul data-tree role="tree" aria-label="Lazy">
      <li data-tree-node role="none">
        <div id="a" role="treeitem" aria-expanded="false" aria-selected="false" tabindex="0">
          <button data-tree-toggle tabindex="-1">▸</button><span>A</span>
        </div>
        <ul id="a-group" data-tree-group role="group" data-tree-load-url="/tree/a" data-tree-load-method="GET" hidden></ul>
      </li>
      <li data-tree-node role="none">
        <div id="b" role="treeitem" aria-expanded="false" aria-selected="false" tabindex="-1">
          <button data-tree-toggle tabindex="-1">▸</button><span>B</span>
        </div>
        <ul id="b-group" data-tree-group role="group" data-tree-load-url="/tree/b" data-tree-load-method="GET" hidden></ul>
      </li>
    </ul>`,
    'Hyper.UI/Scripts/tree.js',
  );
  await page.evaluate(() => {
    globalThis.attempts = { a: 0, b: 0 };
    globalThis.fetch = async (url) => {
      if (url === '/tree/a') {
        globalThis.attempts.a += 1;
        if (globalThis.attempts.a === 1) {
          return { ok: false, status: 503, headers: { get: () => 'text/plain' }, text: async () => 'fail' };
        }
        return {
          ok: true,
          status: 200,
          headers: { get: () => 'text/event-stream' },
          text: async () =>
            'data: elements <ul id="a-group" data-tree-group><li data-tree-node role="none"><div id="a-child" role="treeitem" tabindex="-1">A1</div></li></ul>\n\n',
        };
      }
      globalThis.attempts.b += 1;
      return {
        ok: true,
        status: 200,
        headers: { get: () => 'text/event-stream' },
        text: async () =>
          'data: elements <ul id="b-group" data-tree-group><li data-tree-node role="none"><div id="b-child" role="treeitem" tabindex="-1">B1</div></li></ul>\n\n',
      };
    };
  });
  await page.click('#a [data-tree-toggle]');
  await page.click('#b [data-tree-toggle]');
  await page.locator('#b-child').waitFor();
  await page.locator('#a-group [data-tree-retry]').waitFor();
  assert.equal(await page.locator('#a-child').count(), 0);
  await page.click('#a-group [data-tree-retry]');
  await page.locator('#a-child').waitFor();
  assert.deepEqual(await page.evaluate(() => globalThis.attempts), { a: 2, b: 1 });
});

test('toasts announce repeated messages, queue overflow items and dismiss via button or Escape', async (t) => {
  const page = await fixture(
    t,
    `<button id="outside">Outside</button>
    <section id="tr" data-toast-region data-toast-max="2">
      <div data-toast-live="polite" role="status" aria-live="polite"></div>
      <div data-toast-live="assertive" role="alert" aria-live="assertive"></div>
    </section>`,
    'Hyper.UI/Scripts/toasts.js',
  );
  await page.evaluate(() => {
    const region = globalThis.document.getElementById('tr');
    const add = (id, title, msg, mode = 'polite', duration = 0, withAction = false) => {
      const el = globalThis.document.createElement('div');
      el.id = id;
      el.dataset.toast = '';
      el.dataset.toastLiveMode = mode;
      el.dataset.toastDuration = String(duration);
      el.innerHTML =
        `<span data-hw-part="toast-title">${title}</span>` +
        `<span data-hw-part="toast-message">${msg}</span>` +
        (withAction ? '<button data-toast-action>Undo</button>' : '') +
        '<button data-toast-dismiss>Dismiss</button>';
      region.appendChild(el);
    };
    globalThis.addToast = add;
    globalThis.undone = 0;
  });

  await page.evaluate(() => globalThis.addToast('t1', 'Saved', 'Changes saved.'));
  await page.waitForTimeout(80);
  const polite = page.locator('[data-toast-live="polite"]');
  assert.equal(await polite.textContent(), 'Saved. Changes saved.');
  assert.equal(await polite.getAttribute('data-toast-announce-seq'), '1');

  await page.evaluate(() => globalThis.addToast('t2', 'Saved', 'Changes saved.'));
  await page.waitForTimeout(80);
  assert.equal(await polite.textContent(), 'Saved. Changes saved.');
  assert.equal(await polite.getAttribute('data-toast-announce-seq'), '2');

  await page.evaluate(() => globalThis.addToast('t3', 'Error', 'Failed to save.', 'assertive'));
  await page.waitForTimeout(80);
  assert.equal(await page.locator('#t3').evaluate((el) => el.hidden), true);

  await page.click('#t1 [data-toast-dismiss]');
  await page.waitForTimeout(80);
  assert.equal(await page.locator('#t1').count(), 0);
  assert.equal(await page.locator('#t3').evaluate((el) => el.hidden), false);
  assert.equal(await page.locator('[data-toast-live="assertive"]').textContent(), 'Error. Failed to save.');

  await page.focus('#t2 [data-toast-dismiss]');
  await page.keyboard.press('Escape');
  await page.waitForTimeout(50);
  assert.equal(await page.locator('#t2').count(), 0);
  assert.equal(
    await page.evaluate(() => globalThis.document.activeElement?.closest('[data-toast]')?.id),
    't3',
  );
});

test('toasts pause auto-dismiss while focused and dismiss after action click', async (t) => {
  const page = await fixture(
    t,
    `<button id="outside">Outside</button>
    <section id="tr" data-toast-region data-toast-max="3">
      <div data-toast-live="polite" role="status" aria-live="polite"></div>
      <div data-toast-live="assertive" role="alert" aria-live="assertive"></div>
      <div id="auto" data-toast data-toast-live-mode="polite" data-toast-duration="220">
        <span data-hw-part="toast-message">Auto message</span>
        <button id="act" data-toast-action>Undo</button>
        <button id="dis" data-toast-dismiss>Dismiss</button>
      </div>
    </section>`,
    'Hyper.UI/Scripts/toasts.js',
  );
  await page.evaluate(() => {
    globalThis.acted = 0;
    globalThis.document.getElementById('act').addEventListener('click', () => {
      globalThis.acted += 1;
    });
  });
  await page.focus('#dis');
  await page.waitForTimeout(320);
  assert.equal(await page.locator('#auto').count(), 1);
  await page.focus('#outside');
  await page.waitForTimeout(350);
  assert.equal(await page.locator('#auto').count(), 0);

  await page.evaluate(() => {
    const el = globalThis.document.createElement('div');
    el.id = 'with-act';
    el.dataset.toast = '';
    el.dataset.toastLiveMode = 'polite';
    el.dataset.toastDuration = '0';
    el.innerHTML =
      '<span data-hw-part="toast-message">Archived</span>' +
      '<button id="act2" data-toast-action>Undo</button>' +
      '<button data-toast-dismiss>Dismiss</button>';
    globalThis.document.getElementById('tr').appendChild(el);
    globalThis.document.getElementById('act2').addEventListener('click', () => {
      globalThis.acted += 1;
    });
  });
  await page.click('#act2');
  await page.waitForTimeout(50);
  assert.equal(await page.evaluate(() => globalThis.acted), 1);
  assert.equal(await page.locator('#with-act').count(), 0);
});

test('combobox filters, skips disabled options, distinguishes duplicate labels, and handles Escape', async (t) => {
  const page = await fixture(
    t,
    `<div id="cb" data-combobox data-selected-value="" data-selected-label="">
      <input id="cb-val" type="hidden" name="reviewer" value="" data-combobox-value>
      <input id="cb-in" type="text" data-combobox-input role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="cb-list">
      <button type="button" data-combobox-toggle tabindex="-1">Toggle</button>
      <div data-combobox-status aria-live="polite"></div>
      <div id="cb-list" data-combobox-list role="listbox" hidden>
        <div id="o1" role="option" data-choice-value="usr-17" data-choice-label="Alex Smith" data-choice-search="Alex Smith Platform" aria-selected="false">Alex Smith Platform</div>
        <div id="o2" role="option" data-choice-value="usr-99" data-choice-label="Legacy Smith" data-choice-search="Legacy Smith Archived" aria-selected="false" aria-disabled="true">Legacy Smith Archived</div>
        <div id="o3" role="option" data-choice-value="usr-42" data-choice-label="Alex Smith" data-choice-search="Alex Smith Design" aria-selected="false">Alex Smith Design</div>
        <div id="o4" role="option" data-choice-value="usr-09" data-choice-label="Priya Nair" data-choice-search="Priya Nair Security" aria-selected="false">Priya Nair Security</div>
        <div data-combobox-empty hidden>No matching options.</div>
      </div>
    </div>`,
    'Hyper.UI/Scripts/combobox.js',
  );
  await page.evaluate(() => {
    globalThis.changes = [];
    const hidden = globalThis.document.getElementById('cb-val');
    hidden.addEventListener('change', () => globalThis.changes.push(hidden.value));
  });
  const input = page.locator('#cb-in');
  await input.focus();
  await input.fill('smith');
  assert.equal(await input.getAttribute('aria-expanded'), 'true');
  assert.equal(await input.getAttribute('aria-activedescendant'), 'o1');
  await page.keyboard.press('ArrowDown');
  assert.equal(await input.getAttribute('aria-activedescendant'), 'o3');
  await page.keyboard.press('ArrowDown');
  assert.equal(await input.getAttribute('aria-activedescendant'), 'o1');
  await page.keyboard.press('ArrowUp');
  assert.equal(await input.getAttribute('aria-activedescendant'), 'o3');
  await page.keyboard.press('Enter');
  assert.equal(await page.evaluate(() => globalThis.document.getElementById('cb-val').value), 'usr-42');
  assert.equal(await input.inputValue(), 'Alex Smith');
  assert.equal(await input.getAttribute('aria-expanded'), 'false');
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'cb-in');

  await input.fill('no-such-person');
  assert.equal(await page.locator('[data-combobox-empty]').evaluate((el) => el.hidden), false);
  await page.keyboard.press('Escape');
  assert.equal(await input.getAttribute('aria-expanded'), 'false');
  assert.equal(await input.inputValue(), 'Alex Smith');
  assert.equal(await page.evaluate(() => globalThis.document.getElementById('cb-val').value), 'usr-42');
  await page.keyboard.press('Escape');
  assert.equal(await input.inputValue(), '');
  assert.equal(await page.evaluate(() => globalThis.document.getElementById('cb-val').value), '');
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'cb-in');
  assert.deepEqual(await page.evaluate(() => globalThis.changes), ['usr-42', '']);
});

test('remote combobox isolates reversed A->B->A responses and ignores stale echoed queries', async (t) => {
  const page = await fixture(
    t,
    `<div id="r1" data-combobox data-combobox-mode="remote" data-combobox-url="/choices?text=__hw_choice_text__" data-combobox-method="GET" data-combobox-debounce="0" data-combobox-empty-text="No matches." data-selected-value="" data-selected-label="">
      <input id="r1-val" type="hidden" name="one" value="" data-combobox-value>
      <input id="r1-in" type="text" data-combobox-input role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="r1-list">
      <button type="button" data-combobox-toggle tabindex="-1">Toggle</button>
      <div data-combobox-status aria-live="polite"></div>
      <div id="r1-list" data-combobox-list role="listbox" hidden></div>
    </div>
    <div id="r2" data-combobox data-combobox-mode="remote" data-combobox-url="/other?text=__hw_choice_text__" data-combobox-method="GET" data-combobox-debounce="0" data-combobox-empty-text="No matches." data-selected-value="" data-selected-label="">
      <input id="r2-val" type="hidden" name="two" value="" data-combobox-value>
      <input id="r2-in" type="text" data-combobox-input role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="r2-list">
      <div data-combobox-status aria-live="polite"></div>
      <div id="r2-list" data-combobox-list role="listbox" hidden></div>
    </div>`,
    'Hyper.UI/Scripts/combobox.js',
  );
  await page.evaluate(() => {
    globalThis.pending = [];
    globalThis.fetch = (url, opts) =>
      new Promise((resolve, reject) => {
        const entry = { url, signal: opts?.signal, aborted: false, resolve, reject };
        opts?.signal?.addEventListener('abort', () => {
          entry.aborted = true;
        });
        globalThis.pending.push(entry);
      });
    globalThis.reply = (index, query, items, status = 200) => {
      const html =
        `<div data-combobox-results data-choice-query="${query}">` +
        items
          .map(
            ([id, label]) =>
              `<div id="opt-${id}" role="option" data-choice-value="${id}" data-choice-label="${label}" data-choice-search="${label}" aria-selected="false">${label}</div>`,
          )
          .join('') +
        `</div>`;
      globalThis.pending[index].resolve({
        ok: status >= 200 && status < 300,
        status,
        headers: { get: () => 'text/html' },
        text: async () => html,
      });
    };
  });

  await page.focus('#r1-in');
  await page.evaluate(() => {
    const type = (id, value) => {
      const el = globalThis.document.getElementById(id);
      el.value = value;
      el.dispatchEvent(new Event('input', { bubbles: true }));
    };
    type('r1-in', 'A');
    type('r1-in', 'B');
    type('r1-in', 'A');
    type('r2-in', 'Z');
  });
  assert.equal(await page.evaluate(() => globalThis.pending.length), 4);
  assert.equal(await page.evaluate(() => globalThis.pending[0].aborted), true);
  assert.equal(await page.evaluate(() => globalThis.pending[1].aborted), true);
  assert.equal(await page.evaluate(() => globalThis.pending[2].aborted), false);
  assert.equal(await page.evaluate(() => globalThis.pending[3].aborted), false);

  await page.evaluate(() => globalThis.reply(2, 'A', [['a3', 'Alpha Latest']]));
  await page.waitForSelector('#r1-list [data-choice-value="a3"]');
  await page.evaluate(() => globalThis.reply(0, 'A', [['a1', 'Alpha Stale']]));
  await page.evaluate(() => globalThis.reply(1, 'B', [['b2', 'Beta Stale']]));
  await page.evaluate(() => globalThis.reply(3, 'Z', [['z1', 'Zeta Other']]));
  await page.waitForSelector('#r2-list [data-choice-value="z1"]');
  await page.waitForTimeout(30);

  const r1Values = await page
    .locator('#r1-list [role="option"]')
    .evaluateAll((els) => els.map((e) => e.dataset.choiceValue));
  const r2Values = await page
    .locator('#r2-list [role="option"]')
    .evaluateAll((els) => els.map((e) => e.dataset.choiceValue));
  assert.deepEqual(r1Values, ['a3']);
  assert.deepEqual(r2Values, ['z1']);

  // Echoed query mismatch is also rejected even if sequence matched.
  await page.fill('#r1-in', 'C');
  await page.evaluate(() => globalThis.reply(4, 'WRONG', [['bad', 'Mismatch']]));
  await page.waitForTimeout(30);
  assert.equal(await page.locator('#r1-list [data-choice-value="bad"]').count(), 0);
});

test('remote combobox handles retry, cursor paging, debounce invalidation, Escape, and disposal', async (t) => {
  const page = await fixture(
    t,
    `<div id="rc" data-combobox data-combobox-mode="remote" data-combobox-url="/choices?text=__hw_choice_text__" data-combobox-cursor-url="/choices?text=__hw_choice_text__&cursor=__hw_choice_cursor__" data-combobox-method="GET" data-combobox-debounce="40" data-combobox-empty-text="No matches." data-selected-value="" data-selected-label="">
      <input id="rc-val" type="hidden" name="reviewer" value="" data-combobox-value>
      <input id="rc-in" type="text" data-combobox-input role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="rc-list">
      <button type="button" data-combobox-toggle tabindex="-1">Toggle</button>
      <div data-combobox-status aria-live="polite"></div>
      <div id="rc-list" data-combobox-list role="listbox" hidden></div>
    </div>`,
    'Hyper.UI/Scripts/combobox.js',
  );
  await page.evaluate(() => {
    globalThis.calls = [];
    globalThis.failNext = true;
    globalThis.hold = null;
    globalThis.fetch = (url, opts) => {
      const record = { url, aborted: false };
      globalThis.calls.push(record);
      opts?.signal?.addEventListener('abort', () => {
        record.aborted = true;
      });
      if (globalThis.hold) {
        return new Promise((resolve) => {
          globalThis.hold.resolve = () =>
            resolve({
              ok: true,
              status: 200,
              headers: { get: () => 'text/html' },
              text: async () =>
                '<div data-combobox-results data-choice-query="disposed"><div id="late" role="option" data-choice-value="late" data-choice-label="Late">Late</div></div>',
            });
        });
      }
      if (globalThis.failNext) {
        globalThis.failNext = false;
        return Promise.resolve({
          ok: false,
          status: 503,
          headers: { get: () => 'text/plain' },
          text: async () => 'fail',
        });
      }
      const u = new URL(url, 'http://local');
      const text = u.searchParams.get('text') || '';
      const cursor = u.searchParams.get('cursor');
      if (cursor === 'p2') {
        return Promise.resolve({
          ok: true,
          status: 200,
          headers: { get: () => 'text/html' },
          text: async () =>
            `<div data-combobox-results data-choice-query="${text}">` +
            '<div id="o2" role="option" data-choice-value="u2" data-choice-label="Second" data-choice-search="Second" aria-selected="false">Second</div>' +
            '</div>',
        });
      }
      return Promise.resolve({
        ok: true,
        status: 200,
        headers: { get: () => 'text/html' },
        text: async () =>
          `<div data-combobox-results data-choice-query="${text}" data-choice-next-cursor="p2">` +
          '<div id="o1" role="option" data-choice-value="u1" data-choice-label="First" data-choice-search="First" aria-selected="false">First</div>' +
          '</div>',
      });
    };
  });

  const input = page.locator('#rc-in');
  await input.focus();
  await input.fill('retry');
  await page.waitForSelector('#rc [data-combobox-retry]');
  await page.click('#rc [data-combobox-retry]');
  await page.waitForSelector('#rc [data-choice-value="u1"]');
  await page.waitForSelector('#rc [data-combobox-more]');
  await page.click('#rc [data-combobox-more]');
  await page.waitForSelector('#rc [data-choice-value="u2"]');
  assert.equal(await page.locator('#rc [data-combobox-more]').count(), 0);
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  assert.equal(await page.inputValue('#rc-val'), 'u2');
  assert.equal(await input.inputValue(), 'Second');

  // Escape before debounce fires cancels pending timer without fetching.
  const countBefore = await page.evaluate(() => globalThis.calls.length);
  await input.fill('debounce-cancel');
  await page.keyboard.press('Escape');
  await page.waitForTimeout(80);
  assert.equal(await page.evaluate(() => globalThis.calls.length), countBefore);
  assert.equal(await input.inputValue(), 'Second');

  // Second Escape clears selection.
  await page.keyboard.press('Escape');
  assert.equal(await page.inputValue('#rc-val'), '');

  // Disconnecting root aborts pending request.
  await page.evaluate(() => {
    globalThis.hold = {};
  });
  await input.fill('disposed');
  await page.waitForTimeout(80);
  assert.equal(await page.evaluate(() => globalThis.calls.at(-1)?.aborted), false);
  await page.evaluate(() => {
    globalThis.document.getElementById('rc').remove();
  });
  await page.waitForTimeout(20);
  assert.equal(await page.evaluate(() => globalThis.calls.at(-1)?.aborted), true);
  await page.evaluate(() => globalThis.hold.resolve?.());
});

test('multi-select combobox preserves distinct IDs across searches, enforces max, and supports keyboard removal', async (t) => {
  const page = await fixture(
    t,
    `<div id="mc" data-combobox data-combobox-multiple="true" data-combobox-name="reviewers" data-combobox-max="2" data-combobox-mode="remote" data-combobox-url="/choices?text=__hw_choice_text__" data-combobox-method="GET" data-combobox-debounce="0" data-combobox-empty-text="No matches.">
      <input type="hidden" name="reviewers.__present" value="1">
      <div data-combobox-values></div>
      <div data-combobox-chips></div>
      <input id="mc-in" type="text" data-combobox-input role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="mc-list">
      <button type="button" data-combobox-toggle tabindex="-1">Toggle</button>
      <div data-combobox-status aria-live="polite"></div>
      <div id="mc-list" data-combobox-list role="listbox" aria-multiselectable="true" hidden></div>
    </div>`,
    'Hyper.UI/Scripts/combobox.js',
  );
  await page.evaluate(() => {
    const db = [
      ['usr-17', 'Alex Smith', 'Platform'],
      ['usr-42', 'Alex Smith', 'Design'],
      ['usr-09', 'Priya Nair', 'Security'],
    ];
    globalThis.fetch = async (url) => {
      const q = new URL(url, 'http://local').searchParams.get('text') || '';
      const hits = db.filter(([, l, d]) => !q || (l + ' ' + d).toLowerCase().includes(q.toLowerCase()));
      const html =
        `<div data-combobox-results data-choice-query="${q}">` +
        hits
          .map(
            ([id, l, d]) =>
              `<div id="mc-opt-${id}" role="option" data-choice-value="${id}" data-choice-label="${l}" data-choice-description="${d}" data-choice-search="${l} ${d}" aria-selected="false">${l} ${d}</div>`,
          )
          .join('') +
        `</div>`;
      return { ok: true, status: 200, headers: { get: () => 'text/html' }, text: async () => html };
    };
  });

  const values = () =>
    page
      .locator('#mc [data-combobox-values] input[name="reviewers"]')
      .evaluateAll((els) => els.map((e) => e.value));

  const input = page.locator('#mc-in');
  await input.focus();
  await input.fill('Smith');
  await page.waitForSelector('#mc-opt-usr-17');
  await page.keyboard.press('Enter');
  assert.deepEqual(await values(), ['usr-17']);

  await input.fill('Smith');
  await page.waitForSelector('#mc-opt-usr-42');
  assert.equal(await page.locator('#mc-opt-usr-17').getAttribute('aria-selected'), 'true');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  assert.deepEqual(await values(), ['usr-17', 'usr-42']);

  // Max=2 rejects a third selection.
  await input.fill('Priya');
  await page.waitForSelector('#mc-opt-usr-09');
  await page.keyboard.press('Enter');
  assert.deepEqual(await values(), ['usr-17', 'usr-42']);
  assert.equal(
    await page.locator('#mc [data-combobox-status]').textContent(),
    'Maximum of 2 selections reached.',
  );

  // Backspace on empty input removes the last chip while keeping focus.
  await page.keyboard.press('Backspace');
  assert.deepEqual(await values(), ['usr-17']);
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'mc-in');

  // Named remove button removes final chip and keeps presence marker.
  const rmBtn = page.locator('#mc [aria-label="Remove Alex Smith (Platform)"]');
  await rmBtn.focus();
  await page.keyboard.press('Enter');
  assert.deepEqual(await values(), []);
  assert.equal(await page.locator('#mc input[name="reviewers.__present"]').inputValue(), '1');
  assert.equal(await page.evaluate(() => globalThis.document.activeElement?.id), 'mc-in');
});

test('data grid selection syncs select-all indeterminate state and page count', async (t) => {
  const page = await fixture(
    t,
    `<div id="dg" data-hw="data-grid">
      <div data-hw-part="data-grid-selection" data-grid-selection>
        <span data-grid-selection-count>1 of 2 on this page selected</span>
      </div>
      <table>
        <thead><tr><th><input id="all" type="checkbox" data-grid-select-all data-indeterminate="true"></th></tr></thead>
        <tbody>
          <tr><td><input id="r1" type="checkbox" data-grid-select-row value="1" checked></td></tr>
          <tr><td><input id="r2" type="checkbox" data-grid-select-row value="2"></td></tr>
        </tbody>
      </table>
    </div>`,
    'Hyper.UI/Scripts/kit.js',
  );

  const state = () =>
    page.evaluate(() => ({
      allChecked: globalThis.document.getElementById('all').checked,
      allIndeterminate: globalThis.document.getElementById('all').indeterminate,
      count: globalThis.document.querySelector('[data-grid-selection-count]')?.textContent,
    }));

  assert.deepEqual(await state(), {
    allChecked: false,
    allIndeterminate: true,
    count: '1 of 2 on this page selected',
  });
  await page.click('#r2');
  assert.deepEqual(await state(), {
    allChecked: true,
    allIndeterminate: false,
    count: '2 of 2 on this page selected',
  });
  await page.click('#all');
  assert.deepEqual(await state(), {
    allChecked: false,
    allIndeterminate: false,
    count: '0 of 2 on this page selected',
  });
});
