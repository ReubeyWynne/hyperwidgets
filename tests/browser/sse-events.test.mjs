import { test } from 'node:test';
import assert from 'node:assert/strict';
import { SseEvents, sceneRoot } from './sse-events.mjs';

test('parses split and coalesced records without losing partial frames', () => {
  const found = [];
  const parser = new SseEvents(e => found.push(e.name));
  const bytes = new TextEncoder().encode('event: datastar-patch-elements\r\ndata: café\r\n\r\nevent: datastar-patch-signals\n\ndata: ignored\n\nevent: datastar-patch-elements\n\n');
  for (let i = 0; i < bytes.length; i += 3) parser.push(bytes.slice(i, i + 3));
  assert.deepEqual(found, ['datastar-patch-elements', 'datastar-patch-signals', 'datastar-patch-elements']);
});

test('counts scene roots without matching descendants or unrelated patches', () => {
  const events = [];
  const parser = new SseEvents(e => events.push(e));
  parser.push(new TextEncoder().encode(`event: datastar-patch-elements\ndata: elements <div id="header"><div id="dh-floor-4"></div></div>\n\nevent: datastar-patch-elements\ndata: elements <div id="credits"></div>\n\nevent: datastar-patch-elements\ndata: elements <g id="dh-floor-4"></g>\n\nevent: datastar-patch-elements\ndata: selector #dh-floors\ndata: elements <div></div>\n\n`));
  assert.deepEqual(events.map(e => sceneRoot(e, 4)).filter(Boolean), ['dh-floor-4', 'dh-floors']);
});
