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
  export const effect = () => () => {};
  export const filtered = opts => bridge.filtered(opts);
  export const root = {};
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
let docListeners = new Map();
let historyCalls = [];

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
globalThis.location = { pathname: '/page', search: '', hash: '', href: 'http://local/page' };
globalThis.history = {
  state: null,
  replaceState(_state, _title, next) {
    historyCalls.push(next);
  },
};
globalThis.document = {
  getElementById(id) {
    return elementsById.get(id) ?? null;
  },
  addEventListener(type, fn) {
    const list = docListeners.get(type) ?? [];
    list.push(fn);
    docListeners.set(type, list);
  },
  removeEventListener(type, fn) {
    const list = docListeners.get(type);
    if (!list) return;
    docListeners.set(type, list.filter(item => item !== fn));
  },
  dispatchEvent(event) {
    for (const fn of [...(docListeners.get(event.type) ?? [])]) fn(event);
  },
  createElement(tag) {
    return makeElement(null, { isRegion: false, tagName: tag });
  },
};

await import(scriptUrl);

function deferred() {
  let resolve, reject;
  const promise = new Promise((res, rej) => { resolve = res; reject = rej; });
  return { promise, resolve, reject };
}

function makeElement(id, { isRegion = true, isConnected = true, attrs = {}, parent = null, tagName = 'div' } = {}) {
  const map = new Map(Object.entries(attrs));
  const listeners = new Map();
  const el = {
    id,
    tagName: tagName.toUpperCase(),
    className: '',
    textContent: '',
    type: '',
    isConnected,
    parent,
    children: [],
    hasAttribute: name => map.has(name),
    getAttribute: name => map.get(name) ?? null,
    setAttribute: (name, value) => map.set(name, String(value)),
    removeAttribute: name => map.delete(name),
    append(...nodes) {
      for (const n of nodes) el.children.push(n);
    },
    replaceChildren(...nodes) {
      el.children = [...nodes];
    },
    addEventListener(type, fn) {
      const list = listeners.get(type) ?? [];
      list.push(fn);
      listeners.set(type, list);
    },
    click() {
      for (const fn of [...(listeners.get('click') ?? [])]) fn({ target: el });
    },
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
  if (isRegion) map.set('data-hyper-region', '');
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
    docListeners = new Map();
    historyCalls = [];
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
    assert.equal(capturedWrite.opts.retryMaxCount, 0);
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

  it('renders a retry alert on rejected GET reads, skips history replace, and retries the same URL', async () => {
    makeElement('reg-1');
    const content = makeElement('reg-1-content', { isRegion: false, attrs: { 'aria-busy': 'true' } });
    const calls = [];
    let fail = true;

    methodHandlers.set('get', (_ctx, url, opts) => {
      calls.push({ url, retry: opts.retry, retryMaxCount: opts.retryMaxCount });
      if (fail) {
        fail = false;
        return Promise.reject(new Error('network down'));
      }
      return Promise.resolve();
    });

    await hyperRegion().apply(ctx(), 'reg-1', 'get', '/r/1?sort=size', false, true);
    assert.deepEqual(calls, [{ url: '/r/1?sort=size', retry: 'never', retryMaxCount: 0 }]);
    assert.equal(content.hasAttribute('aria-busy'), false);
    assert.deepEqual(historyCalls, []);

    const alert = content.children[0];
    assert.equal(alert.className, 'w layout-error');
    assert.equal(alert.getAttribute('role'), 'alert');
    const btn = alert.children[1];
    assert.equal(btn.getAttribute('data-hyper-retry'), '');
    assert.equal(btn.textContent, 'Retry');

    btn.click();
    await Promise.resolve();
    await Promise.resolve();
    assert.deepEqual(calls, [
      { url: '/r/1?sort=size', retry: 'never', retryMaxCount: 0 },
      { url: '/r/1?sort=size', retry: 'never', retryMaxCount: 0 },
    ]);
    assert.deepEqual(historyCalls, ['/page?sort=size']);
  });

  it('renders a retry alert when datastar-fetch emits error on a GET read', async () => {
    makeElement('reg-2');
    const content = makeElement('reg-2-content', { isRegion: false });
    const trigger = { id: 'btn-sort' };
    let calls = 0;

    methodHandlers.set('get', (callCtx) => {
      calls++;
      if (calls === 1) {
        globalThis.document.dispatchEvent({ type: 'datastar-fetch', detail: { el: callCtx.el, type: 'error' } });
      }
      return Promise.resolve();
    });

    await hyperRegion().apply({ el: trigger, error: () => {}, cleanups: new Map() }, 'reg-2', 'get', '/r/2?page=2', false, true);
    assert.equal(calls, 1);
    assert.deepEqual(historyCalls, []);
    const btn = content.children[0].children[1];
    assert.equal(btn.getAttribute('data-hyper-retry'), '');

    btn.click();
    await Promise.resolve();
    await Promise.resolve();
    assert.equal(calls, 2);
    assert.deepEqual(historyCalls, ['/page?page=2']);
  });

  it('does not render an error fallback when a GET read is aborted or unmounted', async () => {
    const el = makeElement('reg-abort');
    const content = makeElement('reg-abort-content', { isRegion: false });
    const cleanup = hyperRegionAttr().apply({ el });
    const gate = deferred();

    methodHandlers.set('get', () => gate.promise);

    const p = hyperRegion().apply(ctx(), 'reg-abort', 'get', '/r/abort', false);
    cleanup();
    gate.reject(new Error('aborted'));
    await p;
    assert.equal(content.children.length, 0);
  });

  it('never renders a retry button or replays a failed POST write', async () => {
    makeElement('reg-w');
    const content = makeElement('reg-w-content', { isRegion: false });
    let posts = 0;

    methodHandlers.set('post', () => {
      posts++;
      return Promise.reject(new Error('save failed'));
    });

    await assert.rejects(hyperRegion().apply(ctx(), 'reg-w', 'post', '/r/w/save', true), /save failed/);
    assert.equal(posts, 1);
    assert.equal(content.children.length, 0);
  });

  it('isolates retry state between concurrent regions', async () => {
    makeElement('reg-a');
    const contentA = makeElement('reg-a-content', { isRegion: false });
    makeElement('reg-b');
    const contentB = makeElement('reg-b-content', { isRegion: false });
    const calls = [];

    methodHandlers.set('get', (_ctx, url) => {
      calls.push(url);
      if (url === '/r/a' && calls.filter(u => u === '/r/a').length === 1) {
        return Promise.reject(new Error('region a down'));
      }
      return Promise.resolve();
    });

    await hyperRegion().apply(ctx(), 'reg-a', 'get', '/r/a', false);
    await hyperRegion().apply(ctx(), 'reg-b', 'get', '/r/b', false);
    assert.equal(contentA.children.length, 1);
    assert.equal(contentB.children.length, 0);

    const retryA = contentA.children[0].children[1];
    retryA.click();
    await Promise.resolve();
    await Promise.resolve();
    assert.deepEqual(calls, ['/r/a', '/r/b', '/r/a']);
  });
});
