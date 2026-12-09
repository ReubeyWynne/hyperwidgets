import { afterEach, beforeEach, describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { registerHooks } from 'node:module';
import { fileURLToPath } from 'node:url';

const scriptUrl = new URL('../../Hyper/Scripts/hyper-regions.js', import.meta.url).href;

const datastarMockSource = `
  const bridge = globalThis.__hyperRegionsDatastarMock;
  export const action = def => bridge.registerAction(def);
  export const attribute = def => bridge.registerAttribute(def);
  export const actions = new Proxy({}, { get: (_, name) => (...args) => bridge.callAction(name, ...args) });
  export const filtered = opts => bridge.filtered(opts);
  export const startPeeking = () => bridge.startPeeking();
  export const stopPeeking = () => bridge.stopPeeking();
`;

registerHooks({
  resolve(specifier, context, nextResolve) {
    if (specifier === 'datastar') {
      return { url: 'mock:datastar', format: 'module', shortCircuit: true };
    }
    return nextResolve(specifier, context);
  },
  load(url, context, nextLoad) {
    if (url === 'mock:datastar') {
      return { format: 'module', source: datastarMockSource, shortCircuit: true };
    }
    if (url === scriptUrl) {
      return { format: 'module', source: readFileSync(fileURLToPath(scriptUrl), 'utf8'), shortCircuit: true };
    }
    return nextLoad(url, context);
  },
});

const registeredActions = new Map();
const registeredAttributes = new Map();
let peekDepth = 0;
let currentSignals = {};
let methodHandlers = new Map();
let elementsById = new Map();

const bridge = {
  registerAction(def) {
    registeredActions.set(def.name, def);
  },
  registerAttribute(def) {
    registeredAttributes.set(def.name, def);
  },
  callAction(name, ...args) {
    if (registeredActions.has(name)) {
      return registeredActions.get(name).apply(...args);
    }
    const handler = methodHandlers.get(name);
    if (!handler) throw new Error(`Unexpected action '${name}'`);
    return handler(...args);
  },
  filtered(opts) {
    return { __peekDepth: peekDepth, __opts: opts, ...currentSignals };
  },
  startPeeking() {
    peekDepth++;
  },
  stopPeeking() {
    peekDepth--;
  },
};

globalThis.__hyperRegionsDatastarMock = bridge;
globalThis.document = {
  getElementById(id) {
    return elementsById.get(id) ?? null;
  },
};

await import(scriptUrl);

function deferred() {
  let resolve, reject;
  const promise = new Promise((res, rej) => { resolve = res; reject = rej; });
  return { promise, resolve, reject };
}

function makeElement(id, { isRegion = true, isConnected = true, attrs = {}, parent = null } = {}) {
  const map = new Map(Object.entries(attrs));
  if (isRegion) map.set('data-hyper-region', '');
  const el = {
    id,
    isConnected,
    parent,
    hasAttribute: name => map.has(name),
    getAttribute: name => map.get(name) ?? null,
    setAttribute: (name, value) => map.set(name, String(value)),
    removeAttribute: name => map.delete(name),
    closest(selector) {
      if (selector === '[data-hyper-region]') {
        for (let cur = el; cur; cur = cur.parent) {
          if (cur.hasAttribute('data-hyper-region')) return cur;
        }
        return null;
      }
      return null;
    },
  };
  if (id) elementsById.set(id, el);
  return el;
}

describe('hyper-regions.js', () => {
  const hyperRegion = () => registeredActions.get('hyperRegion');
  const hyperRegionAttr = () => registeredAttributes.get('hyper-region');
  const hyperLoadAttr = () => registeredAttributes.get('hyper-load');
  const ctx = () => ({ el: {}, error: () => {}, cleanups: new Map() });

  beforeEach(() => {
    peekDepth = 0;
    currentSignals = { filter: 'all' };
    methodHandlers = new Map();
    elementsById = new Map();
  });

  afterEach(() => {
    assert.equal(peekDepth, 0, 'startPeeking/stopPeeking must remain balanced');
  });

  it('registers hyperRegion action and hyper-region / hyper-load attributes', () => {
    assert.ok(hyperRegion());
    assert.ok(hyperRegionAttr());
    assert.ok(hyperLoadAttr());
  });

  it('aborts an earlier in-flight read when a newer read starts on the same region', async () => {
    makeElement('reg-1');
    const gates = [deferred(), deferred()];
    const calls = [];

    methodHandlers.set('get', (_ctx, url, opts) => {
      calls.push({ url, controller: opts.requestCancellation });
      return gates[calls.length - 1].promise;
    });

    const p1 = hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1?page=1', false);
    assert.equal(calls.length, 1);
    assert.equal(calls[0].controller.signal.aborted, false);

    const p2 = hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1?page=2', false);
    assert.equal(calls.length, 2);
    assert.equal(calls[0].controller.signal.aborted, true);
    assert.equal(calls[1].controller.signal.aborted, false);

    gates[0].resolve();
    gates[1].resolve();
    await Promise.all([p1, p2]);
  });

  it('drops reads while a write is queued or running on the region', async () => {
    makeElement('reg-1');
    const writeGate = deferred();
    let getCalls = 0;

    methodHandlers.set('post', () => writeGate.promise);
    methodHandlers.set('get', () => { getCalls++; });

    const writePromise = hyperRegion().apply(ctx(), 'reg-1', 'post', '/r/1/cmd', true);
    await hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1', false);
    assert.equal(getCalls, 0);

    writeGate.resolve();
    await writePromise;

    await hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1', false);
    assert.equal(getCalls, 1);
  });

  it('aborts active reads on write, snapshots signals inside startPeeking/stopPeeking, and clears aria-busy', async () => {
    const el = makeElement('reg-1');
    const readGate = deferred();
    const writeGate = deferred();
    let readController;
    let capturedWrite;

    methodHandlers.set('get', (_ctx, _url, opts) => {
      readController = opts.requestCancellation;
      return readGate.promise;
    });
    methodHandlers.set('post', (_ctx, url, opts) => {
      capturedWrite = { url, opts };
      return writeGate.promise;
    });

    const readPromise = hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1', false);
    currentSignals = { title: 'Task 1', _local: 'secret' };

    const writePromise = hyperRegion().apply(ctx(), 'reg-1', 'post', '/r/1/add', true);
    assert.equal(readController.signal.aborted, true);
    assert.equal(el.getAttribute('aria-busy'), 'true');
    assert.equal(peekDepth, 0);

    await Promise.resolve();
    assert.equal(capturedWrite.url, '/r/1/add');
    assert.equal(capturedWrite.opts.requestCancellation, 'disabled');
    assert.equal(capturedWrite.opts.retry, 'never');
    assert.equal(capturedWrite.opts.payload.__peekDepth, 1);
    assert.equal(capturedWrite.opts.payload.title, 'Task 1');

    readGate.resolve();
    writeGate.resolve();
    await Promise.all([readPromise, writePromise]);

    assert.equal(el.hasAttribute('aria-busy'), false);
  });

  it('serialises concurrent writes FIFO, preserves invocation snapshots, and continues after rejected writes', async () => {
    const el = makeElement('reg-1');
    const gate1 = deferred();
    const gate2 = deferred();
    const started = [];

    methodHandlers.set('post', (_ctx, url, opts) => {
      started.push({ url, payload: opts.payload });
      return started.length === 1 ? gate1.promise : gate2.promise;
    });

    currentSignals = { step: 1 };
    const p1 = hyperRegion().apply(ctx(), 'reg-1', 'post', '/r/1/one', true);

    currentSignals = { step: 2 };
    const p2 = hyperRegion().apply(ctx(), 'reg-1', 'post', '/r/1/two', true);

    // Neither write bypasses the FIFO queue; write 1 runs first, write 2 waits even after p1 starts.
    await Promise.resolve();
    assert.equal(started.length, 1);
    assert.equal(started[0].url, '/r/1/one');
    assert.equal(started[0].payload.step, 1);
    assert.equal(el.getAttribute('aria-busy'), 'true');

    gate1.reject(new Error('network blip'));
    await assert.rejects(p1, /network blip/);

    // Write 2 runs immediately after write 1 fails and still carries its original snapshot.
    await Promise.resolve();
    await Promise.resolve();
    assert.equal(started.length, 2);
    assert.equal(started[1].url, '/r/1/two');
    assert.equal(started[1].payload.step, 2);
    assert.equal(el.getAttribute('aria-busy'), 'true');

    gate2.resolve();
    await p2;
    assert.equal(el.hasAttribute('aria-busy'), false);
  });

  it('aborts active reads and skips unmounted queued writes when hyper-region cleans up', async () => {
    const el = makeElement('reg-1');
    const cleanup = hyperRegionAttr().apply({ el });
    const readGate = deferred();
    const writeGate1 = deferred();
    let readController;
    const executedUrls = [];

    methodHandlers.set('get', (_ctx, _url, opts) => {
      readController = opts.requestCancellation;
      return readGate.promise;
    });
    methodHandlers.set('post', (_ctx, url) => {
      executedUrls.push(url);
      return writeGate1.promise;
    });

    const readPromise = hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1', false);
    cleanup();
    assert.equal(readController.signal.aborted, true);
    readGate.resolve();
    await readPromise;

    // Re-mount and queue two writes, then unmount while the first is in-flight.
    const cleanup2 = hyperRegionAttr().apply({ el });
    const p1 = hyperRegion().apply(ctx(), 'reg-1', 'post', '/r/1/w1', true);
    const p2 = hyperRegion().apply(ctx(), 'reg-1', 'post', '/r/1/w2', true);
    await Promise.resolve();
    assert.deepEqual(executedUrls, ['/r/1/w1']);

    cleanup2();
    writeGate1.resolve();
    await Promise.all([p1, p2]);
    assert.deepEqual(executedUrls, ['/r/1/w1']);
  });

  it('triggers a GET read from hyper-load using the closest region host', async () => {
    const host = makeElement('reg-lazy');
    const child = makeElement(null, {
      isRegion: false,
      parent: host,
      attrs: { 'data-hyper-load': '/r/lazy?sort=newest' },
    });
    const orphan = makeElement(null, {
      isRegion: false,
      attrs: { 'data-hyper-load': '/r/orphan' },
    });

    const loaded = [];
    methodHandlers.set('get', (_ctx, url) => {
      loaded.push(url);
      return Promise.resolve();
    });

    hyperLoadAttr().apply({ el: orphan, error: () => {} });
    hyperLoadAttr().apply({ el: child, error: () => {} });
    await Promise.resolve();

    assert.deepEqual(loaded, ['/r/lazy?sort=newest']);
  });

  it('ignores missing elements or elements without data-hyper-region', async () => {
    makeElement('plain', { isRegion: false });
    let called = false;
    methodHandlers.set('post', () => { called = true; });
    methodHandlers.set('get', () => { called = true; });

    await hyperRegion().apply(ctx(), 'missing', 'post', '/x', true);
    await hyperRegion().apply(ctx(), 'plain', 'get', '/x', false);
    assert.equal(called, false);
  });
});
