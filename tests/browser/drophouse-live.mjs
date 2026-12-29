import assert from 'node:assert/strict';
import { chromium } from 'playwright-core';
import { SseEvents, sceneRoot } from './sse-events.mjs';

const base = (process.env.BASE_URL ?? 'https://localhost:5085').replace(/\/$/, '');
const browser = await chromium.launch({
  executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome',
  args: ['--no-sandbox', '--ignore-certificate-errors'],
});

async function watch(context, page) {
  const cdp = await context.newCDPSession(page);
  const streams = new Set();
  const chunks = [];
  const events = [];
  const parsers = new Map();
  const posts = [];
  const pendingPosts = new Map();
  page.on('request', request => {
    if (request.method() === 'POST' && request.url().includes('/drophouse/'))
      pendingPosts.set(request, { url: request.url(), started: performance.now() });
  });
  page.on('response', response => {
    const post = pendingPosts.get(response.request());
    if (!post) return;
    response.text().then(body => posts.push({ ...post, status: response.status(), body, elapsed: performance.now() - post.started }));
  });
  cdp.on('Network.requestWillBeSent', event => {
    if (event.request.url.includes('/drophouse/live')) streams.add(event.requestId);
  });
  cdp.on('Network.responseReceived', async event => {
    if (!streams.has(event.requestId)) return;
    const parser = new SseEvents(name => events.push(name));
    const pending = [];
    parsers.set(event.requestId, { parser, pending });
    const { bufferedData } = await cdp.send('Network.streamResourceContent', { requestId: event.requestId });
    if (bufferedData) parser.push(Buffer.from(bufferedData, 'base64'));
    for (const data of pending) parser.push(data);
    parsers.get(event.requestId).pending = null;
  });
  cdp.on('Network.dataReceived', event => {
    if (!streams.has(event.requestId)) return;
    chunks.push(event.encodedDataLength);
    if (event.data) {
      const entry = parsers.get(event.requestId);
      const data = Buffer.from(event.data, 'base64');
      if (entry?.pending) entry.pending.push(data);
      else entry?.parser.push(data);
    }
  });
  return cdp.send('Network.enable').then(() => ({
    clear() { chunks.length = 0; posts.length = 0; events.length = 0; },
    posts,
    chunks,
    largeStreamUpdates() { return events.filter(event => sceneRoot(event, 4)).length; },
  }));
}

const noWorldPatch = (posts, route) => {
  const matches = posts.filter(post => post.url.includes(route));
  assert.ok(matches.length > 0, `observed POST ${route}`);
  for (const post of matches) {
    assert.equal(post.status, 200, `${route} accepted`);
    assert.ok(!post.body.includes('datastar-patch-elements'), `${route} did not patch DOM`);
    assert.ok(!post.body.includes('_dhFrame'), `${route} did not publish a physics frame`);
    assert.ok(!post.body.includes('_dhState'), `${route} did not publish world state signals`);
  }
  return matches;
};

