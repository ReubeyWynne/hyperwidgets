// Viewer identity and cleanup across server patches (issue #190).
//
// The reference is the RailMap viewer on the Site's /hyperrail page. Each case sends a server patch the way
// the pinned Datastar runtime receives it: the script fetches fresh HTML from the server, changes one label
// so that a visible update exists, and dispatches Datastar's own `datastar-fetch` event. Nothing replaces the
// morphing, so the results describe what the runtime does today.
//
// A case that fails on purpose is a `todo` that names the issue that will fix it. node:test reports it without
// failing the run. A todo that starts to pass shows as a pass, so remove the marker when #191 lands.
//
// The file starts its own Site on a free local port, so each run begins with fresh state. Set BASE_URL to use a
// Site that is already running. `dotnet inlay test RailMap` runs this file through the InlayTest item in
// samples/Site/Site.csproj, and `node --test viewer-identity.mjs` runs it alone after `dotnet build samples/Site -c Release`.
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { createServer } from 'node:net';
import { after, before, describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';

const root = fileURLToPath(new URL('../../', import.meta.url));
let base = process.env.BASE_URL;
let site;
let browser;
let page;
const errors = [];
const log = [];

const freePort = () => new Promise((resolve, reject) => {
  const probe = createServer().once('error', reject).listen(0, '127.0.0.1', () => {
    const { port } = probe.address();
    probe.close(() => resolve(port));
  });
});

// Serves plain HTTP, so no development certificate is needed. A browser opens one HTTP/1.1 connection for each stream.
async function startSite() {
  const port = await freePort();
  base = `http://127.0.0.1:${port}`;
  site = spawn('dotnet', ['run', '--project', 'samples/Site', '-c', 'Release', '--no-build', '--no-launch-profile'], {
    cwd: root,
    env: { ...process.env, ASPNETCORE_URLS: base, ASPNETCORE_ENVIRONMENT: 'Development' },
  });
  for (const stream of [site.stdout, site.stderr]) stream.on('data', chunk => log.push(String(chunk)));
  let exited = false;
  site.once('exit', () => { exited = true; });
  for (const deadline = Date.now() + 90_000; Date.now() < deadline; await new Promise(r => setTimeout(r, 250))) {
    if (exited) throw new Error('The Site exited early:\n' + log.join('').split('\n').slice(-30).join('\n'));
    try {
      if ((await fetch(base + '/hyperrail')).ok) return;
    } catch {}
  }
  throw new Error('The Site did not answer within 90 seconds:\n' + log.join('').split('\n').slice(-30).join('\n'));
}

before(async () => {
  if (!base) await startSite();
  browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
});

after(async () => {
  await page?.close();
  await browser?.close();
  site?.kill('SIGTERM');
  assert.deepEqual([...new Set(errors)], [], 'page errors');
});

const equal = (actual, expected, label) => assert.deepEqual(actual, expected, label);
const near = (actual, expected, label, tolerance = 0.6) =>
  assert.ok(Math.abs(actual - expected) <= tolerance, `${label}: expected ${expected}, got ${actual}`);

// Counts observers, listeners and timers that the plugin creates, per element, before any page script runs.
async function open() {
  await page?.close();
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

const targets = [
  ['one marker', '[id^=rail-marker-]'],
  ['the fleet', '#rail-fleet'],
  ['the keyed viewer', '#rail-view'],
  ['the enclosing region', '#rail-desk'],
];

// A morph that carries server HTML clears the layer's inline transform, because the server does not render the
// browser-owned camera. #191 decides the ownership contract that fixes this.
const clears = { todo: '#191: a keyed morph clears the layer transform' };

for (const [label, selector] of targets) {
  describe(`patching ${label}`, () => {
    const seen = {};
    before(async () => {
      await open();
      seen.before = await pose();
      await patch({ elements: await server(selector) });
      seen.after = await camera();
      seen.kept = await identity();
    });
    const cleared = ['the keyed viewer', 'the enclosing region'].includes(label) ? clears : {};
    it('updates the scene', async () => {
      const labels = await page.evaluate(() =>
        [...document.querySelectorAll('[id^=rail-marker-]')].filter(el => el.getAttribute('aria-label').endsWith(' PROBE')).length);
      equal(labels, 1, 'markers that show the patched label');
    });
    it('leaves the camera unchanged', cleared, () => equal(seen.after, seen.before, 'camera'));
    it('keeps the host', () => equal(seen.kept.host, true, 'host kept'));
    it('keeps the layer', () => equal(seen.kept.layer, true, 'layer kept'));
    it('moves the visible layer on the next gesture', () => gestureMoves(seen.before));
  });
}

describe('changing the scale limits', () => {
  const seen = {};
  before(async () => {
    await open();
    const view = page.locator('#rail-view');
    await view.focus();
    for (let i = 0; i < 8; i++) await view.press('+');
    await page.waitForTimeout(300);
    seen.before = await camera();
    await patch({ elements: await server('#rail-view', html => html.replace('data-hyper-viewer="1,4"', 'data-hyper-viewer="1,2"')) });
    seen.after = await camera();
  });
  const resets = { todo: '#191: Datastar re-runs the plugin when its attribute changes, which resets the camera' };
  it('keeps the camera within a lower maximum', resets, () => {
    equal(seen.before.scale, 4, 'scale before');
    near(seen.after.scale, 2, 'scale after', 0.001);
  });
  it('does not reset the camera', resets, () => {
    assert.ok(!(seen.after.x === 0 && seen.after.y === 0 && seen.after.scale === 1), 'camera reset to the origin');
  });
  it('keeps the camera inside the bounds', async () => {
    const width = await page.evaluate(() => document.getElementById('rail-view').clientWidth);
    assert.ok(seen.after.x <= 0.01 && seen.after.x >= width * (1 - seen.after.scale) - 0.01, 'x ' + seen.after.x + ' is outside the bounds');
  });
});

describe('reordering two keyed viewers', () => {
  const seen = {};
  before(async () => {
    await open();
    await record();
    await patch({ selector: '#rail-desk', mode: 'append', elements: pair('vt-a', 'vt-b') });
    await page.locator('#vt-a').focus();
    await page.locator('#vt-a').press('+');
    await page.waitForTimeout(300);
    seen.a0 = await read('vt-a');
    seen.b0 = await read('vt-b');
    await page.evaluate(() => {
      for (const id of ['vt-a', 'vt-b']) document.getElementById(id).__mark = id;
    });
    await patch({ elements: pair('vt-b', 'vt-a') });
  });
  it('moves both viewers without replacing them', async () => {
    const order = await page.evaluate(() => [...document.getElementById('vt-pair').children].map(el => [el.id, el.__mark]));
    equal(order, [['vt-b', 'vt-b'], ['vt-a', 'vt-a']], 'order and identity');
  });
  it('keeps each camera', { todo: '#191: the reorder clears both layer transforms' }, async () => {
    equal([await read('vt-a'), await read('vt-b')], [seen.a0, seen.b0], 'transforms');
  });
  it('sends an action to one viewer only', async () => {
    await page.waitForTimeout(300);
    const before = { a: await read('vt-a'), b: await read('vt-b') };
    await page.evaluate(() => { window.__events.length = 0; });
    await page.locator('#vt-b').focus();
    await page.locator('#vt-b').press('+');
    await page.waitForTimeout(300);
    equal(await read('vt-a'), before.a, 'transform of vt-a');
    assert.notEqual(await read('vt-b'), before.b, 'vt-b did not move');
    equal(await page.evaluate(() => [...new Set(window.__events.map(e => e[1]))]), ['vt-b'], 'targets of viewer events');
  });
});

describe('removing and recreating a viewer', () => {
  let baseline;
  const live = () => page.evaluate(() => ({
    observing: window.__observers.filter(o => o.observes && o.target.isConnected && !o.disconnects).length,
  }));
  before(async () => {
    await open();
    await record();
    await patch({ selector: '#rail-desk', mode: 'append', elements: pair('vt-a', 'vt-b') });
    baseline = (await live()).observing;
    await page.evaluate(() => {
      window.__removed = document.getElementById('vt-a');
      window.__seen = 0;
      for (const t of ['viewer-start', 'viewer-change', 'viewer-settled', 'viewer-end'])
        window.__removed.addEventListener(t, () => window.__seen++);
    });
    await patch({ selector: '#vt-a', mode: 'remove' });
  });
  it('disconnects the observer exactly once', async () => {
    const counts = await page.evaluate(() => window.__observers.filter(o => o.target === window.__removed).map(o => o.disconnects));
    equal(counts, [1], 'disconnects for the removed viewer');
  });
  it('leaves no handler, timer or frame that answers the removed element', async () => {
    await page.evaluate(() => {
      const el = window.__removed;
      el.dispatchEvent(new KeyboardEvent('keydown', { key: '+', bubbles: true }));
      el.dispatchEvent(new PointerEvent('pointerdown', { button: 0, pointerId: 9, bubbles: true }));
    });
    await page.waitForTimeout(500);
    equal(await page.evaluate(() => window.__seen), 0, 'events from the removed viewer');
  });
  it('leaves one observer fewer', async () => equal((await live()).observing, baseline - 1, 'observers'));
  it('starts one new observer on recreation', async () => {
    await patch({ selector: '#rail-desk', mode: 'append', elements: viewer('vt-a') });
    equal((await live()).observing, baseline, 'observers');
  });
  it('starts the recreated viewer at the origin and responds', async () => {
    await page.locator('#vt-a').focus();
    await page.locator('#vt-a').press('+');
    await page.waitForTimeout(300);
    const state = await read('vt-a');
    assert.match(state ?? '', /scale\(1\.25\)/, 'transform ' + state);
  });
  it('disconnects every observer of a removed viewer', async () => {
    await patch({ selector: '#vt-pair', mode: 'remove' });
    await patch({ selector: '#vt-a', mode: 'remove' });
    await page.waitForTimeout(500);
    equal((await live()).observing, baseline - 2, 'observers');
  });
});
