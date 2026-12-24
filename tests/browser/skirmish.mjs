// Drives the Skirmish game with two players in separate browser contexts, and measures what the live streams send.
// Start the game first: cd samples/Skirmish && dotnet run (it listens on https://localhost:5090)
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5090';
const shots = process.env.SHOTS;
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);
const errors = [];

async function join(name, alliance, colorScheme = 'dark') {
  const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 }, colorScheme });
  const page = await context.newPage();
  page.on('pageerror', e => errors.push(`${name}: ${e}`));
  page.on('console', m => { if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(`${name}: ${m.text()}`); });
  await page.goto(base + '/');
  await page.fill('input', name);
  await page.click(`button:has-text("${alliance}")`);
  await page.click('button:has-text("Enter the kingdom")');
  await page.waitForURL(/\/play\//);
  await page.waitForSelector('#map-towns');
  return page;
}

// The first load: the shell arrives before the forecast, which streams into its placeholder.
const alice = await join('Alice Keep', 'TID');
const bob = await join('Bob Hold', 'ASH', 'light');
const aliceUrl = alice.url();
const timeline = await alice.evaluate(async url => {
  const started = performance.now();
  const response = await fetch(url);
  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let text = '', first = null, shell = null;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    first ??= performance.now() - started;
    text += decoder.decode(value, { stream: true });
    if (shell === null && text.includes('id="map-towns"')) shell = performance.now() - started;
  }
  return { first, shell, total: performance.now() - started, bytes: text.length };
}, aliceUrl);
check('page streams', timeline.shell !== null, JSON.stringify(timeline));

// Alice joined first, so her map gets Bob's new town from the stream.
await alice.waitForSelector('#map-towns .town:has-text("Bob Hold")', { state: 'attached', timeout: 5000 });
check('Alice\'s map shows Bob\'s new town', true);

// Bob selects Alice's town by clicking it on the map.
const aliceTown = await bob.evaluate(() => [...document.querySelectorAll('#map-towns .town')].find(g => g.textContent.includes('Alice Keep'))?.id);
check('Alice is on Bob\'s map', Boolean(aliceTown), aliceTown);
await bob.evaluate(id => document.getElementById(id).dispatchEvent(new MouseEvent('click', { bubbles: true })), aliceTown);
await bob.waitForSelector('#side-panel :text("Alice Keep")');
const placeholderSeen = await bob.locator('#side-panel :text("Scouts are riding out")').count();
await bob.waitForSelector('#side-panel :text("Scouts\' report")', { timeout: 5000 });
check('forecast streams in after the panel', true, placeholderSeen ? '(placeholder seen)' : '(already cached)');
if (shots) await bob.screenshot({ path: `${shots}/skirmish-selected.png` });