try {
  const firstContext = await browser.newContext({ viewport: { width: 1440, height: 1900 }, ignoreHTTPSErrors: true });
  const secondContext = await browser.newContext({ viewport: { width: 390, height: 844 }, ignoreHTTPSErrors: true });
  const first = await firstContext.newPage();
  const second = await secondContext.newPage();
  await second.addInitScript(() => {
    window.__partAnimations = [];
    const animate = Element.prototype.animate;
    Element.prototype.animate = function (frames, options) {
      if (this.matches('[data-dh-part]')) window.__partAnimations.push({ frames, options });
      return animate.call(this, frames, options);
    };
  });
  const firstWire = await watch(firstContext, first);
  const secondWire = await watch(secondContext, second);
  await first.goto(`${base}/drophouse`, { waitUntil: 'load' });
  await second.goto(`${base}/drophouse`, { waitUntil: 'load' });
  await first.waitForSelector('#dh-house[data-svg-interp][data-svg-drag]');
  await first.waitForSelector('.dh-m-slot:not([hidden])', { timeout: 5000 });
  await second.waitForSelector('#dh-house[data-svg-interp][data-svg-drag]');
  await first.waitForTimeout(120);
  await first.evaluate(() => {
    window.__dhMarbleSamples = [];
    const sample = () => {
      window.__dhMarbleSamples.push({ at: performance.now(), visible: document.querySelectorAll('.dh-m-slot:not([hidden])').length });
      requestAnimationFrame(sample);
    };
    requestAnimationFrame(sample);
  });
  firstWire.clear(); secondWire.clear();

  await first.getByRole('button', { name: /Bolt on Floor 4/i }).click();
  await first.waitForSelector('#dh-floor-4');
  await second.waitForSelector('#dh-floor-4');
  await first.waitForTimeout(120);
  noWorldPatch(firstWire.posts, '/floor/add');
  assert.equal(firstWire.largeStreamUpdates(), 1, 'owner received one structural patch through SSE');
  assert.equal(secondWire.largeStreamUpdates(), 1, 'second viewer received one structural patch through SSE');

  firstWire.clear(); secondWire.clear();
  let count = await first.locator('#dh-floor-4 [data-dh-part]').count();
  await first.getByRole('button', { name: 'Add Bumper to your floor' }).click();
  await first.waitForFunction(n => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === n + 1, count);
  await second.waitForFunction(n => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === n + 1, count);
  await first.waitForTimeout(120);
  const add = noWorldPatch(firstWire.posts, '/part/add/');
  assert.ok(add.every(post => post.body.includes('datastar-patch-signals')), 'add keeps local selection signals');
  assert.equal(firstWire.largeStreamUpdates(), 1, 'add DOM update arrives once on owner stream');
  assert.equal(secondWire.largeStreamUpdates(), 1, 'add DOM update arrives once on second viewer stream');

  firstWire.clear(); secondWire.clear();
  const selected = first.locator('#dh-floor-4 [data-dh-part]').last();
  const beforeRotate = await selected.getAttribute('transform');
  await first.getByRole('button', { name: 'Rotate selected part right 15 degrees' }).click();
  await first.waitForFunction(before => document.querySelector('#dh-floor-4 [data-dh-part]:last-of-type')?.getAttribute('transform') !== before, beforeRotate);
  await first.waitForTimeout(120);
  noWorldPatch(firstWire.posts, '/part/rotate/');
  assert.equal(firstWire.largeStreamUpdates(), 1, 'rotation DOM update arrives once on owner stream');
  assert.equal(secondWire.largeStreamUpdates(), 1, 'rotation DOM update arrives once on second viewer stream');

  firstWire.clear(); secondWire.clear();
  await first.getByRole('button', { name: /Boost fan on floor 2/i }).click();
  await first.waitForSelector('[data-dh-index="1"] [data-dh-pop].dh-pop', { timeout: 3000 });
  await first.waitForTimeout(100);
  const poke = noWorldPatch(firstWire.posts, '/part/poke/');
  assert.ok(poke.every(post => post.body.length === 0), 'poke POST has no response patch');
  assert.equal(firstWire.largeStreamUpdates(), 0, 'poke frame uses a small signal update on owner stream');
  assert.equal(secondWire.largeStreamUpdates(), 0, 'poke frame uses a small signal update on second viewer stream');

  firstWire.clear(); secondWire.clear();
  count = await first.locator('#dh-floor-4 [data-dh-part]').count();
  await first.getByRole('button', { name: 'Add Flipper to your floor' }).click();
  await first.waitForFunction(n => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === n + 1, count);
  await second.waitForFunction(n => document.querySelectorAll('#dh-floor-4 [data-dh-part]').length === n + 1, count);
  await first.waitForTimeout(120);
  const flipper = first.locator('#dh-floor-4 [data-dh-part]').last();
  const box = await flipper.boundingBox();
  assert.ok(box, 'flipper is visible for drag');
  firstWire.clear(); secondWire.clear();
  await second.evaluate(() => { window.__partAnimations = []; });
  const oldTransform = await flipper.getAttribute('transform');
  await first.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await first.mouse.down();
  await first.mouse.move(box.x + box.width / 2 + 40, box.y + box.height / 2 + 18, { steps: 12 });
  assert.equal(firstWire.posts.filter(post => post.url.includes('/part/move')).length, 0, 'dragging sends no intermediate moves');
  assert.equal(await second.locator('#dh-floor-4 [data-dh-part]').last().getAttribute('transform'), oldTransform, 'other viewer sees the committed pose while dragging');
  await first.mouse.up();
  await first.waitForFunction(old => [...document.querySelectorAll('#dh-floor-4 [data-dh-part]')].at(-1)?.getAttribute('transform') !== old, oldTransform, { timeout: 5000 });
  try {
    await second.waitForFunction((old) => {
    const part = [...document.querySelectorAll('#dh-floor-4 [data-dh-part]')].at(-1);
    return part && part.getAttribute('transform') !== old;
    }, oldTransform, { timeout: 5000 });
  } catch (error) {
    const actual = await second.locator('#dh-floor-4 [data-dh-part]').last().getAttribute('transform');
    throw new Error(`second viewer did not receive dragged pose (${oldTransform} -> ${actual}): ${error.message}`);
  }
  await first.waitForTimeout(120);
  const moves = noWorldPatch(firstWire.posts, '/part/move');
  assert.equal(moves.length, 1, 'one final move is sent');
  assert.equal(await first.locator('[data-dh-preview]').count(), 0, 'preview is removed after the stream update');
  assert.ok(await second.evaluate(() => window.__partAnimations.length > 0), 'other viewer animates committed movement');
  await second.emulateMedia({ reducedMotion: 'reduce' });
  const reducedAnimations = await second.evaluate(() => window.__partAnimations.length);
  await second.locator('#dh-floor-4 [data-dh-part]').last().evaluate(part => part.setAttribute('transform', 'translate(200 140) rotate(25)'));
  await second.waitForTimeout(50);
  assert.equal(await second.evaluate(() => window.__partAnimations.length), reducedAnimations, 'reduced motion skips part interpolation');
  assert.ok(moves.every(post => post.body.length === 0), 'drag and commit POSTs have no response patches');
  assert.equal(firstWire.largeStreamUpdates(), 1, 'drag commit DOM update arrives once on owner stream');
  assert.equal(secondWire.largeStreamUpdates(), 1, 'drag commit DOM update arrives once on second viewer stream');
  const elapsed = moves.map(post => post.elapsed).sort((a, b) => a - b);
  console.log(`PASS drag wire evidence — ${moves.length} POSTs, ${moves.reduce((sum, post) => sum + post.body.length, 0)} response bytes, median ${elapsed[Math.floor(elapsed.length / 2)].toFixed(1)} ms, one structural SSE update (${firstWire.chunks.reduce((sum, bytes) => sum + bytes, 0)} stream bytes)`);
  const marbleVisibility = await first.evaluate(() => {
    let zeroStarted = null;
    let longestZero = 0;
    for (const sample of window.__dhMarbleSamples) {
      if (sample.visible === 0) zeroStarted ??= sample.at;
      else if (zeroStarted !== null) {
        longestZero = Math.max(longestZero, sample.at - zeroStarted);
        zeroStarted = null;
      }
    }
    if (zeroStarted !== null) longestZero = Math.max(longestZero, performance.now() - zeroStarted);
    return { frames: window.__dhMarbleSamples.length, longestZero };
  });
  assert.ok(marbleVisibility.frames > 30, 'sampled marble visibility through structural edits');
  assert.ok(marbleVisibility.longestZero < 100, `marble slots recover promptly across floor transitions and edits: ${marbleVisibility.longestZero.toFixed(1)} ms empty`);

  await first.reload({ waitUntil: 'load' });
  await first.waitForSelector('#dh-floor-4 [data-dh-part]');
  await first.waitForSelector('.dh-m-slot:not([hidden])', { timeout: 5000 });
  assert.equal(await first.locator('#dh-floor-4 [data-dh-part]').count(), count + 1, 'reload restores the latest committed floor from SSR');

  await firstContext.close();
  await secondContext.close();
} finally {
  await browser.close();
}
