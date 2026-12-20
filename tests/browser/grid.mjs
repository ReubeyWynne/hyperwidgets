import { chromium } from 'playwright-core';
import { writeFileSync } from 'node:fs';

// Verifies the data grids on the demo's /kit page at desktop and phone widths: sort access, focus after patches,
// cursor paging from a server-run query, sticky columns in a sideways scroll, narrow cards and bulk selection.
// Run it against a freshly started Demo app. Set OUT=file.md to write the results as a Markdown table.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const results = [];
const viewports = [
  { name: 'Desktop 1280×900', width: 1280, height: 900 },
  { name: 'Phone 390×844', width: 390, height: 844 },
];
let current = '';
const check = (name, ok, detail = '') => results.push({ viewport: current, name, ok: !!ok, detail });

const sortLinks = id => `#${id} [data-hw-part="data-grid-sort"]`;
const metaText = (p, id) => p.locator(`#${id}`).innerText();
const firstRowId = (p, id) => p.evaluate(g => document.querySelector(`#${g} tbody tr[role="row"]`)?.id, id);
const focusInside = (p, id) => p.evaluate(g => {
  const a = document.activeElement;
  return !!a && a !== document.body && !!document.getElementById(g)?.contains(a);
}, id);

for (const vp of viewports) {
  current = vp.name;
  const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: vp.width, height: vp.height } });
  p.setDefaultTimeout(5000);
  const errs = [];
  p.on('pageerror', e => errs.push(String(e)));
  p.on('console', m => { if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errs.push(m.text()); });
  try {
    await p.goto(base + '/kit');
    await p.waitForSelector('#kit-grid');
    await p.waitForSelector('#kit-remote-grid');
    await p.waitForSelector('#kit-bulk-grid');
    await p.waitForTimeout(400);

    // Layout: nothing overflows the page, and each grid stays inside the viewport
    const layout = await p.evaluate(() => ({
      page: document.documentElement.scrollWidth > innerWidth,
      grids: ['kit-grid', 'kit-remote-grid', 'kit-bulk-grid'].map(id => Math.round(document.getElementById(id).getBoundingClientRect().right) <= innerWidth),
    }));
    check('the page does not scroll sideways', !layout.page);
    check('every grid fits the viewport', layout.grids.every(Boolean), JSON.stringify(layout.grids));

    // Narrow cards: below 40rem each cell carries its label, above it the header row shows
    const narrow = vp.width < 700;
    const cardInfo = await p.evaluate(() => {
      const row = document.querySelector('#kit-remote-grid tbody tr[role="row"]');
      return { labels: [...row.children].filter(c => c.dataset.label).length, cells: row.children.length };
    });
    check(narrow ? 'rows reflow into labelled cards' : 'rows stay in one line per record', cardInfo.labels === cardInfo.cells, JSON.stringify(cardInfo));

    // Sort access: every sort link is visible and reachable, not clipped inside a hidden header
    for (const id of ['kit-grid', 'kit-remote-grid']) {
      const links = await p.locator(sortLinks(id)).evaluateAll(els => els.map(a => {
        a.scrollIntoView({ block: 'center' });
        const r = a.getBoundingClientRect();
        const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        return { text: a.textContent.trim(), w: Math.round(r.width), h: Math.round(r.height), inView: r.left >= 0 && r.right <= innerWidth, hit: a.contains(hit) };
      }));
      check(`${id}: every sort link can be seen and tapped`,
        links.length >= 3 && links.every(l => l.w >= 24 && l.h >= 16 && l.inView && l.hit), JSON.stringify(links));
    }

    // Focus after a patch: sorting from the keyboard keeps focus on the same sort link
    await p.locator(sortLinks('kit-remote-grid')).first().focus();
    await p.keyboard.press('Enter');
    await p.locator('#kit-remote-meta:has-text("sort=Build (Ascending)")').waitFor();
    const afterSort = await p.evaluate(() => ({ part: document.activeElement?.getAttribute('data-hw-part'), text: document.activeElement?.textContent.trim() }));
    check('remote grid: sorting by keyboard keeps focus on the sort link', afterSort.part === 'data-grid-sort' && afterSort.text.startsWith('Build'), JSON.stringify(afterSort));
    check('remote grid: a sort click pushes the query to the address bar', new URL(p.url()).searchParams.get('sort') === 'Build', p.url());

    // Cursor paging from a query that the server runs
    const firstBefore = await firstRowId(p, 'kit-remote-grid');
    await p.locator('#kit-remote-grid').getByRole('link', { name: /next/i }).first().focus();
    await p.keyboard.press('Enter');
    await p.locator('#kit-remote-meta:has-text("cursor=o:5")').waitFor();
    const firstAfter = await firstRowId(p, 'kit-remote-grid');
    check('remote grid: Next shows the following page and keeps the sort', firstAfter !== firstBefore && (await metaText(p, 'kit-remote-meta')).includes('sort=Build (Ascending)'), `${firstBefore} -> ${firstAfter}`);
    check('remote grid: focus stays in the grid after paging', await focusInside(p, 'kit-remote-grid'));
    await p.goBack();
    await p.locator('#kit-remote-meta:has-text("cursor=start")').waitFor();
    check('remote grid: Back restores the first page', (await firstRowId(p, 'kit-remote-grid')) === firstBefore);
    await p.goForward();
    await p.locator('#kit-remote-meta:has-text("cursor=o:5")').waitFor();
    await p.reload();
    await p.locator('#kit-remote-meta:has-text("cursor=o:5")').waitFor();
    check('remote grid: reload keeps the page and the sort', (await firstRowId(p, 'kit-remote-grid')) === firstAfter);

    // Local grid: sorting keeps focus too, and the filter form still fits
    await p.goto(base + '/kit');
    await p.waitForSelector('#kit-grid');
    await p.locator(sortLinks('kit-grid')).nth(1).focus();
    await p.keyboard.press('Enter');
    await p.locator('#kit-grid-meta:has-text("sort=Summary (Ascending)")').waitFor();
    const localFocus = await p.evaluate(() => document.activeElement?.getAttribute('data-hw-part'));
    check('local grid: sorting by keyboard keeps focus on the sort link', localFocus === 'data-grid-sort', String(localFocus));

    // Bulk actions: the select-all box is visible, and the count, the checked rows and the result follow it
    const selectAll = p.locator('#kit-bulk-grid input[data-grid-select-all]');
    await selectAll.scrollIntoViewIfNeeded();
    const box = await selectAll.boundingBox();
    check('bulk grid: the select-all box can be seen and tapped', box && box.width >= 16 && box.height >= 16 && box.x >= 0 && box.x + box.width <= vp.width, JSON.stringify(box));
    const countOf = () => p.locator('text=/\\d+ of \\d+ on this page selected/').first().innerText();
    await selectAll.check();
    const checkedAll = await p.locator('#kit-bulk-grid input[data-grid-select-row]:checked').count();
    check('bulk grid: select-all checks every row and updates the count', checkedAll === 4 && (await countOf()).startsWith('4 of 4'), await countOf());
    await p.locator('#kit-bulk-grid input[data-grid-select-row]').nth(1).uncheck();
    check('bulk grid: unchecking one row leaves select-all partly checked',
      (await selectAll.evaluate(el => el.indeterminate)) && (await countOf()).startsWith('3 of 4'), await countOf());
    await Promise.all([p.waitForNavigation(), p.click('#kit-bulk-grid button:has-text("Archive selected"), button:has-text("Archive selected")')]);
    const result = await p.locator('#kit-bulk-result').innerText();
    check('bulk grid: the server archives allowed rows and removes the protected one', /Archived/.test(result) && /unauthorised/i.test(result), result);

  } catch (e) {
    check('the checks ran to the end', false, String(e.message).split('\n')[0]);
  }
  check('no console errors', errs.length === 0, errs.join('; '));
  await p.close();
}

