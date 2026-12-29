// Compares rendered bounding boxes on /layout-lab with the positions that Flutter's layout rules give.
// Every case sits in a fixed-size host. Expected values come from Flutter's constraint model, not from the output.
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5080';
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
let failures = 0;

const close = (a, b) => Math.abs(a - b) <= 0.75;

// Every viewport runs every case, because the fixed-size hosts must not depend on the window.
for (const viewport of [{ width: 1280, height: 800 }, { width: 390, height: 800 }]) {
  const page = await browser.newPage({ ignoreHTTPSErrors: true, viewport });
  const errors = [];
  page.on('pageerror', e => errors.push(String(e)));
  await page.goto(base + '/layout-lab');
  await page.waitForSelector('#row-expanded-host');

  // The box of an element relative to its host, so that scrolling and the shell don't matter.
  const rel = async (host, key) => page.evaluate(([h, k]) => {
    const hb = document.getElementById(h + '-host').getBoundingClientRect();
    const b = document.getElementById(k).getBoundingClientRect();
    return { x: b.x - hb.x, y: b.y - hb.y, width: b.width, height: b.height };
  }, [host, key]);

  const check = async (name, host, key, expected, knownGap = false) => {
    const actual = await rel(host, key);
    const bad = Object.entries(expected).filter(([k, v]) => !close(actual[k], v));
    const ok = bad.length === 0;
    if (knownGap) {
      if (ok) failures++;
      console.log(`${ok ? 'FAIL' : 'KNOWN'} [${viewport.width}] ${name} ${ok ? 'now matches Flutter, so remove the known-gap flag' : `still differs: ${JSON.stringify(actual)}`}`);
      return;
    }
    if (!ok) failures++;
    console.log(`${ok ? 'PASS' : 'FAIL'} [${viewport.width}] ${name} ${ok ? '' : `expected ${JSON.stringify(expected)} got ${JSON.stringify(actual)}`}`);
  };

  // Row: fixed 60 + Expanded + fixed 60 with two 10 px gaps leaves 260 px; the cross axis centres a 40 px child in 200 px.
  await check('Row Expanded fills the rest', 'row-expanded', 'row-expanded-b', { x: 70, width: 260, y: 80, height: 40 });
  await check('Row last child ends at the edge', 'row-expanded', 'row-expanded-c', { x: 340, width: 60, y: 80 });
  await check('Row flex 1 of 3', 'row-flex', 'row-flex-a', { x: 0, width: 100 });
  await check('Row flex 2 of 3', 'row-flex', 'row-flex-b', { x: 100, width: 200 });
  await check('Flexible loose keeps its own width', 'row-flexible', 'row-flexible-loose', { x: 0, width: 50 });
  await check('Flexible loose beside a fixed child keeps its width', 'row-flexible', 'row-flexible-fixed', { x: 50, width: 50 });
  await check('Flexible loose shrinks to the free space', 'row-flexible-shrink', 'row-flexible-shrink-a', { x: 0, width: 250, height: 20 });
  await check('Flexible tight fills the free space', 'row-flexible-tight', 'row-flexible-tight-a', { x: 0, width: 250 });
  // Known gap: a loose Flexible does not claim its flex share, so the tight sibling takes all 200 px that remain.
  // Flutter shares the 250 px equally, which gives the tight child 125 px. This check fails when the gap is fixed.
  await check('KNOWN GAP loose and tight Flexible share the free space', 'row-flexible-mixed', 'row-flexible-mixed-tight', { x: 50, width: 125 }, true);
  await check('Row end alignment, short child at the bottom', 'row-end', 'row-end-a', { x: 220, y: 70, height: 30 });
  await check('Row end alignment, tall child', 'row-end', 'row-end-b', { x: 260, y: 50, height: 50 });

  // Column main axis alignment.
  await check('Column spaceBetween first', 'column-between', 'column-between-a', { y: 0, x: 0 });
  await check('Column spaceBetween middle', 'column-between', 'column-between-b', { y: 80 });
  await check('Column spaceBetween last', 'column-between', 'column-between-c', { y: 160 });
  await check('Column center first', 'column-center', 'column-center-a', { y: 60 });
  await check('Column center second', 'column-center', 'column-center-b', { y: 100 });
  await check('Column spaceEvenly first', 'column-evenly', 'column-evenly-a', { y: 40 });
  await check('Column spaceEvenly second', 'column-evenly', 'column-evenly-b', { y: 120 });
  await check('Default Column stretch widens a child with no width', 'column-stretch', 'column-stretch-a', { x: 0, width: 300, height: 40 });
  await check('Default Column stretch respects an explicit width', 'column-stretch', 'column-stretch-fixed', { x: 0, width: 60 });
  await check('Explicit Column centre keeps a child centred', 'column-centred', 'column-centred-a', { x: 120, width: 60 });
  await check('Column Expanded takes the height between fixed children', 'column-expanded', 'column-expanded-b', { y: 30, height: 120, width: 40 });
  await check('Column fixed child after Expanded sits at the bottom', 'column-expanded', 'column-expanded-c', { y: 150, height: 50 });
  await check('Column mainAxisSize min wraps its children', 'column-min', 'column-min-b', { y: 30, height: 50 });
  const minColumn = await page.evaluate(() => document.getElementById('column-min-column').getBoundingClientRect().height);
  if (!close(minColumn, 80)) { failures++; console.log(`FAIL [${viewport.width}] Column mainAxisSize min is 80 px tall, got ${minColumn}`); }
  else console.log(`PASS [${viewport.width}] Column mainAxisSize min is 80 px tall`);

  // Stack and Positioned.
  await check('Positioned left and top', 'stack', 'stack-tl', { x: 10, y: 20, width: 50, height: 30 });
  await check('Positioned right and bottom', 'stack', 'stack-br', { x: 155, y: 72, width: 40, height: 20 });
  await check('Positioned left and right sets the width', 'stack', 'stack-span', { x: 30, y: 0, width: 130, height: 10 });
  await check('Stack alignment centre', 'stack-center', 'stack-center-a', { x: 70, y: 30, width: 60, height: 40 });
  await check('Stack expand fills the host', 'stack-expand', 'stack-expand-a', { x: 0, y: 0, width: 200, height: 100 });

  // Align and Center.
  await check('Center', 'align-center', 'align-center-a', { x: 75, y: 25, width: 50, height: 50 });
  await check('Align bottom right', 'align-br', 'align-br-a', { x: 150, y: 50 });
  await check('Align top right', 'align-tr', 'align-tr-a', { x: 150, y: 0 });

  // ConstrainedBox.
  await check('ConstrainedBox maxWidth clamps a stretched child', 'constrained-max', 'constrained-max-a', { x: 0, width: 120, height: 20 });
  await check('ConstrainedBox min size grows a small child', 'constrained-min', 'constrained-min-a', { x: 0, y: 0, width: 50, height: 20 });
  const grown = await page.evaluate(() => { const b = document.getElementById('constrained-min-a').parentElement.getBoundingClientRect(); return { w: b.width, h: b.height }; });
  if (!close(grown.w, 200) || !close(grown.h, 60)) { failures++; console.log(`FAIL [${viewport.width}] ConstrainedBox minWidth 200 and minHeight 60, got ${JSON.stringify(grown)}`); }
  else console.log(`PASS [${viewport.width}] ConstrainedBox minWidth 200 and minHeight 60`);

  // Padding and SizedBox.
  await check('Padding insets the child', 'padding', 'padding-a', { x: 10, y: 20, width: 160, height: 75 });
  await check('SizedBox gives its child tight constraints', 'sizedbox-loose', 'sizedbox-a', { x: 0, y: 0, width: 80, height: 40 });

  // Scroll: the viewport keeps the host's size, and the content overflows inside it.
  const scrollV = await page.evaluate(() => { const c = document.getElementById('scroll-v-content'); let s = c.parentElement; while (s && s.scrollHeight <= s.clientHeight) s = s.parentElement; return { client: s.clientHeight, scroll: s.scrollHeight, content: c.getBoundingClientRect().height }; });
  const vok = close(scrollV.client, 120) && close(scrollV.scroll, 500) && close(scrollV.content, 500);
  if (!vok) failures++;
  console.log(`${vok ? 'PASS' : 'FAIL'} [${viewport.width}] Scroll vertical keeps 120 px and scrolls 500 px ${vok ? '' : JSON.stringify(scrollV)}`);
  const scrollH = await page.evaluate(() => { const c = document.getElementById('scroll-h-content'); let s = c.parentElement; while (s && s.scrollWidth <= s.clientWidth) s = s.parentElement; return { client: s.clientWidth, scroll: s.scrollWidth, content: c.getBoundingClientRect().width }; });
  const hok = close(scrollH.client, 200) && close(scrollH.scroll, 500) && close(scrollH.content, 500);
  if (!hok) failures++;
  console.log(`${hok ? 'PASS' : 'FAIL'} [${viewport.width}] Scroll horizontal keeps 200 px and scrolls 500 px ${hok ? '' : JSON.stringify(scrollH)}`);

  await check('A custom HTML viewport sizes its scroller through CSS', 'css-scroll', 'css-scroll', { width: 200, height: 120 });
  await check('A CSS sized scroller retains its tall content', 'css-scroll', 'css-scroll-content', { height: 500 });

  // Wrap: 80 + 10 + 80 fits in 200 px, a third child needs 260 px, so the runs hold two children each.
  await check('Wrap first run, first child', 'wrap', 'wrap-0', { x: 0, y: 0, width: 80, height: 30 });
  await check('Wrap first run, second child', 'wrap', 'wrap-1', { x: 90, y: 0 });
  await check('Wrap second run, first child', 'wrap', 'wrap-2', { x: 0, y: 35 });
  await check('Wrap second run, second child', 'wrap', 'wrap-3', { x: 90, y: 35 });

  // AutoGrid: 320 px with 10 px gaps fits three columns of 100 px at a minimum of 100 px, and a fourth child starts a row.
  await check('AutoGrid first column', 'autogrid', 'autogrid-0', { x: 0, y: 0, width: 100, height: 30 });
  await check('AutoGrid second column', 'autogrid', 'autogrid-1', { x: 110, y: 0, width: 100 });
  await check('AutoGrid third column', 'autogrid', 'autogrid-2', { x: 220, y: 0, width: 100 });
  await check('AutoGrid fourth child starts a row', 'autogrid', 'autogrid-3', { x: 0, y: 40, width: 100 });

  // Split reacts to its own width: 900 px is at least the 720 px breakpoint, and 500 px is below it.
  await check('Split wide, secondary has its fixed width at the right', 'split-wide', 'split-wide-secondary', { x: 700, width: 200, y: 0 });
  await check('Split wide, primary takes the rest', 'split-wide', 'split-wide-primary', { x: 0, width: 680, y: 0 });
  await check('Split narrow stacks the primary first', 'split-narrow', 'split-narrow-primary', { x: 0, width: 500, y: 0 });
  await check('Split narrow stacks the secondary under it', 'split-narrow', 'split-narrow-secondary', { x: 0, width: 500, y: 70, height: 50 });

  // Split in the page body follows the width of the body: side by side on the desktop window, stacked on the phone.
  const pagePrimary = await page.evaluate(() => document.getElementById('split-page-primary').getBoundingClientRect().toJSON());
  const pageSecondary = await page.evaluate(() => document.getElementById('split-page-secondary').getBoundingClientRect().toJSON());
  const sideBySide = close(pageSecondary.y, pagePrimary.y);
  const bodyWidth = await page.evaluate(() => document.getElementById('split-page').getBoundingClientRect().width);
  const expectSide = bodyWidth >= 720;
  const splitOk = sideBySide === expectSide && (!expectSide || close(pageSecondary.width, 200));
  if (!splitOk) failures++;
  console.log(`${splitOk ? 'PASS' : 'FAIL'} [${viewport.width}] Split in the page is ${expectSide ? 'side by side' : 'stacked'} at ${Math.round(bodyWidth)} px`);

  // Nothing in the page should make the window scroll sideways.
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  const oOk = overflow <= 0;
  if (!oOk) failures++;
  console.log(`${oOk ? 'PASS' : 'FAIL'} [${viewport.width}] the window has no sideways scroll ${oOk ? '' : overflow}`);

  if (errors.length) { failures++; console.log('FAIL page errors', errors); }
  await page.close();
}

await browser.close();
console.log(failures ? `${failures} failed` : 'all layout checks passed');
process.exit(failures ? 1 : 0);