// The map is a native scroll container. A mouse drag and a plain wheel scroll it, and Ctrl with the wheel zooms it.
const view = () => bob.evaluate(() => {
  const m = document.getElementById('map');
  return { x: m.scrollLeft, y: m.scrollTop, zoom: Number(m.firstElementChild.style.zoom), width: m.scrollWidth };
});
// Start from the middle of the world, so that a drag in any direction has room to scroll.
await bob.evaluate(() => { const m = document.getElementById('map'); m.scrollTo((m.scrollWidth - m.clientWidth) / 2, (m.scrollHeight - m.clientHeight) / 2); });
const start = await view();
const map = await bob.locator('#map').boundingBox();
await bob.mouse.move(map.x + 300, map.y + 300);
await bob.mouse.down();
await bob.mouse.move(map.x + 380, map.y + 340, { steps: 4 });
await bob.mouse.up();
const dragged = await view();
check('a mouse drag scrolls the map', dragged.x === start.x - 80 && dragged.y === start.y - 40, `${JSON.stringify(start)} -> ${JSON.stringify(dragged)}`);
await bob.mouse.wheel(0, 120);
await bob.waitForTimeout(300);
const wheeled = await view();
check('a plain wheel scrolls the map natively', wheeled.y > dragged.y && wheeled.zoom === dragged.zoom, JSON.stringify(wheeled));
// Ctrl and the wheel zoom around the pointer, so the world point under it stays put.
const px = 400, py = 300;
const under = (v) => ({ x: (v.x + px) / v.zoom, y: (v.y + py) / v.zoom });
await bob.mouse.move(map.x + px, map.y + py);
await bob.keyboard.down('Control');
await bob.mouse.wheel(0, -100);
await bob.keyboard.up('Control');
await bob.waitForTimeout(100);
const zoomed = await view();
const drift = Math.hypot(under(zoomed).x - under(wheeled).x, under(zoomed).y - under(wheeled).y);
check('Ctrl and the wheel zoom around the pointer', zoomed.zoom > wheeled.zoom && drift < 2, `zoom ${wheeled.zoom} -> ${zoomed.zoom}, drift ${drift.toFixed(2)} px`);
await bob.click('.map-controls button:has-text("−")');
await bob.waitForTimeout(100);
check('the − button zooms out', (await view()).zoom < zoomed.zoom);
check('the world is the size of the map', zoomed.width < 20000, `${zoomed.width} px wide`);
check('towns are buttons with a name', await bob.evaluate(() => {
  const t = document.querySelector('#map-towns .town');
  return t.tagName === 'BUTTON' && /troops at home/.test(t.getAttribute('aria-label'));
}));
const ownTown = () => bob.evaluate(() => {
  const b = document.querySelector('#map-towns .town.own .plate').getBoundingClientRect();
  return { x: b.x + b.width / 2, y: b.y + b.height / 2 };
});
// The town moves with the map, so a drag that starts on it also ends on it. Home brings the town into view first.
await bob.click('.map-controls button:has-text("Home")');
await bob.waitForTimeout(800);
const from = await ownTown();
await bob.mouse.move(from.x, from.y);
await bob.mouse.down();
await bob.mouse.move(from.x + 60, from.y, { steps: 4 });
await bob.mouse.up();
await bob.waitForTimeout(500);
const afterDrag = await bob.textContent('#side-panel');
const to = await ownTown();
await bob.mouse.click(to.x, to.y);
await bob.waitForSelector('#side-panel :text("Bob Hold")');
check('a drag doesn\'t select a town, and a click does', afterDrag.includes('Alice Keep'));
await bob.evaluate(id => document.getElementById(id).dispatchEvent(new MouseEvent('click', { bubbles: true })), aliceTown);
await bob.waitForSelector('#side-panel :text("Alice Keep")');
await bob.waitForSelector('#side-panel button:has-text("Send all")', { timeout: 5000 });

// Bob attacks. Alice's live stream shows the incoming march and the threat ring without a reload.
await bob.click('button:has-text("Send all")');
await alice.waitForSelector('#marches :text("Bob Hold attacks you")', { timeout: 5000 });
check('Alice sees the incoming march', true);
const eta = await alice.locator('#marches .tabular').last().textContent();
check('the march counts down in the browser', /^\d+ s$/.test(eta), eta);
check('the threat ring is on Alice\'s map', (await alice.locator('#map-marks .threat').count()) > 0);
const dot = () => alice.evaluate(() => {
  const d = document.querySelector('#map-marches .march-dot.mine, #map-marches .march-dot');
  return d ? new DOMMatrix(getComputedStyle(d).transform) : null;
});
const dot1 = await dot();
await alice.waitForTimeout(1000);
const dot2 = await dot();
check('the march dot moves between its towns without a patch', dot1 && dot2 && (dot1.e !== dot2.e || dot1.f !== dot2.f) && dot2.e < 20000 && dot2.f < 20000,
  dot1 && dot2 ? `(${dot1.e.toFixed(0)}, ${dot1.f.toFixed(0)}) -> (${dot2.e.toFixed(0)}, ${dot2.f.toFixed(0)})` : 'no dot');
