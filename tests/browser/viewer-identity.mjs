// Viewer identity and cleanup across server patches (issue #190).
//
// The reference is the RailMap viewer on the Site's /hyperrail page. Each case sends a server patch the way
// the pinned Datastar runtime receives it: the script fetches fresh HTML from the server, changes one label
// so that a visible update exists, and dispatches Datastar's own `datastar-fetch` event. Nothing replaces the
// morphing, so the results describe what the runtime does today.
//
// A case that fails on purpose is listed in KNOWN with the issue that will fix it. The run exits with an
// error only for a failure that is not listed, or for a listed case that now passes.
//
//   cd samples/Site && ASPNETCORE_ENVIRONMENT=Development dotnet run
//   cd tests/browser && node viewer-identity.mjs        # BASE_URL defaults to https://localhost:5085
import { chromium } from 'playwright-core';

const base = process.env.BASE_URL ?? 'https://localhost:5085';
// Measured on Datastar 1.0.2. A morph that carries server HTML clears the layer's inline transform, because the
// server does not render the browser-owned camera. #191 decides the ownership contract that fixes this.
const KNOWN = new Map([
  ['the keyed viewer: the camera is unchanged', '#191'],
  ['the enclosing region: the camera is unchanged', '#191'],
  ['limits: a lower maximum keeps the camera within it', '#191'],
  ['limits: a lower maximum does not reset the camera', '#191'],
  ['reorder: each viewer keeps its camera', '#191'],
]);
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
const results = [];
const errors = [];
let page;

async function check(name, run) {
  try {
    await run();
    results.push({ name, ok: true });
  } catch (error) {
    results.push({ name, ok: false, message: String(error.message ?? error).split('\n')[0] });
  }
}

function equal(actual, expected, label) {
  if (JSON.stringify(actual) !== JSON.stringify(expected))
    throw new Error(`${label}: expected ${JSON.stringify(expected)}, got ${JSON.stringify(actual)}`);
}

function near(actual, expected, label, tolerance = 0.6) {
  if (Math.abs(actual - expected) > tolerance) throw new Error(`${label}: expected ${expected}, got ${actual}`);
}

// Counts observers, listeners and timers that the plugin creates, per element, before any page script runs.
async function open() {
  page?.close();
  page = await browser.newPage({ ignoreHTTPSErrors: true, viewport: { width: 1280, height: 900 } });
  page.on('pageerror', error => errors.push(error.message));
  await page.addInitScript(() => {
    const observers = (window.__observers = []);
    const Native = window.ResizeObserver;
    window.ResizeObserver = class extends Native {
      constructor(callback) {
        super(callback);
        this.__record = { target: null, observes: 0, disconnects: 0 };
        observers.push(this.__record);
      }
      observe(target, options) {
        this.__record.target = target;
        this.__record.observes++;
        return super.observe(target, options);
      }
      disconnect() {
        this.__record.disconnects++;
        return super.disconnect();
      }
    };
    const frames = (window.__frames = new Set());
    const raf = window.requestAnimationFrame.bind(window);
    window.requestAnimationFrame = callback => {
      const id = raf(time => {
        frames.delete(id);
        callback(time);
      });
      frames.add(id);
      return id;
    };
    const caf = window.cancelAnimationFrame.bind(window);
    window.cancelAnimationFrame = id => {
      frames.delete(id);
      caf(id);
    };
  });
  await page.goto(base + '/hyperrail');
  await page.waitForFunction(() => document.querySelectorAll('[id^=rail-marker-]').length >= 5);
  // Hold the simulation so that no stream patch competes with the patch under test.
  await page.locator('#rail-speed-0').click();
  await page.waitForFunction(() => document.querySelector('#rail-speed-0')?.getAttribute('aria-pressed') === 'true');
  await page.waitForTimeout(300);
}

// A patch the way Datastar receives it from a stream, applied once the runtime has settled.
async function patch(args) {
  await page.evaluate(argsRaw => {
    document.dispatchEvent(new CustomEvent('datastar-fetch', {
      detail: { type: 'datastar-patch-elements', el: document.documentElement, argsRaw },
    }));
  }, args);
  await page.waitForTimeout(250);
}

// Fresh server HTML for one element, with a probe label on the first marker so that the update is visible.
async function server(selector, change = html => html) {
  return page.evaluate(async ({ selector, source }) => {
    const text = await (await fetch('/hyperrail')).text();
    const doc = new DOMParser().parseFromString(text, 'text/html');
    const element = doc.querySelector(selector);
    const probe = element.matches('[id^=rail-marker-]') ? element : element.querySelector('[id^=rail-marker-]');
    probe?.setAttribute('aria-label', probe.getAttribute('aria-label') + ' PROBE');
    return element.outerHTML;
  }, { selector }).then(change);
}

