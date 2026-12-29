import { chromium, devices } from 'playwright-core';
import { mkdirSync } from 'node:fs';

// Checks the overlays, the app shell and the data list of Hyper.UI on the demo's /kit page, on a desktop and on a phone.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const shots = process.env.SHOTS ?? '/tmp/pwtest';
mkdirSync(shots, { recursive: true });
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const out = [];
const check = (n, ok, d = '') => out.push(`${ok ? 'PASS' : 'FAIL'} ${n} ${d}`);
const ignored = m => {
  const url = m.location().url ?? '';
  return url.endsWith('/favicon.ico') || url.includes('/kit/tree/archive') || url.includes('/kit/choices/reviewers');
};

// Desktop
{
  const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
  const errs = []; p.on('pageerror', e => errs.push(String(e))); p.on('console', m => { if (m.type() === 'error' && !ignored(m)) errs.push(m.text()); });
  await p.goto(base + '/kit'); await p.waitForTimeout(500);
  const btn = await p.locator('button[commandfor=kit-info]').boundingBox();
  await p.click('button[commandfor=kit-info]');
  await p.waitForTimeout(200);
  const pop = await p.locator('#kit-info').boundingBox();
  check('popover opens below its button', pop && Math.abs(pop.y - (btn.y + btn.height + 4)) < 3 && Math.abs(pop.x - btn.x) < 3, JSON.stringify({btn, pop}));
  await p.screenshot({ path: `${shots}/popover.png` });
  const info = p.locator('#kit-info');
  await p.keyboard.press('Escape');
  // Native dismissal precedes the CSS exit transition, which keeps the popover visible briefly.
  check('popover closes on Escape', !(await info.evaluate(el => el.matches(':popover-open'))));
  await info.waitFor({ state: 'hidden', timeout: 2000 });
  await p.click('button[commandfor=kit-menu]');
  await p.hover('button[data-ui-tip=kit-tip]');
  await p.waitForTimeout(200);
  check('menu items stretch to the full column width', await p.locator('#kit-menu .ui-menu-item').evaluateAll(items =>
    items.length > 0 && items.every(item =>
      Math.abs(item.getBoundingClientRect().width - item.parentElement.getBoundingClientRect().width) < 1)));
  check('tooltip shows on hover and leaves the open menu alone', (await p.locator('#kit-tip').isVisible()) && (await p.locator('#kit-menu').isVisible()));
  await p.mouse.move(0, 0);
  await p.waitForTimeout(200);
  check('tooltip hides when the pointer leaves', !(await p.locator('#kit-tip').isVisible()));
  const crumbs = await p.evaluate(() => [...document.querySelectorAll('nav.ui-crumbs')].map(n => ({
    label: n.getAttribute('aria-label'),
    current: n.querySelectorAll('[aria-current=page]').length,
    visible: [...n.querySelectorAll('li')].filter(l => getComputedStyle(l).display !== 'none').length,
    overflow: n.scrollWidth > n.clientWidth,
    widths: [n.clientWidth, n.scrollWidth, ...Array.from(n.querySelectorAll("*"), e => [e.className,e.clientWidth,e.scrollWidth])],
  })));
  check('breadcrumbs name the landmark and mark one current page', crumbs.length === 2 && crumbs.every(c => c.label && c.current === 1), JSON.stringify(crumbs));
  check('breadcrumbs show every step on a desktop without overflow', crumbs.every(c => c.visible === 4 && !c.overflow), JSON.stringify(crumbs));
  check('viewport allows the keyboard to resize content', (await p.locator('meta[name=viewport]').getAttribute('content')).includes('interactive-widget=resizes-content'));
  check('corner-shape follows the token', (await p.locator('.ui-btn').first().evaluate(e => getComputedStyle(e).cornerShape)) === 'superellipse(1)');
  await p.click('#kit-menu button:has-text("Archive")');
  await p.waitForTimeout(200);
  check('menu item runs its action', (await p.locator('text=Last action: Archived').count()) === 1);
  check('menu closes after an item', !(await p.locator('#kit-menu').isVisible()));
  const menuTrigger = p.locator('#kit-menu-trigger');
  await menuTrigger.focus();
  await p.keyboard.press('Enter');
  await p.waitForTimeout(150);
  check('menu trigger sets aria-expanded on open', (await menuTrigger.getAttribute('aria-expanded')) === 'true');
  const firstFocused = await p.evaluate(() => document.activeElement?.textContent?.trim());
  await p.keyboard.press('ArrowDown');
  const secondFocused = await p.evaluate(() => document.activeElement?.textContent?.trim());
  await p.keyboard.press('End');
  const endFocused = await p.evaluate(() => document.activeElement?.textContent?.trim());
  await p.keyboard.press('Home');
  const homeFocused = await p.evaluate(() => document.activeElement?.textContent?.trim());
  await p.keyboard.press('ArrowUp');
  const wrapUpFocused = await p.evaluate(() => document.activeElement?.textContent?.trim());
  await p.keyboard.press('ArrowDown');
  const wrapDownFocused = await p.evaluate(() => document.activeElement?.textContent?.trim());
  check('menu arrow keys wrap at both ends', wrapUpFocused === 'Delete' && wrapDownFocused === 'Duplicate', JSON.stringify({ wrapUpFocused, wrapDownFocused }));
  check('menu keyboard navigation moves focus', firstFocused === 'Duplicate' && secondFocused === 'Archive' && endFocused === 'Delete' && homeFocused === 'Duplicate', JSON.stringify({ firstFocused, secondFocused, endFocused, homeFocused }));
  const menu = p.locator('#kit-menu');
  await p.keyboard.press('Escape');
  check('menu Escape closes and clears aria-expanded', !(await menu.evaluate(el => el.matches(':popover-open'))) && (await menuTrigger.getAttribute('aria-expanded')) === 'false');
  await menu.waitFor({ state: 'hidden', timeout: 2000 });
  {
    const hover = p.locator('#kit-hover-menu');
    const trigger = p.locator('#kit-hover-menu-trigger');
    const away = () => p.mouse.move(640, 5);
    const focusId = () => p.evaluate(() => document.activeElement?.id);
    await menuTrigger.focus();
    await trigger.hover();
    await hover.waitFor({ state: 'visible' });
    await p.waitForTimeout(100);
    check('pointing at a hover menu opens it without moving the focus', (await focusId()) === 'kit-menu-trigger', await focusId());
    await hover.locator('button').last().hover();
    await p.waitForTimeout(400);
    check('a hover menu stays open while the mouse is over its items', await hover.isVisible());
    await away();
    await hover.waitFor({ state: 'hidden', timeout: 2000 });
    await p.waitForTimeout(100);
    check('a hover menu closes after the mouse leaves, and the focus stays', (await focusId()) === 'kit-menu-trigger', await focusId());
    await trigger.hover();
    await hover.waitFor({ state: 'visible' });
    await trigger.click();
    await away();
    await p.waitForTimeout(400);
    check('a click keeps a hover menu open and focuses its first item',
      (await hover.isVisible()) && (await p.evaluate(() => document.activeElement?.textContent?.trim())) === 'Profile');
    await trigger.click();
    await hover.waitFor({ state: 'hidden', timeout: 2000 });
    await away();
    await menuTrigger.click();
    await trigger.hover();
    await p.waitForTimeout(150);
    check('pointing does not close a menu that was opened with a click', (await menu.isVisible()) && !(await hover.isVisible()));
    await p.keyboard.press('Escape');
    await away();
  }
  await p.click('button[command=show-modal][commandfor=kit-dialog]');
  await p.waitForTimeout(200);
  const dlg = await p.locator('#kit-dialog').boundingBox();
  check('dialog opens centred', dlg && Math.abs(dlg.x + dlg.width/2 - 640) < 2, JSON.stringify(dlg));
  check('dialog is modal', await p.evaluate(() => document.getElementById('kit-dialog').matches(':modal')));
  check('dialog has an accessible name', await p.locator('#kit-dialog').getAttribute('aria-labelledby') === 'kit-dialog-title' && await p.locator('#kit-dialog-title').textContent() === 'Invite a teammate');
  check('field label and hint name the input', await p.locator('#kit-dialog input[type="email"]').evaluate(e => e.labels.length === 1 && e.labels[0].textContent.trim() === 'Email' && document.getElementById(e.getAttribute('aria-describedby'))?.textContent.includes('works for 7 days')));
  await p.screenshot({ path: `${shots}/dialog.png` });
  await p.click('#kit-dialog button:has-text("Send invite")');
  await p.waitForTimeout(200);
  check('dialog action runs and closes', !(await p.evaluate(() => document.getElementById('kit-dialog').open)) && (await p.locator('text=Last action: Invited').count()) === 1);
  await p.click('button[command=show-modal][commandfor=kit-sheet]');
  await p.waitForTimeout(300);
  const sheet = await p.locator('#kit-sheet .ui-sheet-panel').boundingBox();
  check('sheet is a centred dialog on desktop', sheet && Math.abs(sheet.x + sheet.width/2 - 640) < 2 && sheet.y > 100, JSON.stringify(sheet));
  await p.screenshot({ path: `${shots}/sheet-desktop.png` });
  await p.keyboard.press('Escape');
  await p.click('button[command=show-modal][commandfor=kit-side-sheet]');
  await p.waitForTimeout(500);
  const side = await p.locator('#kit-side-sheet .ui-sheet-panel').boundingBox();
  const view = p.viewportSize();
  check('side sheet fills the height at the inline end on desktop',
    side && Math.abs(side.x + side.width - view.width) < 2 && side.y === 0 && Math.abs(side.height - view.height) < 2, JSON.stringify(side));
  await p.screenshot({ path: `${shots}/side-sheet-desktop.png` });
  // The server renders a closed dialog, so a patch of an open one arrives without the open attribute.
  await p.route('**/patch-side-sheet?*', async route => {
    const html = await p.locator('#kit-side-sheet').evaluate(e => {
      const copy = e.cloneNode(true);
      copy.removeAttribute('open');
      copy.querySelector('#kit-side-sheet-title').textContent = 'Patched release';
      return copy.outerHTML.replaceAll('\n', ' ');
    });
    await route.fulfill({ contentType: 'text/event-stream', body: `event: datastar-patch-elements\ndata: elements ${html}\n\n` });
  });
  await p.evaluate(() => {
    const caller = document.createElement('div');
    caller.setAttribute('data-init', "@get('/patch-side-sheet')");
    document.body.append(caller);
  });
  await p.locator('#kit-side-sheet-title', { hasText: 'Patched release' }).waitFor();
  check('a patch leaves an open dialog open and modal', await p.locator('#kit-side-sheet').evaluate(e => e.open && e.matches(':modal')));
  await p.keyboard.press('Escape');
  await p.waitForFunction(() => !document.getElementById('kit-side-sheet').open);
  await p.locator('#kit-theme-icon').scrollIntoViewIfNeeded();
  const themeIcon = await p.locator('#kit-theme-icon').evaluate(e => {
    const shown = [...e.querySelectorAll('svg')].filter(s => s.getClientRects().length);
    const button = e.getBoundingClientRect();
    const icon = shown[0]?.getBoundingClientRect();
    return { count: shown.length, square: Math.abs(button.width - button.height),
      dx: Math.abs(icon.x + icon.width / 2 - button.x - button.width / 2), dy: Math.abs(icon.y + icon.height / 2 - button.y - button.height / 2) };
  });
  check('icon theme button is square and shows one centred icon',
    themeIcon.count === 1 && themeIcon.square < 1 && themeIcon.dx < 1 && themeIcon.dy < 1, JSON.stringify(themeIcon));
  const plain = await p.evaluate(() => {
    const button = document.createElement('button');
    button.className = 'w';
    button.style.cssText = 'width:200px;height:80px';
    button.innerHTML = '<span class="w">Plain</span>';
    document.body.append(button);
    const outer = button.getBoundingClientRect();
    const inner = button.firstChild.getBoundingClientRect();
    button.remove();
    return { dx: Math.abs(outer.x + outer.width / 2 - inner.x - inner.width / 2), dy: Math.abs(outer.y + outer.height / 2 - inner.y - inner.height / 2) };
  });
  check('a button without a kit class centres its content', plain.dx < 1 && plain.dy < 1, JSON.stringify(plain));
  check('icon theme button has a name', await p.getByRole('button', { name: 'Theme: System', exact: true }).and(p.locator('#kit-theme-icon')).count() === 1);
  await p.keyboard.press('Escape');
  check('nav column beside body', await p.locator('nav.ui-shell-nav').isVisible() && !(await p.locator('.ui-shell-menu').isVisible()));
  const head = await p.locator('.ui-dl-head').first().isVisible();
  check('data list shows header on wide', head);
  check('no console errors (desktop)', errs.length === 0, errs.join(' | '));
  await p.reload(); await p.waitForTimeout(400);
  {
    const posts = [];
    p.on('request', r => { if (r.method() !== 'GET') posts.push(r.url()); });
    const opener = p.locator('button[command=show-modal][commandfor=kit-confirm]');
    const count = async () => (await p.locator('text=/Confirmed \\d+ times/').textContent()).trim();
    await opener.focus();
    await p.keyboard.press('Enter');
    await p.waitForTimeout(150);
    check('confirm dialog opens with focus on Cancel', (await p.evaluate(() => document.activeElement?.id)) === 'kit-confirm-cancel');
    await p.keyboard.press('Escape');
    await p.waitForTimeout(150);
    check('Escape closes the confirm dialog, confirms nothing and returns focus to the trigger',
      !(await p.locator('#kit-confirm').isVisible()) && (await count()) === 'Confirmed 0 times' && posts.length === 0
      && (await p.evaluate(() => document.activeElement?.getAttribute('commandfor'))) === 'kit-confirm' && (await p.evaluate(() => document.activeElement?.getAttribute('command'))) === 'show-modal');
    await opener.click();
    await p.click('#kit-confirm-confirm');
    await p.waitForTimeout(200);
    check('confirming runs the action once and closes the dialog', (await count()) === 'Confirmed 1 times' && !(await p.locator('#kit-confirm').isVisible()));
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const tabs = p.locator('#kit-tabs [role=tab]');
    const selected = async () => p.evaluate(() => [...document.querySelectorAll('#kit-tabs [role=tab]')].map(t => t.getAttribute('aria-selected')).join());
    const shown = async () => p.evaluate(() => [...document.querySelectorAll('#kit-tabs [role=tabpanel]')].filter(e => getComputedStyle(e).display !== 'none').map(e => e.textContent.trim()).join('|'));
    check('tabs start on the first tab and show only its panel', (await selected()) === 'true,false,false' && (await shown()) === 'A summary of the release.');
    await tabs.first().focus();
    await p.keyboard.press('ArrowRight');
    const afterRight = await p.evaluate(() => document.activeElement?.id);
    await p.keyboard.press('End');
    const afterEnd = await p.evaluate(() => document.activeElement?.id);
    await p.keyboard.press('ArrowRight');
    const afterWrap = await p.evaluate(() => document.activeElement?.id);
    await p.keyboard.press('Home');
    const afterHome = await p.evaluate(() => document.activeElement?.id);
    check('tab arrow keys, Home and End move focus and wrap', afterRight === 'kit-tabs-tab-changes' && afterEnd === 'kit-tabs-tab-notes' && afterWrap === 'kit-tabs-tab-overview' && afterHome === 'kit-tabs-tab-overview', JSON.stringify({ afterRight, afterEnd, afterWrap, afterHome }));
    check('moving focus does not select a tab', (await selected()) === 'true,false,false');
    await p.keyboard.press('ArrowRight');
    await p.keyboard.press('Enter');
    await p.waitForTimeout(150);
    check('Enter selects the focused tab and shows its panel', (await selected()) === 'false,true,false' && (await shown()) === 'Swipe to close sheets. Menus stay within the window.');
    check('the selected tab is the only tab stop', (await p.evaluate(() => [...document.querySelectorAll('#kit-tabs [role=tab]')].map(t => t.tabIndex).join())) === '-1,0,-1');
    const route = await p.evaluate(() => { const n = document.querySelector('#kit-route-tabs'); return { tag: n.tagName, label: n.getAttribute('aria-label'), current: n.querySelector('[aria-current=page]')?.textContent, tabs: n.querySelectorAll('[role=tab]').length, hrefs: [...n.querySelectorAll('a')].map(a => a.getAttribute('href')).join() }; });
    check('route tabs are links in a labelled nav with the current page marked', route.tag === 'NAV' && route.label === 'Demo pages' && route.current === 'Kit' && route.tabs === 0 && route.hrefs === '/kit,/lazy,/virtual', JSON.stringify(route));
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const opener = p.locator('button[command=show-modal][commandfor=kit-palette]');
    const palette = p.locator('#kit-palette');
    const input = palette.locator('[data-search-input]');
    await opener.focus();
    await p.keyboard.press('Enter');
    await input.waitFor({ state: 'visible' });
    await p.waitForTimeout(150);
    check('command palette opens with focus in the input', await input.evaluate(el => el === document.activeElement));
    await p.keyboard.press('Escape');
    await palette.waitFor({ state: 'hidden' });
    await p.waitForTimeout(100);
    check('Escape closes the command palette and restores focus to the trigger',
      await opener.evaluate(el => el === document.activeElement));
    await opener.click();
    await input.waitFor({ state: 'visible' });
    await p.keyboard.press('ArrowDown');
    const firstActive = await input.getAttribute('aria-activedescendant');
    await p.keyboard.press('ArrowDown');
    const secondActive = await input.getAttribute('aria-activedescendant');
    check('command palette ArrowDown skips the disabled command',
      firstActive === 'kit-palette-option-0' && secondActive === 'kit-palette-option-2',
      JSON.stringify({ firstActive, secondActive }));
    await input.fill('no-such-command');
    check('command palette shows the empty state when no command matches',
      await palette.locator('[data-palette-empty]').isVisible());
    await input.fill('archive');
    await p.keyboard.press('ArrowDown');
    await p.keyboard.press('Enter');
    await palette.waitFor({ state: 'hidden' });
    await p.waitForTimeout(200);
    check('command palette Enter runs the selected action and closes',
      (await p.locator('text=Last action: Archived from palette').count()) === 1);
    await opener.click();
    await input.waitFor({ state: 'visible' });
    await input.fill('todos');
    await p.keyboard.press('ArrowDown');
    await p.keyboard.press('Enter');
    await p.waitForTimeout(500);
    check('command palette route command navigates', p.url().endsWith('/todos'), p.url());
  }
  {
    await p.goto(base + '/kit'); await p.waitForTimeout(500);
    const active = () => p.evaluate(() => document.activeElement?.id);
    await p.locator('#kit-tree [tabindex="0"]').focus();
    const initial = await active();
    await p.keyboard.press('Home');
    const atHome = await active();
    await p.keyboard.press('End');
    const atEnd = await active();
    await p.keyboard.press('Home');
    await p.keyboard.press('ArrowDown');
    await p.keyboard.press('ArrowRight');
    await p.keyboard.press('ArrowRight');
    const insideChild = await active();
    await p.keyboard.press('ArrowLeft');
    const backParent = await active();
    await p.keyboard.press('ArrowLeft');
    const afterCollapse = await active();
    check('tree supports nested arrows, Home, End and focus after collapse',
      initial === 'tree-program-item' && atHome === 'tree-src-item' && atEnd === 'tree-archive-item'
      && insideChild === 'tree-button-item' && backParent === 'tree-components-item' && afterCollapse === 'tree-components-item',
      JSON.stringify({ initial, atHome, atEnd, insideChild, backParent, afterCollapse }));
    await p.locator('#tree-readme-item').focus();
    await p.keyboard.press('Enter');
    await p.waitForTimeout(200);
    check('tree Enter selects node and runs expression',
      (await p.locator('#tree-readme-item').getAttribute('aria-selected')) === 'true'
      && (await p.locator('text=Last action: Selected README.md').count()) === 1);
    await p.keyboard.press('ArrowDown');
    await p.keyboard.press('ArrowRight');
    await p.locator('#tree-services-api-item').waitFor({ state: 'visible' });
    await p.keyboard.press('ArrowRight');
    const lazyChild = await active();
    check('lazy tree branch loads children on expansion and supports keyboard navigation',
      lazyChild === 'tree-services-api-item', lazyChild);
    await p.click('#tree-archive-item [data-tree-toggle]');
    await p.locator('#tree-archive-group [data-tree-retry]').waitFor({ state: 'visible' });
    await p.click('#tree-archive-group [data-tree-retry]');
    await p.locator('#tree-archive-2025-item').waitFor({ state: 'visible' });
    check('lazy tree branch isolates failure and loads on retry',
      (await p.locator('#tree-archive-2025-item').isVisible()));
  }
  {
    // A branch that is collapsed while its children load ignores the late response
    const q = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
    let release;
    const held = new Promise(r => { release = r; });
    let heldRequests = 0;
    await q.route(/\/kit\/tree\/services/, async route => { heldRequests++; await held; await route.continue(); });
    await q.goto(base + '/kit');
    await q.waitForSelector('#tree-services-item');
    await q.locator('#tree-services-item [data-tree-toggle]').click();
    await q.waitForTimeout(300);
    await q.locator('#tree-services-item [data-tree-toggle]').click();
    release();
    await q.waitForTimeout(900);
    check('a collapsed tree branch ignores a late load',
      heldRequests === 1 && (await q.locator('#tree-services-item').getAttribute('aria-expanded')) === 'false'
      && !(await q.locator('#tree-services-api-item').isVisible().catch(() => false)),
      `requests=${heldRequests}`);
    await q.close();
  }
  for (const [locale, timezoneId] of [['en-US', 'Pacific/Kiritimati'], ['de-DE', 'America/Los_Angeles'], ['ar-EG', 'Asia/Kolkata'], ['ja-JP', 'Pacific/Pago_Pago']]) {
    // A date-only value keeps its ISO text in two cultures and across time zones from UTC-11 to UTC+14
    const ctx = await b.newContext({ ignoreHTTPSErrors: true, locale, timezoneId, viewport: { width: 1280, height: 900 } });
    const q = await ctx.newPage();
    await q.goto(base + '/kit');
    await q.fill('#kit-date', '2024-02-29');
    const typed = await q.inputValue('#kit-date');
    await q.click('button:has-text("Save date")');
    await q.locator('text=Saved date: 2024-02-29').waitFor({ timeout: 5000 }).catch(() => {});
    check(`a date keeps its ISO value for ${locale} in ${timezoneId}`,
      typed === '2024-02-29' && (await q.locator('text=Saved date: 2024-02-29').count()) === 1, typed);
    await ctx.close();
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    await p.click('button:has-text("Notify saved")');
    await p.waitForTimeout(200);
    const live = p.locator('#kit-toasts [data-toast-live="polite"]');
    const firstSeq = await live.getAttribute('data-toast-announce-seq');
    const firstText = await live.textContent();
    await p.click('button:has-text("Notify saved")');
    await p.waitForTimeout(200);
    const secondSeq = await live.getAttribute('data-toast-announce-seq');
    check('repeated toast messages re-announce in the polite live region',
      firstText === 'Saved. Changes saved.' && Number(secondSeq) > Number(firstSeq),
      JSON.stringify({ firstText, firstSeq, secondSeq }));
    await p.click('button:has-text("Notify with action")');
    await p.waitForTimeout(200);
    await p.click('#kit-toasts [data-toast-action]');
    await p.waitForTimeout(200);
    check('toast action runs and dismisses the toast', (await p.locator('text=Last action: Undid archive').count()) === 1);
    await p.click('button:has-text("Notify alert")');
    await p.waitForTimeout(200);
    check('danger toast announces assertively',
      (await p.locator('#kit-toasts [data-toast-live="assertive"]').textContent())?.includes('Deploy failed'));
    const beforeDismiss = await p.locator('#kit-toasts [data-toast-status="danger"]').count();
    await p.click('#kit-toasts [data-toast-status="danger"] [data-toast-dismiss]');
    await p.waitForTimeout(100);
    check('manual dismiss removes the toast', beforeDismiss === 1 && (await p.locator('#kit-toasts [data-toast-status="danger"]').count()) === 0);
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    await p.fill('#kit-date', '2024-02-29');
    await p.click('button:has-text("Save date")');
    await p.waitForTimeout(200);
    check('date field submits leap day as invariant ISO value', (await p.locator('text=Saved date: 2024-02-29').count()) === 1);
    await p.fill('#kit-range-start', '2024-06-10');
    await p.fill('#kit-range-end', '2024-06-05');
    const rangeWrite = p.waitForRequest(r => r.method() === 'POST' && new URL(r.url()).pathname === '/kit/date-range');
    await p.click('button:has-text("Save range")');
    const rangeSignals = (await rangeWrite).postDataJSON();
    check('date range write sends only its two named signals',
      Object.keys(rangeSignals).sort().join(',') === 'rangeEnd,rangeStart', JSON.stringify(rangeSignals));
    await p.waitForTimeout(200);
    const rangeErr = await p.locator('#kit-range-description').textContent();
    const startInvalid = await p.locator('#kit-range-start').getAttribute('aria-invalid');
    const endInvalid = await p.locator('#kit-range-end').getAttribute('aria-invalid');
    const startDesc = await p.locator('#kit-range-start').getAttribute('aria-describedby');
    const endDesc = await p.locator('#kit-range-end').getAttribute('aria-describedby');
    check('reversed date range associates the error with both controls',
      rangeErr?.includes('on or after start date') && startInvalid === 'true' && endInvalid === 'true'
      && startDesc === 'kit-range-description' && endDesc === 'kit-range-description',
      JSON.stringify({ rangeErr, startInvalid, endInvalid, startDesc, endDesc }));
    await p.locator('#kit-range-end').focus();
    await p.fill('#kit-range-end', '2024-06-10');
    await p.click('button:has-text("Save range")');
    await p.waitForTimeout(200);
    check('equal date range clears errors on both controls after correction',
      (await p.locator('text=Saved range: 2024-06-10 to 2024-06-10').count()) === 1
      && (await p.locator('#kit-range-start').getAttribute('aria-invalid')) === null
      && (await p.locator('#kit-range-end').getAttribute('aria-invalid')) === null);
    await p.fill('#kit-range-start', '');
    await p.click('button:has-text("Save range")');
    await p.waitForTimeout(200);
    check('date range allows an open start bound', (await p.locator('text=Saved range: open to 2024-06-10').count()) === 1);
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const sw = p.locator('#kit-switch input');
    const before = await sw.isChecked();
    await sw.focus();
    await p.keyboard.press('Space');
    await p.waitForTimeout(100);
    const after = await sw.isChecked();
    check('switch toggles via Space', before === false && after === true, JSON.stringify({ before, after }));
    const heights = await p.evaluate(() => ({
      normal: document.getElementById('kit-switch')?.getBoundingClientRect().height ?? 0,
      compact: document.getElementById('kit-switch-compact')?.getBoundingClientRect().height ?? 0,
    }));
    check('compact switch respects density token height', heights.compact <= 28.5 && heights.normal >= 32, JSON.stringify(heights));
    const invalidState = await p.evaluate(() => {
      const probe = document.createElement('span');
      probe.style.color = 'var(--ui-danger)';
      document.body.appendChild(probe);
      const danger = getComputedStyle(probe).color;
      probe.remove();
      const swLabel = document.getElementById('kit-switch-invalid');
      const swInput = swLabel?.querySelector('input');
      const affixInput = document.getElementById('kit-affix-input');
      return {
        danger,
        swLabelInvalid: swLabel?.getAttribute('aria-invalid'),
        swInvalid: swInput?.getAttribute('aria-invalid'),
        swBorder: swInput ? getComputedStyle(swInput).borderColor : '',
        affixInvalid: affixInput?.getAttribute('aria-invalid'),
        affixBorder: affixInput ? getComputedStyle(affixInput).borderColor : '',
      };
    });
    check('invalid switch and field affix expose aria-invalid and danger border',
      invalidState.swLabelInvalid === null && invalidState.swInvalid === 'true' && invalidState.swBorder === invalidState.danger
      && invalidState.affixInvalid === 'true' && invalidState.affixBorder === invalidState.danger,
      JSON.stringify(invalidState));
    const btnNames = await p.evaluate(() => ({
      icon: document.getElementById('kit-icon-btn')?.getAttribute('aria-label') ?? '',
      adaptive: document.getElementById('kit-adaptive-btn')?.getAttribute('aria-label') ?? '',
    }));
    check('icon and adaptive buttons expose accessible names',
      btnNames.icon === 'Open compact dialog' && btnNames.adaptive === 'Apply settings',
      JSON.stringify(btnNames));
    await p.click('#kit-icon-btn');
    await p.locator('#kit-compact').waitFor({ state: 'visible' });
    const compactOpen = await p.evaluate(() => document.getElementById('kit-compact')?.open === true);
    await p.keyboard.press('Escape');
    await p.locator('#kit-compact').waitFor({ state: 'hidden' });
    check('compact dialog opens and closes on Escape', compactOpen && !(await p.evaluate(() => document.getElementById('kit-compact')?.open)));
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const grid = p.locator('#kit-grid');
    const initial = await p.evaluate(() => ({
      tableRole: document.querySelector('#kit-grid table')?.getAttribute('role'),
      headers: document.querySelectorAll('#kit-grid thead th[scope="col"][role="columnheader"]').length,
      rowIds: [...document.querySelectorAll('#kit-grid tbody tr[role="row"]')].map(r => r.id),
    }));
    check('data grid renders native table semantics and keyed rows',
      initial.tableRole === 'table' && initial.headers === 6
      && JSON.stringify(initial.rowIds) === JSON.stringify(['grid-rel-2-4-0', 'grid-rel-2-3-1', 'grid-rel-2-3-0', 'grid-rel-2-2-0']),
      JSON.stringify(initial));
    await p.click('button:has-text("Order ascending")');
    await p.waitForTimeout(250);
    const reordered = await p.evaluate(() => [...document.querySelectorAll('#kit-grid tbody tr[role="row"]')].map(r => r.id));
    check('data grid keeps stable row keys after reordering',
      JSON.stringify(reordered) === JSON.stringify(['grid-rel-2-2-0', 'grid-rel-2-3-0', 'grid-rel-2-3-1', 'grid-rel-2-4-0']),
      JSON.stringify(reordered));
    const firstAction = grid.locator('#grid-rel-2-2-0 button:has-text("Inspect")');
    await firstAction.focus();
    await p.keyboard.press('Enter');
    await p.waitForTimeout(150);
    check('data grid row action runs via keyboard', (await p.locator('text=Last action: Inspected 2.2.0').count()) === 1);
    await p.click('button:has-text("Show empty")');
    await p.locator('#kit-grid-empty').waitFor({ state: 'visible' });
    check('data grid renders empty state', await p.locator('#kit-grid-empty').isVisible() && (await p.locator('#kit-grid table').count()) === 0);
    await p.click('button:has-text("Order descending")');
    await p.locator('#grid-rel-2-4-0').waitFor({ state: 'visible' });
    const sortStates = await p.evaluate(() => [...document.querySelectorAll('#kit-grid thead th')].map(th => th.getAttribute('aria-sort')));
    check('data grid exposes aria-sort only on sortable headers',
      JSON.stringify(sortStates) === JSON.stringify(['descending', 'none', null, 'none', 'none', null]),
      JSON.stringify(sortStates));
    const versionSort = p.locator('#kit-grid thead th').nth(0).locator('[data-hw-part="data-grid-sort"]');
    await versionSort.focus();
    await p.keyboard.press('Enter');
    await p.locator('#kit-grid thead th').nth(0).and(p.locator('[aria-sort="none"]')).waitFor({ state: 'visible' });
    await p.locator('#kit-grid thead th').nth(0).locator('[data-hw-part="data-grid-sort"]').focus();
    await p.keyboard.press('Enter');
    await p.locator('#kit-grid thead th').nth(0).and(p.locator('[aria-sort="ascending"]')).waitFor({ state: 'visible' });
    const afterSortIds = await p.evaluate(() => [...document.querySelectorAll('#kit-grid tbody tr[role="row"]')].map(r => r.id));
    check('keyboard header sort cycles descending, none, ascending and keeps row keys',
      JSON.stringify(afterSortIds) === JSON.stringify(['grid-rel-2-2-0', 'grid-rel-2-3-0', 'grid-rel-2-3-1', 'grid-rel-2-4-0']),
      JSON.stringify(afterSortIds));
    await p.click('button:has-text("Page 2 (filtered)")');
    await p.locator('#kit-grid-meta:has-text("page=2, filter=e")').waitFor({ state: 'visible' });
    await p.locator('#kit-grid thead th').nth(1).locator('[data-hw-part="data-grid-sort"]').focus();
    await p.keyboard.press('Enter');
    await p.locator('#kit-grid-meta:has-text("sort=Summary (Ascending), page=1, filter=e")').waitFor({ state: 'visible' });
    check('sorting from page 2 resets pagination to page 1 and preserves filter',
      (await p.locator('#kit-grid thead th').nth(1).getAttribute('aria-sort')) === 'ascending');

    // Typed GET filters: text, enum, date range, numeric range
    await p.fill('#kit-grid input[name="filter"]', 'e');
    await p.selectOption('#kit-grid select[name="status"]', 'Success');
    await p.fill('#kit-grid input[name="shippedFrom"]', '2025-04-01');
    await p.fill('#kit-grid input[name="shippedTo"]', '2025-05-31');
    await p.fill('#kit-grid input[name="sizeKbMin"]', '175');
    await p.fill('#kit-grid input[name="sizeKbMax"]', '185');
    await p.click('#kit-grid button[type="submit"]:has-text("Apply filters")');
    await p.waitForURL('**/kit/grid/view*');
    const filteredIds = await p.evaluate(() => [...document.querySelectorAll('#kit-grid tbody tr[role="row"]')].map(r => r.id));
    check('grid filters apply text, enum, date range and numeric range',
      JSON.stringify(filteredIds) === JSON.stringify(['grid-rel-2-3-1', 'grid-rel-2-4-0']),
      JSON.stringify(filteredIds));

    // Clear ONE filter via keyboard Enter without losing the others
    await p.locator('#kit-grid [aria-label="Clear Summary filter"]').focus();
    await p.keyboard.press('Enter');
    await p.waitForTimeout(200);
    const afterClearOne = await p.evaluate(() => ({
      filter: document.querySelector('#kit-grid input[name="filter"]')?.value ?? '',
      status: document.querySelector('#kit-grid select[name="status"]')?.value ?? '',
      shippedFrom: document.querySelector('#kit-grid input[name="shippedFrom"]')?.value ?? '',
      sizeKbMin: document.querySelector('#kit-grid input[name="sizeKbMin"]')?.value ?? '',
    }));
    check('clearing one grid filter preserves the other active filters',
      afterClearOne.filter === '' && afterClearOne.status === 'Success'
      && afterClearOne.shippedFrom === '2025-04-01' && afterClearOne.sizeKbMin === '175',
      JSON.stringify(afterClearOne));

    // Reject invalid date and numeric ranges while retaining attempted text
    await p.fill('#kit-grid input[name="shippedFrom"]', '2025-05-15');
    await p.fill('#kit-grid input[name="shippedTo"]', '2025-02-01');
    await p.fill('#kit-grid input[name="sizeKbMin"]', '200');
    await p.fill('#kit-grid input[name="sizeKbMax"]', '100');
    await p.click('#kit-grid button[type="submit"]:has-text("Apply filters")');
    await p.waitForURL('**/kit/grid/view*shippedFrom=2025-05-15*');
    const invalidRange = await p.evaluate(() => ({
      dateInvalid: document.querySelector('#kit-grid input[name="shippedFrom"]')?.getAttribute('aria-invalid'),
      dateVal: document.querySelector('#kit-grid input[name="shippedFrom"]')?.value ?? '',
      numInvalid: document.querySelector('#kit-grid input[name="sizeKbMin"]')?.getAttribute('aria-invalid'),
      numVal: document.querySelector('#kit-grid input[name="sizeKbMin"]')?.value ?? '',
      errors: [...document.querySelectorAll('#kit-grid .ui-field-error')].map(e => e.textContent?.trim()),
    }));
    check('invalid date and numeric ranges keep attempts and show errors',
      invalidRange.dateInvalid === 'true' && invalidRange.dateVal === '2025-05-15'
      && invalidRange.numInvalid === 'true' && invalidRange.numVal === '200'
      && invalidRange.errors.length === 2,
      JSON.stringify(invalidRange));

    // A query change pushes its URL, so back, forward, reload and a shared link restore it
    await p.goto(base + '/kit');
    await p.locator('#kit-grid-meta').waitFor();
    const meta = () => p.locator('#kit-grid-meta').innerText();
    await p.locator('#kit-grid thead th').nth(1).locator('[data-hw-part="data-grid-sort"]').click();
    await p.locator('#kit-grid-meta:has-text("sort=Summary (Ascending)")').waitFor();
    const sortedUrl = new URL(p.url());
    check('a grid sort click pushes the typed route URL',
      sortedUrl.pathname === '/kit/grid/view' && sortedUrl.searchParams.get('sort') === 'Summary' && sortedUrl.searchParams.get('dir') === 'asc'
      && !sortedUrl.search.includes('datastar'), p.url());
    const sizes = await p.evaluate(async () => {
      const ds = { headers: { 'Datastar-Request': 'true' } };
      const [grid, page] = await Promise.all([
        fetch('/kit/grid/view?sort=Summary&dir=asc&page=1&size=25', ds).then(r => r.text()),
        fetch('/kit', ds).then(r => r.text()),
      ]);
      return { grid: grid.length, page: page.length };
    });
    check('a grid click sends only the grid, far less than the page', sizes.grid < sizes.page / 3, JSON.stringify(sizes));
    await p.goBack();
    await p.locator('#kit-grid-meta:has-text("sort=Version (Descending)")').waitFor();
    check('back restores the previous grid query', new URL(p.url()).pathname === '/kit', p.url());
    await p.goForward();
    await p.locator('#kit-grid-meta:has-text("sort=Summary (Ascending)")').waitFor();
    check('forward restores the sorted grid query', new URL(p.url()).pathname === '/kit/grid/view', p.url());
    await p.reload();
    await p.locator('#kit-grid-meta:has-text("sort=Summary (Ascending)")').waitFor();
    check('reload keeps the grid query', (await meta()).includes('sort=Summary (Ascending)'), await meta());
    const shared = await b.newPage({ ignoreHTTPSErrors: true });
    await shared.goto(sortedUrl.href);
    await shared.locator('#kit-grid-meta:has-text("sort=Summary (Ascending)")').waitFor();
    check('a shared grid link opens the same query in a new tab',
      (await shared.locator('#kit-grid thead th').nth(1).getAttribute('aria-sort')) === 'ascending');
    await shared.close();

    await p.goto(base + '/kit');
  }
  {
    await p.waitForSelector('#kit-bulk-grid');
    const row231 = p.locator('#kit-bulk-grid input[data-grid-select-row][value="bulk-rel-2-3-1"]');
    await row231.focus();
    await p.keyboard.press('Space');
    const partialState = await p.evaluate(() => ({
      indeterminate: document.querySelector('#kit-bulk-grid [data-grid-select-all]')?.indeterminate ?? false,
      count: document.querySelector('#kit-bulk-grid [data-grid-selection-count]')?.textContent?.trim() ?? '',
    }));
    check('bulk selection keyboard Space updates indeterminate select-all and count',
      partialState.indeterminate === true && partialState.count === '1 of 4 on this page selected',
      JSON.stringify(partialState));

    await p.locator('#kit-bulk-grid input[data-grid-select-row][value="bulk-rel-2-4-0"]').check();
    await p.click('button[type="submit"]:has-text("Archive selected")');
    await p.waitForURL('**/kit/grid/bulk*');
    const bulkResult = (await p.locator('#kit-bulk-result').textContent())?.trim() ?? '';
    const protectedChecked = await p.locator('#kit-bulk-grid input[data-grid-select-row][value="bulk-rel-2-4-0"]').isChecked();
    const validChecked = await p.locator('#kit-bulk-grid input[data-grid-select-row][value="bulk-rel-2-3-1"]').isChecked();
    check('bulk action handler reauthorises rows and removes unauthorised protected row',
      bulkResult.includes('Archived: bulk-rel-2-3-1') && bulkResult.includes('Removed unauthorised: bulk-rel-2-4-0')
      && !protectedChecked && validChecked,
      JSON.stringify({ bulkResult, protectedChecked, validChecked }));
    await p.goto(base + '/kit');
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const total = p.locator('#kit-pager-total');
    check('numbered pager starts on page 1 with Previous disabled',
      (await total.locator('[data-hw-part="pager-status"]').textContent())?.trim() === 'Page 1 of 3 (6 items)'
      && (await total.locator('[aria-label="Previous page"]').getAttribute('aria-disabled')) === 'true');
    await total.locator('[aria-label="Next page"]').focus();
    await p.keyboard.press('Enter');
    await total.locator('text=Page 2 of 3 (6 items)').waitFor({ state: 'visible' });
    await total.locator('[aria-label="Next page"]').click();
    await total.locator('text=Page 3 of 3 (6 items)').waitFor({ state: 'visible' });
    check('numbered pager disables Next on last page',
      (await total.locator('[aria-label="Next page"]').getAttribute('aria-disabled')) === 'true');
    await total.locator('[aria-label="4 per page"]').click();
    await total.locator('text=Page 1 of 2 (6 items)').waitFor({ state: 'visible' });
    check('changing page size resets numbered pager to page 1',
      (await total.locator('[data-hw-part="pager-status"]').textContent())?.trim() === 'Page 1 of 2 (6 items)');

    const unknown = p.locator('#kit-pager-unknown');
    const unkStatus1 = (await unknown.locator('[data-hw-part="pager-status"]').textContent())?.trim() ?? '';
    check('unknown-total pager omits total count and disables Previous',
      unkStatus1 === 'Page 1' && !unkStatus1.includes(' of ')
      && (await unknown.locator('[aria-label="Previous page"]').getAttribute('aria-disabled')) === 'true');
    await unknown.locator('[aria-label="Next page"]').click();
    await unknown.locator('[data-hw-part="pager-status"]:has-text("Page 2")').waitFor({ state: 'visible' });
    check('unknown-total pager disables Next on last page',
      (await unknown.locator('[aria-label="Next page"]').getAttribute('aria-disabled')) === 'true');

    const cursor = p.locator('#kit-pager-cursor');
    check('cursor pager starts with Previous disabled and Next enabled',
      (await cursor.locator('[aria-label="Previous page"]').getAttribute('aria-disabled')) === 'true'
      && (await cursor.locator('[aria-label="Next page"]').getAttribute('href'))?.includes('tok%3A2'));
    await cursor.locator('[aria-label="Next page"]').click();
    await cursor.locator('a[aria-label="Previous page"]').waitFor({ state: 'visible' });
    await cursor.locator('[aria-label="Next page"]').click();
    await cursor.locator('[aria-label="Next page"][aria-disabled="true"]').waitFor({ state: 'visible' });
    await cursor.locator('[aria-label="Previous page"]').click();
    await cursor.locator('a[aria-label="Next page"]').waitFor({ state: 'visible' });
    check('cursor pager navigates forward and back across opaque cursors',
      (await cursor.locator('[aria-label="Next page"]').getAttribute('href'))?.includes('tok%3A3'));
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const input = p.locator('#kit-combobox-input');
    await input.focus();
    await input.fill('Smith');
    await p.keyboard.press('ArrowDown');
    await p.keyboard.press('Enter');
    await p.waitForTimeout(150);
    check('combobox selects second duplicate-label option and keeps focus',
      (await input.inputValue()) === 'Alex Smith'
      && (await p.locator('#kit-combobox [data-combobox-value]').inputValue()) === 'usr-42'
      && (await p.evaluate(() => document.activeElement?.id)) === 'kit-combobox-input');
    await p.click('button:has-text("Save reviewer")');
    await p.waitForTimeout(200);
    check('combobox submits selected ID to server', (await p.locator('text=Saved reviewer: usr-42').count()) === 1);
    await input.fill('no-match');
    check('combobox shows empty state for unmatched query', await p.locator('#kit-combobox [data-combobox-empty]').isVisible());
    await p.keyboard.press('Escape');
    check('combobox first Escape closes and restores selected label',
      (await input.getAttribute('aria-expanded')) === 'false'
      && (await input.inputValue()) === 'Alex Smith'
      && (await p.evaluate(() => document.activeElement?.id)) === 'kit-combobox-input');
    await p.keyboard.press('Escape');
    check('combobox second Escape clears selection and keeps focus',
      (await input.inputValue()) === ''
      && (await p.locator('#kit-combobox [data-combobox-value]').inputValue()) === ''
      && (await p.evaluate(() => document.activeElement?.id)) === 'kit-combobox-input');
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const det = await p.evaluate(() => {
      const el = document.getElementById('kit-progress');
      return {
        tag: el?.tagName,
        value: el?.getAttribute('value'),
        max: el?.getAttribute('max'),
        label: el?.getAttribute('aria-label'),
        hook: el?.getAttribute('data-hw'),
      };
    });
    check('progress renders native determinate <progress> with accessible label',
      det.tag === 'PROGRESS' && det.value === '64' && det.max === '100' && det.label === 'Release upload' && det.hook === 'progress',
      JSON.stringify(det));
    const ind = await p.evaluate(() => {
      const el = document.getElementById('kit-progress-indeterminate');
      return {
        tag: el?.tagName,
        hasValue: el?.hasAttribute('value'),
        matchesIndeterminate: el?.matches(':indeterminate') ?? false,
        label: el?.getAttribute('aria-label'),
      };
    });
    check('indeterminate progress omits value and matches :indeterminate',
      ind.tag === 'PROGRESS' && !ind.hasValue && ind.matchesIndeterminate && ind.label === 'Syncing replicas',
      JSON.stringify(ind));
    await p.emulateMedia({ reducedMotion: 'reduce' });
    const animReduced = await p.evaluate(() => getComputedStyle(document.getElementById('kit-progress-indeterminate')).animationName);
    await p.emulateMedia({ reducedMotion: 'no-preference' });
    check('indeterminate progress disables animation under prefers-reduced-motion: reduce',
      animReduced === 'none', animReduced);
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const input = p.locator('#kit-remote-combobox-input');
    const list = p.locator('#kit-remote-combobox-list');

    // 1. Reversed A -> B -> A responses arriving in order 3, 1, 2
    const routes = [];
    const routePattern = '**/kit/choices/reviewers*';
    await p.route(routePattern, async route => {
      const u = new URL(route.request().url());
      const q = u.searchParams.get('text') ?? '';
      let release;
      const gate = new Promise(resolve => { release = resolve; });
      routes.push({ q, route, release });
      await gate;
    });
    const makeHtml = (q, id, label) =>
      `<div data-combobox-results data-choice-query="${q}"><div id="kit-remote-combobox-opt-${id}" class="ui-combobox-option" data-hw-part="combobox-option" role="option" data-choice-value="${id}" data-choice-label="${label}" data-choice-search="${label}" aria-selected="false">${label}</div></div>`;

    await input.focus();
    await input.fill('A');
    await p.waitForTimeout(140);
    await input.fill('B');
    await p.waitForTimeout(140);
    await input.fill('A');
    await p.waitForTimeout(140);
    // Abort might prevent a request from arriving if it was still in debounce; release in reverse order (3, 1, 2)
    const lastIdx = routes.length - 1;
    if (lastIdx >= 0) {
      await routes[lastIdx].route.fulfill({ status: 200, contentType: 'text/html', body: makeHtml('A', 'a-latest', 'Alpha Latest') }).catch(() => {});
      routes[lastIdx].release();
    }
    await list.locator('[data-choice-value="a-latest"]').waitFor({ state: 'visible' });
    for (let i = 0; i < lastIdx; i++) {
      await routes[i].route.fulfill({ status: 200, contentType: 'text/html', body: makeHtml(routes[i].q, `stale-${i}`, `Stale ${routes[i].q}`) }).catch(() => {});
      routes[i].release();
    }
    await p.waitForTimeout(100);
    const afterReversed = await list.locator('[role="option"]').evaluateAll(els => els.map(e => e.dataset.choiceValue));
    check('remote combobox keeps only the latest response after reversed replies',
      JSON.stringify(afterReversed) === JSON.stringify(['a-latest']),
      JSON.stringify({ captured: routes.length, afterReversed }));
    await p.unroute(routePattern);

    // 2. Server fail-once retry followed by keyboard selection and submission
    await p.reload(); await p.waitForTimeout(400);
    const rInput = p.locator('#kit-remote-combobox-input');
    const rList = p.locator('#kit-remote-combobox-list');
    await rInput.focus();
    await rInput.fill('retry');
    await rList.locator('[data-combobox-retry]').waitFor({ state: 'visible' });
    await rList.locator('[data-combobox-retry]').click();
    await rList.locator('[data-choice-value="usr-retry"]').waitFor({ state: 'visible' });
    await rInput.focus();
    await p.keyboard.press('Enter');
    await p.waitForTimeout(100);
    await p.click('button:has-text("Save remote reviewer")');
    await p.waitForTimeout(200);
    check('remote combobox retries after failure and submits selected ID',
      (await p.locator('text=Saved remote reviewer: usr-retry').count()) === 1
      && (await rInput.inputValue()) === 'Retry Reviewer');

    // 3. Cursor pagination loads additional options
    await rInput.fill('');
    await rList.locator('[data-combobox-more]').waitFor({ state: 'visible' });
    const page1Count = await rList.locator('[role="option"]').count();
    await rList.locator('[data-combobox-more]').click();
    await p.waitForTimeout(200);
    const page2Count = await rList.locator('[role="option"]').count();
    check('remote combobox loads more options via cursor pagination',
      page1Count === 4 && page2Count > page1Count,
      JSON.stringify({ page1Count, page2Count }));
  }
  {
    await p.reload(); await p.waitForTimeout(400);
    const mInput = p.locator('#kit-multi-combobox-input');
    const mList = p.locator('#kit-multi-combobox-list');

    await mInput.focus();
    await mInput.fill('Smith');
    await mList.locator('[data-choice-value="usr-17"]').waitFor({ state: 'visible' });
    await p.keyboard.press('Enter');

    await mInput.fill('Smith');
    await mList.locator('[data-choice-value="usr-42"]').waitFor({ state: 'visible' });
    await p.keyboard.press('ArrowDown');
    await p.keyboard.press('Enter');

    await mInput.fill('Priya');
    await mList.locator('[data-choice-value="usr-09"]').waitFor({ state: 'visible' });
    await p.keyboard.press('Enter');

    // Remove Priya via Backspace on empty input
    await p.keyboard.press('Backspace');
    await p.click('button[type="submit"]:has-text("Save team")');
    await p.waitForURL('**/kit/team-reviewers*');
    const firstSave = (await p.locator('#kit-team-result').textContent())?.trim() ?? '';
    check('multi-select submits distinct duplicate-label IDs after Backspace removal',
      firstSave === 'Saved team: usr-17, usr-42', firstSave);

    // Remove Alex Smith (Design) using keyboard only on its named remove button
    const rmDesign = p.locator('#kit-multi-combobox [aria-label="Remove Alex Smith (Design)"]');
    await rmDesign.focus();
    await p.keyboard.press('Enter');
    await p.click('button[type="submit"]:has-text("Save team")');
    await p.waitForURL('**/kit/team-reviewers*');
    const secondSave = (await p.locator('#kit-team-result').textContent())?.trim() ?? '';
    check('multi-select removes chip via keyboard on named remove button',
      secondSave === 'Saved team: usr-17', secondSave);
    await p.goto(base + '/kit');
  }
  await p.close();
}