const disabled = await bob.locator('#side-panel button:has-text("Send all")').isDisabled();
check('Bob cannot send again with no troops at home', disabled);
if (shots) await alice.screenshot({ path: `${shots}/skirmish-incoming.png` });

// The battle resolves on arrival, and both players get the report.
await alice.waitForSelector('#reports :text("Bob Hold → Alice Keep")', { timeout: 30000 });
await bob.waitForSelector('#reports :text("Bob Hold → Alice Keep")', { timeout: 5000 });
check('both players get the report', true);
await alice.click('#reports :text("Bob Hold → Alice Keep")');
await alice.waitForSelector('#side-panel :text("Battle report")');
check('the report opens with a chart', (await alice.locator('#side-panel svg polyline').count()) === 2);
if (shots) await alice.screenshot({ path: `${shots}/skirmish-report.png` });

// What the streams cost: patches, kilobytes and render time over ten seconds.
check('the developer overlay is hidden until F3', !(await alice.isVisible('.live-meter')));
await alice.keyboard.press('F3');
await alice.waitForSelector('.live-meter', { state: 'visible', timeout: 2000 });
const before = await alice.evaluate(() => document.querySelector('.live-meter').innerText);
// Watch what the patches do to Alice's DOM over the same ten seconds.
await alice.evaluate(() => {
  window.__mutations = [];
  window.__observer = new MutationObserver(records => window.__mutations.push(...records.map(r => ({
    type: r.type,
    attribute: r.attributeName,
    // The nearest element with an id, outside the node that changed: the part of the page that the change touched.
    owner: (r.target.nodeType === 1 ? r.target : r.target.parentElement)?.closest('[id]')?.id ?? '',
    // Elements only: a text binding that a signal updates swaps a text node, which is the smallest change there is.
    added: [...r.addedNodes].filter(n => n.nodeType === 1).length,
    removed: [...r.removedNodes].filter(n => n.nodeType === 1).length,
    dot: r.target.nodeType === 1 && r.target.classList.contains('march-dot'),
  }))));
  window.__observer.observe(document.getElementById('app'), { subtree: true, childList: true, attributes: true, characterData: true });
});
// And how much main-thread time the page spends: scripts (Datastar parsing and morphing the patches), style and layout.
const cdp = await alice.context().newCDPSession(alice);
await cdp.send('Performance.enable');
const work = async () => Object.fromEntries((await cdp.send('Performance.getMetrics')).metrics.map(m => [m.name, m.value]));
const work1 = await work();
await alice.waitForTimeout(10000);
const work2 = await work();
const after = await alice.evaluate(() => document.querySelector('.live-meter').innerText);
const mutations = await alice.evaluate(() => { window.__observer.disconnect(); return window.__mutations; });
const meter = t => { const m = t.match(/(\d+) patches · ([\d.]+) KB · ([\d.]+) ms/); return m ? { patches: +m[1], kb: +m[2], ms: +m[3] } : null; };
const [m1, m2] = [meter(before), meter(after)];
check('the meter counts patches', m1 && m2 && m2.patches > m1.patches,
  m1 && m2 ? `${m2.patches - m1.patches} patches and ${(m2.kb - m1.kb).toFixed(1)} KB in 10 s, last render ${m2.ms} ms` : before);
// The stream sends rows and signals, not panels: in ten seconds of bots fighting, under 64 KB reach the page.
// Before the stream rendered parts alone, the same ten seconds sent about 190 KB.
check('ten seconds of play send under 64 KB', m1 && m2 && m2.kb - m1.kb < 64, `${m1 && m2 ? (m2.kb - m1.kb).toFixed(1) : '?'} KB`);
const ms = name => ((work2[name] - work1[name]) * 1000).toFixed(0);
check('the page spends under 300 ms of ten seconds on scripts', work2.ScriptDuration - work1.ScriptDuration < 0.3,
  `script ${ms('ScriptDuration')} ms, style ${ms('RecalcStyleDuration')} ms, layout ${ms('LayoutDuration')} ms, all tasks ${ms('TaskDuration')} ms`);