const camera = () => page.evaluate(() => {
  const host = document.getElementById('rail-view');
  const match = /translate\(([-\d.e]+)px,\s*([-\d.e]+)px\)\s*scale\(([-\d.e]+)\)/.exec(host.firstElementChild.style.transform);
  return match ? { x: +match[1], y: +match[2], scale: +match[3] } : null;
});

const tag = () => page.evaluate(() => {
  const host = document.getElementById('rail-view');
  host.__tag = host.__tag ?? Symbol('host');
  host.firstElementChild.__tag = host.firstElementChild.__tag ?? Symbol('layer');
  host.__before = { host: host.__tag, layer: host.firstElementChild.__tag };
});

const identity = () => page.evaluate(() => {
  const host = document.getElementById('rail-view');
  return {
    host: host.__tag === host.__before.host,
    layer: host.firstElementChild.__tag === host.__before.layer,
  };
});

async function pose() {
  const view = page.locator('#rail-view');
  await view.focus();
  await view.press('+');
  await view.press('+');
  await page.waitForTimeout(250);
  await view.press('ArrowRight');
  await page.waitForTimeout(250);
  const start = await camera();
  if (!start || start.scale <= 1 || start.x >= 0) throw new Error('could not pan and zoom the viewer: ' + JSON.stringify(start));
  await tag();
  return start;
}

// The next gesture must move the layer that is on screen, from the camera that the viewer had.
async function gestureMoves(before) {
  await page.locator('#rail-view').focus();
  await page.locator('#rail-view').press('ArrowLeft');
  await page.waitForTimeout(250);
  const after = await camera();
  const width = await page.evaluate(() => document.getElementById('rail-view').clientWidth);
  const expected = Math.min(0, Math.max(width * (1 - before.scale), before.x + 48));
  near(after.x, expected, 'x after the next gesture');
  near(after.scale, before.scale, 'scale after the next gesture', 0.001);
}

const targets = [
  ['one marker', '[id^=rail-marker-]'],
  ['the fleet', '#rail-fleet'],
  ['the keyed viewer', '#rail-view'],
  ['the enclosing region', '#rail-desk'],
];

for (const [label, selector] of targets) {
  await open();
  const before = await pose();
  await patch({ elements: await server(selector) });
  const after = await camera();
  const kept = await identity();
  await check(`${label}: the scene updates`, async () => {
    const labels = await page.evaluate(() =>
      [...document.querySelectorAll('[id^=rail-marker-]')].filter(el => el.getAttribute('aria-label').endsWith(' PROBE')).length);
    equal(labels, 1, 'markers that show the patched label');
  });
  await check(`${label}: the camera is unchanged`, async () => equal(after, before, 'camera'));
  await check(`${label}: the host keeps its identity`, async () => equal(kept.host, true, 'host kept'));
  await check(`${label}: the layer keeps its identity`, async () => equal(kept.layer, true, 'layer kept'));
  await check(`${label}: the next gesture moves the visible layer`, async () => gestureMoves(before));
}

// Scale limits: the camera must stay inside revised limits without a needless reset.
await open();
{
  const view = page.locator('#rail-view');
  await view.focus();
  for (let i = 0; i < 8; i++) await view.press('+');
  await page.waitForTimeout(300);
  const before = await camera();
  await patch({ elements: await server('#rail-view', html => html.replace('data-hyper-viewer="1,4"', 'data-hyper-viewer="1,2"')) });
  const after = await camera();
  await check('limits: a lower maximum keeps the camera within it', async () => {
    equal(before.scale, 4, 'scale before');
    near(after.scale, 2, 'scale after', 0.001);
  });
  await check('limits: a lower maximum does not reset the camera', async () => {
    if (after.x === 0 && after.y === 0 && after.scale === 1) throw new Error('camera reset to the origin');
  });
  await check('limits: the camera stays inside the bounds', async () => {
    const width = await page.evaluate(() => document.getElementById('rail-view').clientWidth);
    if (after.x > 0.01 || after.x < width * (1 - after.scale) - 0.01) throw new Error('x ' + after.x + ' is outside the bounds');
  });
}

// Two keyed viewers, reordered by an outer patch of their container.
const viewer = id =>
  `<div id="${id}" class="w hw-fw" style="height:200px;overflow:hidden" tabindex="0" data-hyper-viewer="1,4">` +
  `<div class="w hw-fw hw-viewer-layer"><div style="width:100%;height:100%;background:#234"><button type="button">${id}</button></div></div></div>`;
const pair = (...ids) => `<div id="vt-pair">${ids.map(viewer).join('')}</div>`;
const record = () => page.evaluate(() => {
  window.__events = [];
  for (const type of ['viewer-start', 'viewer-change', 'viewer-settled', 'viewer-end'])
    document.addEventListener(type, e => window.__events.push([type, e.target.id]), { capture: true });
});
const read = id => page.evaluate(id => {
  const el = document.getElementById(id);
  return el?.firstElementChild.style.transform ?? null;
}, id);