// Localised date entry in two cultures
for (const locale of ['en-GB', 'en-US']) {
  const ctx = await b.newContext({ ignoreHTTPSErrors: true, locale });
  const lp = await ctx.newPage();
  await lp.goto(base + '/kit'); await lp.waitForTimeout(400);
  await lp.fill('#kit-date', '2024-02-29');
  await lp.click('button:has-text("Save date")');
  await lp.waitForTimeout(200);
  check(`date field preserves leap day in ${locale}`, (await lp.locator('text=Saved date: 2024-02-29').count()) === 1);
  await ctx.close();
}

// Phone
{
  const ctx = await b.newContext({ ignoreHTTPSErrors: true, ...devices['iPhone 13'] });
  const p = await ctx.newPage();
  const errs = []; p.on('pageerror', e => errs.push(String(e)));
  await p.goto(base + '/kit'); await p.waitForTimeout(500);
  check('nav hidden on phone', !(await p.locator('nav.ui-shell-nav').isVisible()));
  check('data list reflows into labelled rows', await p.locator('.ui-dl-cell').first().evaluate(e => getComputedStyle(e).display === 'grid'));
  check('narrow data list retains accessible column headers', await p.locator('.ui-dl-head [role="columnheader"]').count() > 0 && await p.locator('.ui-dl-head').first().evaluate(e => getComputedStyle(e).clipPath === 'inset(50%)'));
  await p.screenshot({ path: `${shots}/kit-phone.png`, fullPage: true });
  const phoneCrumbs = await p.evaluate(() => [...document.querySelectorAll('nav.ui-crumbs')].map(n => ({
    visible: [...n.querySelectorAll('li')].filter(l => getComputedStyle(l).display !== 'none').length,
    overflow: n.scrollWidth > n.clientWidth,
    widths: [n.clientWidth, n.scrollWidth, ...Array.from(n.querySelectorAll("*"), e => [e.className,e.clientWidth,e.scrollWidth])],
  })));
  check('breadcrumbs keep the parent and the current page on a phone, in both text directions, without overflow',
    phoneCrumbs.length === 2 && phoneCrumbs.every(c => c.visible === 2 && !c.overflow), JSON.stringify(phoneCrumbs));
  const phoneTabs = await p.evaluate(() => { const l = document.querySelector('#kit-tabs .ui-tablist'); return { scrolls: l.scrollWidth > l.clientWidth, page: document.documentElement.scrollWidth > innerWidth, hit: Math.min(...[...l.children].map(t => t.getBoundingClientRect().height)) }; });
  check('tabs scroll inside their list on a phone and keep a touch-sized hit area', phoneTabs.scrolls && !phoneTabs.page && phoneTabs.hit >= 44, JSON.stringify(phoneTabs));
  await p.click('button[command=show-modal][commandfor=kit-palette]');
  await p.locator('#kit-palette').waitFor({ state: 'visible' });
  await p.waitForTimeout(200);
  const phonePalette = await p.evaluate(() => {
    const d = document.getElementById('kit-palette');
    const r = d.getBoundingClientRect();
    return { overflow: document.documentElement.scrollWidth > innerWidth, left: r.left, right: r.right, width: innerWidth, scrollOverflow: d.scrollWidth > d.clientWidth };
  });
  check('command palette fits on a phone without horizontal overflow',
    !phonePalette.overflow && !phonePalette.scrollOverflow && phonePalette.left >= 0 && phonePalette.right <= phonePalette.width + 1,
    JSON.stringify(phonePalette));
  await p.screenshot({ path: `${shots}/palette-phone.png` });
  await p.keyboard.press('Escape');
  await p.locator('#kit-palette').waitFor({ state: 'hidden' });
  const phoneTree = await p.evaluate(() => {
    const t = document.getElementById('kit-tree');
    return { overflow: document.documentElement.scrollWidth > innerWidth, treeOverflow: t.scrollWidth > t.clientWidth };
  });
  check('tree fits on a phone without horizontal overflow', !phoneTree.overflow && !phoneTree.treeOverflow, JSON.stringify(phoneTree));
  await p.click('button:has-text("Notify saved")');
  await p.locator('#kit-toasts [data-toast]').first().waitFor({ state: 'visible' });
  await p.waitForTimeout(150);
  const phoneToast = await p.evaluate(() => {
    const t = document.querySelector('#kit-toasts [data-toast]');
    const r = t.getBoundingClientRect();
    return { overflow: document.documentElement.scrollWidth > innerWidth, left: r.left, right: r.right, width: innerWidth };
  });
  check('toast fits on a phone without horizontal overflow',
    !phoneToast.overflow && phoneToast.left >= 0 && phoneToast.right <= phoneToast.width + 1,
    JSON.stringify(phoneToast));
  await p.screenshot({ path: `${shots}/toast-phone.png` });
  await p.click('#kit-toasts [data-toast-dismiss]');
  const phoneDate = await p.evaluate(() => {
    const d = document.getElementById('kit-date');
    const r = d.getBoundingClientRect();
    return { overflow: document.documentElement.scrollWidth > innerWidth, right: r.right, width: innerWidth };
  });
  check('date field fits on a phone without horizontal overflow', !phoneDate.overflow && phoneDate.right <= phoneDate.width + 1, JSON.stringify(phoneDate));
  const phoneAligned = await p.evaluate(() => {
    const adaptive = document.getElementById('kit-adaptive-btn');
    const label = adaptive?.querySelector('.ui-adaptive-label');
    const icon = adaptive?.querySelector('.ui-adaptive-icon-primary');
    const ids = ['kit-switch', 'kit-switch-compact', 'kit-switch-invalid', 'kit-icon-btn', 'kit-adaptive-btn', 'kit-affix-input'];
    const rects = ids.map(id => {
      const el = document.getElementById(id);
      const r = el?.getBoundingClientRect();
      return { id, present: Boolean(el), left: r?.left ?? -1, right: r?.right ?? Infinity };
    });
    return {
      overflow: document.documentElement.scrollWidth > innerWidth,
      width: innerWidth,
      labelDisplay: label ? getComputedStyle(label).display : '',
      iconDisplay: icon ? getComputedStyle(icon).display : '',
      ariaLabel: adaptive?.getAttribute('aria-label') ?? '',
      rects,
    };
  });
  check('adaptive button collapses to labelled icon on a phone',
    phoneAligned.labelDisplay === 'none' && phoneAligned.iconDisplay === 'block' && phoneAligned.ariaLabel === 'Apply settings',
    JSON.stringify({ labelDisplay: phoneAligned.labelDisplay, iconDisplay: phoneAligned.iconDisplay, ariaLabel: phoneAligned.ariaLabel }));
  check('aligned controls fit on a phone without horizontal overflow',
    !phoneAligned.overflow && phoneAligned.rects.every(r => r.present && r.left >= 0 && r.right <= phoneAligned.width + 1),
    JSON.stringify(phoneAligned));
  const phoneRange = await p.evaluate(() => {
    const r = document.getElementById('kit-range').getBoundingClientRect();
    return { overflow: document.documentElement.scrollWidth > innerWidth, right: r.right, width: innerWidth };
  });
  check('date range fits on a phone without horizontal overflow', !phoneRange.overflow && phoneRange.right <= phoneRange.width + 1, JSON.stringify(phoneRange));
  const phoneGrid = await p.evaluate(() => {
    const g = document.getElementById('kit-grid');
    const cell = g?.querySelector('tbody .ui-dl-cell');
    const head = g?.querySelector('.ui-dl-head');
    const filters = g?.querySelector('[data-hw-part="data-grid-filters"]');
    const fr = filters?.getBoundingClientRect();
    return {
      overflow: document.documentElement.scrollWidth > innerWidth,
      gridOverflow: g ? g.scrollWidth > g.clientWidth : true,
      filtersOverflow: filters ? filters.scrollWidth > filters.clientWidth : true,
      filtersRight: fr?.right ?? Infinity,
      width: innerWidth,
      cellDisplay: cell ? getComputedStyle(cell).display : '',
      headers: g?.querySelectorAll('.ui-dl-head [role="columnheader"]').length ?? 0,
      headClip: head ? getComputedStyle(head).clipPath : '',
      plainHeadClip: (() => { const c = g?.querySelector('.ui-dl-head > .ui-dl-cell:not(:has([data-hw-part="data-grid-sort"]))'); return c ? getComputedStyle(c).clipPath : ''; })(),
    };
  });
  check('data grid reflows on a phone without horizontal overflow',
    !phoneGrid.overflow && !phoneGrid.gridOverflow && !phoneGrid.filtersOverflow
    && phoneGrid.filtersRight <= phoneGrid.width + 1 && phoneGrid.cellDisplay === 'grid'
    && phoneGrid.headers === 6 && phoneGrid.headClip === 'none' && phoneGrid.plainHeadClip === 'inset(50%)',
    JSON.stringify(phoneGrid));
  const phoneBulk = await p.evaluate(() => {
    const g = document.getElementById('kit-bulk-grid');
    const bar = g?.querySelector('[data-hw-part="data-grid-selection"]');
    const br = bar?.getBoundingClientRect();
    return {
      overflow: document.documentElement.scrollWidth > innerWidth,
      gridOverflow: g ? g.scrollWidth > g.clientWidth : true,
      barRight: br?.right ?? Infinity,
      width: innerWidth,
    };
  });
  check('bulk selection grid fits on a phone without horizontal overflow',
    !phoneBulk.overflow && !phoneBulk.gridOverflow && phoneBulk.barRight <= phoneBulk.width + 1,
    JSON.stringify(phoneBulk));
  const phonePagers = await p.evaluate(() => {
    const ids = ['kit-pager-total', 'kit-pager-unknown', 'kit-pager-cursor'];
    return ids.map(id => {
      const el = document.getElementById(id);
      const links = [...(el?.querySelectorAll('.ui-pager-link') ?? [])];
      return {
        id,
        present: Boolean(el),
        overflow: el ? el.scrollWidth > el.clientWidth : true,
        pageOverflow: document.documentElement.scrollWidth > innerWidth,
        minHit: links.length ? Math.min(...links.map(l => l.getBoundingClientRect().height)) : 0,
      };
    });
  });
  check('pagers wrap cleanly on a phone with touch-sized links',
    phonePagers.every(pg => pg.present && !pg.overflow && !pg.pageOverflow && pg.minHit >= 44),
    JSON.stringify(phonePagers));
  await p.tap('#kit-hover-menu-trigger');
  await p.waitForTimeout(400);
  const tapped = await p.locator('#kit-hover-menu').isVisible();
  await p.tap('#kit-hover-menu-trigger');
  await p.waitForTimeout(200);
  check('a tap opens and closes a hover menu', tapped && !(await p.locator('#kit-hover-menu').isVisible()));
  await p.click('#kit-combobox [data-combobox-toggle]');
  await p.locator('#kit-combobox-list').waitFor({ state: 'visible' });
  const phoneCombobox = await p.evaluate(() => {
    const c = document.getElementById('kit-combobox');
    const l = document.getElementById('kit-combobox-list');
    const cr = c?.getBoundingClientRect();
    const lr = l?.getBoundingClientRect();
    return {
      overflow: document.documentElement.scrollWidth > innerWidth,
      width: innerWidth,
      cRight: cr?.right ?? Infinity,
      lRight: lr?.right ?? Infinity,
      lLeft: lr?.left ?? -1,
    };
  });
  check('combobox and listbox fit on a phone without horizontal overflow',
    !phoneCombobox.overflow && phoneCombobox.cRight <= phoneCombobox.width + 1
    && phoneCombobox.lLeft >= 0 && phoneCombobox.lRight <= phoneCombobox.width + 1,
    JSON.stringify(phoneCombobox));
  await p.keyboard.press('Escape');
  await p.locator('#kit-combobox-list').waitFor({ state: 'hidden' });
  const phoneProgress = await p.evaluate(() => {
    const det = document.getElementById('kit-progress')?.getBoundingClientRect();
    const ind = document.getElementById('kit-progress-indeterminate')?.getBoundingClientRect();
    return {
      overflow: document.documentElement.scrollWidth > innerWidth,
      width: innerWidth,
      detRight: det?.right ?? Infinity,
      indRight: ind?.right ?? Infinity,
      detLeft: det?.left ?? -1,
      indLeft: ind?.left ?? -1,
    };
  });
  check('progress controls fit on a phone without horizontal overflow',
    !phoneProgress.overflow && phoneProgress.detLeft >= 0 && phoneProgress.detRight <= phoneProgress.width + 1
    && phoneProgress.indLeft >= 0 && phoneProgress.indRight <= phoneProgress.width + 1,
    JSON.stringify(phoneProgress));
  const phoneMulti = await p.evaluate(() => {
    const m = document.getElementById('kit-multi-combobox');
    const mr = m?.getBoundingClientRect();
    return {
      overflow: document.documentElement.scrollWidth > innerWidth,
      width: innerWidth,
      mLeft: mr?.left ?? -1,
      mRight: mr?.right ?? Infinity,
    };
  });
  check('multi-select combobox fits on a phone without horizontal overflow',
    !phoneMulti.overflow && phoneMulti.mLeft >= 0 && phoneMulti.mRight <= phoneMulti.width + 1,
    JSON.stringify(phoneMulti));
  await p.screenshot({ path: `${shots}/kit-phone.png` });
  const minH = await p.locator('button[command=show-modal][commandfor=kit-dialog]').evaluate(e => e.getBoundingClientRect().height);
  check('controls grow to 44 px under a coarse pointer', minH >= 44, minH);
  await p.click('.ui-shell-menu');
  await p.waitForTimeout(400);
  check('menu button opens drawer', await p.locator('nav.ui-shell-nav').isVisible());
  check('drawer locks main inert and updates aria-expanded', await p.evaluate(() => document.querySelector('.ui-shell-body')?.inert === true && document.querySelector('.ui-shell-menu')?.getAttribute('aria-expanded') === 'true'));
  await p.screenshot({ path: `${shots}/drawer-phone.png` });
  await p.click('nav.ui-shell-nav a:has-text("Todos")');
  await p.waitForTimeout(700);
  check('drawer link navigates and closes drawer', p.url().endsWith('/todos') && !(await p.locator('nav.ui-shell-nav').isVisible()), p.url());
  check('closing drawer clears inert and aria-expanded', await p.evaluate(() => !document.querySelector('.ui-shell-body')?.inert && document.querySelector('.ui-shell-menu')?.getAttribute('aria-expanded') === 'false'));
  await p.goto(base + '/kit'); await p.waitForTimeout(400);
  await p.click('button[command=show-modal][commandfor=kit-sheet]');
  await p.waitForTimeout(500);
  const panel = await p.locator('#kit-sheet .ui-sheet-panel').boundingBox();
  const vh = p.viewportSize().height;
  check('sheet docks at the bottom', panel && Math.abs(panel.y + panel.height - vh) < 2, JSON.stringify(panel) + ' vh=' + vh);
  await p.screenshot({ path: `${shots}/sheet-phone.png` });
  // A swipe down scrolls the scroller back to the spacer.
  await p.evaluate(() => { const s = document.querySelector('#kit-sheet .ui-sheet-scroller'); s.scrollTo({ top: -s.scrollHeight }); });
  await p.waitForTimeout(600);
  check('swipe down closes sheet', !(await p.evaluate(() => document.getElementById('kit-sheet').open)));
  await p.click('button[command=show-modal][commandfor=kit-sheet]');
  await p.waitForTimeout(500);
  const again = await p.locator('#kit-sheet .ui-sheet-panel').boundingBox();
  check('reopened sheet starts open', await p.evaluate(() => document.getElementById('kit-sheet').open) && again && Math.abs(again.y + again.height - vh) < 2, JSON.stringify(again));
  check('no page errors (phone)', errs.length === 0, errs.join(' | '));
  await ctx.close();
}
await b.close();
console.log(out.join('\n'));
if (out.some(r => r.startsWith('FAIL'))) process.exit(1);
