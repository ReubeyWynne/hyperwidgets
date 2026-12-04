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
await alice.waitForSelector('#map-towns g.town:has-text("Bob Hold")', { state: 'attached', timeout: 5000 });
check('Alice\'s map shows Bob\'s new town', true);

// Bob selects Alice's town by clicking it on the map.
const aliceTown = await bob.evaluate(() => [...document.querySelectorAll('#map-towns g.town')].find(g => g.textContent.includes('Alice Keep'))?.id);
check('Alice is on Bob\'s map', Boolean(aliceTown), aliceTown);
await bob.evaluate(id => document.getElementById(id).dispatchEvent(new MouseEvent('click', { bubbles: true })), aliceTown);
await bob.waitForSelector('#side-panel :text("Alice Keep")');
const placeholderSeen = await bob.locator('#side-panel :text("Simulating battles")').count();
await bob.waitForSelector('#side-panel :text("seeded battles")', { timeout: 5000 });
check('forecast streams in after the panel', true, placeholderSeen ? '(placeholder seen)' : '(already cached)');
if (shots) await bob.screenshot({ path: `${shots}/skirmish-selected.png` });

// The pan-zoom plugin moves the map. A drag that ends on a town doesn't select it, and a real click does.
const transform = () => bob.evaluate(() => document.querySelector('.map-world').style.transform);
const start = await transform();
const map = await bob.locator('#map').boundingBox();
await bob.mouse.move(map.x + 300, map.y + 300);
await bob.mouse.down();
await bob.mouse.move(map.x + 380, map.y + 340, { steps: 4 });
await bob.mouse.up();
const dragged = await transform();
await bob.mouse.wheel(0, -200);
await bob.waitForTimeout(100);
check('dragging and scrolling move the map', start !== dragged && dragged !== await transform(), `${start} -> ${dragged}`);
const ownTown = () => bob.evaluate(() => {
  const g = document.querySelector('#map-towns .plate-own').closest('.town');
  const b = g.getBoundingClientRect();
  return { x: b.x + b.width / 2, y: b.y + b.height / 2 };
});
// The town moves with the map, so a drag that starts on it also ends on it.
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
check('the threat ring is on Alice\'s map', (await alice.locator('#map-marches .threat').count()) > 0);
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
const before = await alice.evaluate(() => document.querySelector('#topbar').innerText);
await alice.waitForTimeout(10000);
const after = await alice.evaluate(() => document.querySelector('#topbar').innerText);
const meter = t => { const m = t.match(/(\d+) patches · ([\d.]+) KB · ([\d.]+) ms/); return m ? { patches: +m[1], kb: +m[2], ms: +m[3] } : null; };
const [m1, m2] = [meter(before), meter(after)];
check('the meter counts patches', m1 && m2 && m2.patches > m1.patches,
  m1 && m2 ? `${m2.patches - m1.patches} patches and ${(m2.kb - m1.kb).toFixed(1)} KB in 10 s, last render ${m2.ms} ms` : before);

const profile = await (await alice.request.get(base + `/players/${aliceTown.replace('town-', '')}/profile`)).json();
check('the profile has the Observatory shape', profile.version === 1 && Array.isArray(profile.player.troops) && profile.player.bonuses.effectiveInfantry.attack > 0
  && profile.player.evidence.troops.status === 'complete');

// Clickable leaderboard and report rows are accessible native buttons.
check('leaderboard rows are native buttons', (await alice.locator('#leaderboard button.row-button').count()) > 0);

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

check('no page errors', errors.length === 0, errors.join(' | '));
console.log(results.join('\n'));
await browser.close();
process.exit(results.some(r => r.startsWith('FAIL')) ? 1 : 0);