await open();
await record();
await patch({ selector: '#rail-desk', mode: 'append', elements: pair('vt-a', 'vt-b') });
await page.locator('#vt-a').focus();
await page.locator('#vt-a').press('+');
await page.waitForTimeout(300);
const a0 = await read('vt-a'), b0 = await read('vt-b');
await page.evaluate(() => {
  for (const id of ['vt-a', 'vt-b']) document.getElementById(id).__mark = id;
  window.__events.length = 0;
});
await patch({ elements: pair('vt-b', 'vt-a') });
await check('reorder: both viewers move without being replaced', async () => {
  const order = await page.evaluate(() => [...document.getElementById('vt-pair').children].map(el => [el.id, el.__mark]));
  equal(order, [['vt-b', 'vt-b'], ['vt-a', 'vt-a']], 'order and identity');
});
await check('reorder: each viewer keeps its camera', async () => {
  equal([await read('vt-a'), await read('vt-b')], [a0, b0], 'transforms');
});
await check('reorder: an action on one viewer leaves the other alone', async () => {
  await page.waitForTimeout(300);
  const beforeAction = { a: await read('vt-a'), b: await read('vt-b') };
  await page.evaluate(() => { window.__events.length = 0; });
  await page.locator('#vt-b').focus();
  await page.locator('#vt-b').press('+');
  await page.waitForTimeout(300);
  equal(await read('vt-a'), beforeAction.a, 'transform of vt-a');
  if ((await read('vt-b')) === beforeAction.b) throw new Error('vt-b did not move');
  const targets = await page.evaluate(() => [...new Set(window.__events.map(e => e[1]))]);
  equal(targets, ['vt-b'], 'targets of viewer events');
});

// Remove and recreate: one cleanup per removed instance, and nothing left running.
await open();
await record();
await patch({ selector: '#rail-desk', mode: 'append', elements: pair('vt-a', 'vt-b') });
const live = () => page.evaluate(() => ({
  observing: window.__observers.filter(o => o.observes && o.target.isConnected && !o.disconnects).length,
  frames: window.__frames.size,
}));
const baseline = (await live()).observing;
await page.evaluate(() => { window.__removed = document.getElementById('vt-a'); window.__seen = 0; for (const t of ['viewer-start', 'viewer-change', 'viewer-settled', 'viewer-end']) window.__removed.addEventListener(t, () => window.__seen++); });
await patch({ selector: '#vt-a', mode: 'remove' });
await check('remove: the observer is disconnected exactly once', async () => {
  const counts = await page.evaluate(() => window.__observers.filter(o => o.target === window.__removed).map(o => o.disconnects));
  equal(counts, [1], 'disconnects for the removed viewer');
});
await check('remove: no handler, timer or frame answers the removed element', async () => {
  await page.evaluate(() => {
    const el = window.__removed;
    el.dispatchEvent(new KeyboardEvent('keydown', { key: '+', bubbles: true }));
    el.dispatchEvent(new PointerEvent('pointerdown', { button: 0, pointerId: 9, bubbles: true }));
  });
  await page.waitForTimeout(500);
  equal(await page.evaluate(() => window.__seen), 0, 'events from the removed viewer');
});
await check('remove: one observer fewer remains', async () => equal((await live()).observing, baseline - 1, 'observers'));
await patch({ selector: '#rail-desk', mode: 'append', elements: viewer('vt-a') });
await check('recreate: one new observer starts', async () => equal((await live()).observing, baseline, 'observers'));
await check('recreate: the new viewer starts from the origin and responds', async () => {
  await page.locator('#vt-a').focus();
  await page.locator('#vt-a').press('+');
  await page.waitForTimeout(300);
  const state = await read('vt-a');
  if (!/scale\(1\.25\)/.test(state ?? '')) throw new Error('unexpected transform ' + state);
});
await check('remove everything: every observer of a removed viewer is disconnected', async () => {
  await patch({ selector: '#vt-pair', mode: 'remove' });
  await patch({ selector: '#vt-a', mode: 'remove' });
  await page.waitForTimeout(500);
  const state = await live();
  equal(state.observing, baseline - 2, 'observers');
});

await browser.close();

let failed = 0;
const rows = results.map(r => {
  const known = KNOWN.get(r.name);
  let status;
  if (r.ok) status = known ? 'FIXED (remove from KNOWN)' : 'pass';
  else status = known ? `known ${known}` : 'FAIL';
  if ((!r.ok && !known) || (r.ok && known)) failed++;
  return `${status.padEnd(14)} ${r.name}${r.ok ? '' : ' (' + r.message + ')'}`;
});
console.log(rows.join('\n'));
if (errors.length) console.log('\npage errors:\n' + [...new Set(errors)].join('\n'));
console.log(`\n${results.filter(r => r.ok).length}/${results.length} passed`);
process.exit(failed || errors.length ? 1 : 0);