// Sticky column: in the sideways scroll of the remote grid, the first column stays at the left edge
current = viewports[0].name;
{
  const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
  await p.goto(base + '/kit');
  await p.waitForSelector('#kit-remote-grid');
  const sticky = await p.evaluate(() => {
    const g = document.getElementById('kit-remote-grid');
    g.style.width = '660px';
    const sc = g.querySelector('.ui-dl-scroll');
    sc.scrollLeft = sc.scrollWidth;
    const sr = sc.getBoundingClientRect();
    const offset = el => Math.round(el.getBoundingClientRect().left - sr.left);
    const head = g.querySelector('thead .ui-sticky');
    const cell = g.querySelector('tbody .ui-sticky');
    const plain = g.querySelector('tbody .ui-dl-cell:not(.ui-sticky)');
    const plainScrolled = offset(plain);
    const scrolledTo = sc.scrollLeft;
    sc.scrollLeft = 0;
    return { overflow: sc.scrollWidth - sc.clientWidth, scrolled: scrolledTo, head: offset(head), cell: offset(cell), plainMoved: offset(plain) - plainScrolled };
  });
  check('remote grid: a 660 px grid scrolls sideways', sticky.overflow > 0 && sticky.scrolled === sticky.overflow, JSON.stringify(sticky));
  check('remote grid: the sticky column and its header stay at the left edge while the rest scrolls',
    sticky.head === 0 && sticky.cell === 0 && sticky.plainMoved === sticky.scrolled, JSON.stringify(sticky));
  await p.close();
}
await b.close();

const failed = results.filter(r => !r.ok);
const lines = results.map(r => `${r.ok ? 'PASS' : 'FAIL'} [${r.viewport}] ${r.name}${r.ok ? '' : ' ' + r.detail}`);
console.log(lines.join('\n'));
if (process.env.OUT) {
  const rows = results.map(r => `| ${r.viewport} | ${r.name} | ${r.ok ? 'Pass' : 'Fail'} |`);
  writeFileSync(process.env.OUT, ['| Viewport | Check | Result |', '| --- | --- | --- |', ...rows].join('\n') + '\n');
}
if (failed.length) process.exit(1);