// Elements come and go only inside the keyed lists, and the panels and the map keep their nodes. A morph that finds
// the same HTML changes nothing, so only the parts that changed show up here.
const lists = /^(map-marches|map-marks|map-towns|march-rows|reports-mine|reports-feed|leader-rows|plan-rows|plan-board-rows|find-town-list)$|^(march-|threat-|plan-mark-|town-|leader-|report-|plan-|find-)/;
const structural = mutations.filter(m => m.type === 'childList' && m.added + m.removed > 0 && !lists.test(m.owner) && m.owner !== 'side-panel' && !m.owner.startsWith('side-'));
check('only keyed lists add or remove elements', structural.length === 0, JSON.stringify(structural.slice(0, 3)));
// Apart from the march dots, which the browser's clock moves, count the DOM changes for each patch.
const owners = {};
for (const m of mutations.filter(m => !m.dot)) owners[m.owner.replace(/\d+/g, '')] = (owners[m.owner.replace(/\d+/g, '')] ?? 0) + 1;
const patchCount = m1 && m2 ? m2.patches - m1.patches : 0;
const changes = Object.values(owners).reduce((a, b) => a + b, 0);
check('each patch changes only a few nodes', patchCount > 0 && changes / patchCount < 12,
  `${changes} DOM changes for ${patchCount} patches; ${Object.entries(owners).sort((a, b) => b[1] - a[1]).slice(0, 6).map(([k, v]) => `${k || '(page)'} ${v}`).join(', ')}`);


// Clickable leaderboard and report rows are accessible native buttons.
check('leaderboard rows are native buttons', (await alice.locator('#leaderboard button.row-button').count()) > 0);

// Ctrl+K opens the town search. Typing filters the list in the browser, and choosing a town selects it.
await alice.keyboard.press('Control+k');
await alice.waitForSelector('#find-town[open]', { timeout: 2000 });
check('Ctrl+K opens the town search', true);
await alice.keyboard.type('bob h');
const shown = await alice.evaluate(() => [...document.querySelectorAll('#find-town-list .find-row')].filter(r => r.checkVisibility()).map(r => r.textContent));
check('typing filters the towns', shown.length === 1 && shown[0].includes('Bob Hold'), JSON.stringify(shown));
await alice.click('#find-town-list .find-row:has-text("Bob Hold")');
// The side panel may already name Bob in a battle report, so wait for his town card's heading.
await alice.waitForSelector('#side-panel .ui-panel-head:has-text("Bob Hold")', { timeout: 3000 });
check('choosing a town closes the search and selects it', !(await alice.evaluate(() => document.getElementById('find-town').open)));
const card = await alice.textContent('#side-panel');
check('the town card shows walls and each troop type with its drill', ['Walls', 'Infantry', 'Cavalry', 'Archer', '% attack'].every(w => card.includes(w)));

// War plans. Bob proposes a plan against Alice's town and walks it through its states. Each control is enabled only
// when its action is allowed, and Alice, in another alliance, never sees the plan.
// Bots propose plans too, so Bob picks a town of Alice's alliance that his alliance has no open plan against.
// Alice's alliance can't plan against its own town, so her board must never show that target.
const planTarget = await bob.evaluate(() => {
  const planned = document.querySelector('#plans').textContent;
  const town = [...document.querySelectorAll('#map-towns .town')].find(t => {
    const [name, tag] = t.getAttribute('aria-label').split(', ');
    return tag === 'TID' && !planned.includes(name);
  });
  return { id: town.id, name: town.getAttribute('aria-label').split(', ')[0] };
});
await bob.evaluate(id => document.getElementById(id).dispatchEvent(new MouseEvent('click', { bubbles: true })), planTarget.id);
await bob.waitForSelector(`#side-panel :text("${planTarget.name}")`, { timeout: 3000 });
await bob.waitForSelector('#side-panel button:has-text("Propose a joint attack"):not([disabled])', { timeout: 5000 });
await bob.click('#side-panel button:has-text("Propose a joint attack")');
await bob.waitForSelector('#side-panel :text("Proposed by")', { timeout: 3000 });
const planText = await bob.textContent('#side-panel');
check('proposing opens the plan with Bob\'s pledge', planText.includes('Proposed by Bob Hold') && planText.includes('You pledged 50%'));
await bob.waitForSelector(`#plans .plan-row:has-text("${planTarget.name}")`, { timeout: 3000 });
check('the plan is in Bob\'s side column', true);
const alicePlans = await alice.locator('#plan-board-list .plan-row').allTextContents();
check('Alice doesn\'t see a rival alliance\'s plan', alicePlans.every(t => !t.includes(planTarget.name)), `${alicePlans.length} plans on her board`);
await bob.click('#side-panel button:has-text("Launch in 30 s")');
await bob.waitForSelector('#side-panel .launch-countdown', { timeout: 3000 });
const countdown = await bob.textContent('#side-panel .launch-countdown');
if (shots) await bob.screenshot({ path: `${shots}/skirmish-plan.png` });
check('scheduling starts a countdown in the browser', /Launches in (2\d|3[0-2]) s/.test(countdown), countdown);
check('a scheduled plan can\'t be scheduled again', await bob.locator('#side-panel button:has-text("Launch in 30 s")').isDisabled());
await bob.click('#side-panel button:has-text("Launch now")');
await bob.waitForSelector('#side-panel button:has-text("Cancel plan")', { state: 'detached', timeout: 3000 });
const launched = await bob.textContent('#side-panel .ui-status');
check('launching closes the plan and hides the author\'s controls', /Launched|Resolved/.test(launched), launched);
// The board filters in the browser: no request is sent when a filter changes.
await bob.click('#plans button:has-text("Board")');
await bob.waitForSelector('#plan-board[open]');
let requests = 0;
const count = () => requests++;
bob.on('request', count);
await bob.click('#plan-board button:has-text("Mine")');
const mine = await bob.evaluate(() => [...document.querySelectorAll('#plan-board-list .plan-row')].filter(r => r.checkVisibility()).length);
await bob.click('#plan-board button:has-text("Cancelled")');
const cancelled = await bob.evaluate((name) => [...document.querySelectorAll('#plan-board-list .plan-row')].filter(r => r.checkVisibility() && r.textContent.includes(name)).length, planTarget.name);
bob.off('request', count);
if (shots) await bob.screenshot({ path: `${shots}/skirmish-plan-board.png` });
check('the plan board filters without a request', mine >= 1 && cancelled === 0 && requests === 0, `mine ${mine}, cancelled ${cancelled}, requests ${requests}`);
await bob.keyboard.press('Escape');

// Container-query Split: side-by-side at 1440px, stacked vertically below 720px.
const wideMap = await alice.locator('#map').boundingBox();
const wideSide = await alice.locator('#side-panel').boundingBox();
check('split is side-by-side when wide', wideSide.x > wideMap.x + wideMap.width - 2, `map=${JSON.stringify(wideMap)} side=${JSON.stringify(wideSide)}`);
await alice.setViewportSize({ width: 600, height: 900 });
await alice.waitForTimeout(100);
const narrowMap = await alice.locator('#map').boundingBox();
const narrowSide = await alice.locator('#side-panel').boundingBox();
check('split stacks vertically when narrow', narrowSide.y >= narrowMap.y + narrowMap.height - 2 && Math.abs(narrowSide.x - narrowMap.x) < 20,
  `map=${JSON.stringify(narrowMap)} side=${JSON.stringify(narrowSide)}`);
// On a phone the side column is a bottom sheet in view under the map, and its handle makes it taller.
await alice.setViewportSize({ width: 390, height: 700 });
await alice.waitForTimeout(300);
const phone = await alice.evaluate(() => ({ overflow: document.documentElement.scrollWidth - innerWidth, sheet: document.querySelector('.side').getBoundingClientRect().top }));
check('a phone has no sideways scroll and shows the sheet', phone.overflow <= 0 && phone.sheet < 700 - 150, JSON.stringify(phone));
await alice.click('.sheet-handle');
await alice.waitForTimeout(500);
const opened = await alice.evaluate(() => document.querySelector('.side').getBoundingClientRect().top);
check('the sheet handle makes the sheet taller', opened < phone.sheet - 100, `${phone.sheet} -> ${opened}`);

// Stream interruption: deliver a complete patch with id 42, cut a second patch mid-frame,
// and assert Datastar keeps the current map, discards the partial patch, and reconnects with Last-Event-ID.
await alice.addInitScript(() => {
  const realFetch = window.fetch.bind(window);
  let liveCalls = 0;
  let townCountBeforeReconnect = 0;
  window.fetch = (input, init) => {
    const rawUrl = typeof input === 'string' ? input : input instanceof URL ? input.href : input?.url ?? '';
    const url = new URL(rawUrl, location.href);
    if (!url.pathname.endsWith('/live')) return realFetch(input, init);
    liveCalls++;
    if (liveCalls === 1) {
      townCountBeforeReconnect = document.querySelectorAll('#map-towns .town').length;
      const encoder = new TextEncoder();
      const stream = new ReadableStream({
        start(controller) {
          controller.enqueue(encoder.encode(
            'event: datastar-patch-elements\n' +
            'id: 42\n' +
            'data: elements <span id="stream-reconnect-probe" class="w hw-t">seen</span>\n' +
            'data: selector #app\n' +
            'data: mode append\n\n',
          ));
          setTimeout(() => {
            controller.enqueue(encoder.encode(
              'event: datastar-patch-elements\n' +
              'data: elements <span id="half-written" class="w hw-t">partial',
            ));
            controller.error(new TypeError('stream interrupted mid-patch'));
          }, 50);
        },
      });
      return Promise.resolve(new Response(stream, {
        status: 200,
        headers: { 'content-type': 'text/event-stream; charset=utf-8' },
      }));
    }
    if (liveCalls === 2) {
      // Capture the interrupted stream's state before the real response can replace #app.
      window.__reconnectState = {
        townCountBeforeReconnect,
        lastEventId: new Headers(init?.headers).get('last-event-id'),
        halfWritten: document.querySelectorAll('#half-written').length,
        probe: document.querySelectorAll('#stream-reconnect-probe').length,
        towns: document.querySelectorAll('#map-towns .town').length,
      };
    }
    return realFetch(input, init);
  };
});
await alice.reload();
await alice.waitForSelector('#map-towns .town:has-text("Alice Keep")', { state: 'attached', timeout: 5000 });
await alice.waitForFunction(() => window.__reconnectState !== undefined, undefined, { timeout: 5000 });
const { townCountBeforeReconnect, ...reconnectState } = await alice.evaluate(() => window.__reconnectState);
check('interrupted stream keeps map, discards partial patch, and reconnects with Last-Event-ID',
  reconnectState.lastEventId === '42' &&
  reconnectState.halfWritten === 0 &&
  reconnectState.probe === 1 &&
  townCountBeforeReconnect > 0 &&
  reconnectState.towns >= townCountBeforeReconnect,
  JSON.stringify({ townCountBeforeReconnect, ...reconnectState }));

check('no page errors', errors.length === 0, errors.join(' | '));
console.log(results.join('\n'));
await browser.close();
process.exit(results.some(r => r.startsWith('FAIL')) ? 1 : 0);
