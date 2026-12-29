// Parse complete SSE records across arbitrary byte and line boundaries.
export class SseEvents {
  constructor(onEvent) { this.onEvent = onEvent; this.decoder = new TextDecoder(); this.buffer = ''; this.event = ''; this.data = []; }
  push(bytes) {
    this.buffer += this.decoder.decode(bytes, { stream: true });
    let match;
    while ((match = /\r\n|\r|\n/.exec(this.buffer))) {
      if (match[0] === '\r' && match.index === this.buffer.length - 1) break;
      const line = this.buffer.slice(0, match.index);
      this.buffer = this.buffer.slice(match.index + match[0].length);
      if (line === '') {
        if (this.event) this.onEvent({ name: this.event, data: this.data });
        this.event = ''; this.data = [];
      } else if (line.startsWith('event:')) this.event = line.slice(6).replace(/^ /, '');
      else if (line.startsWith('data:')) this.data.push(line.slice(5).replace(/^ /, ''));
    }
  }
}

export function sceneRoot(event, floorId) {
  if (event.name !== 'datastar-patch-elements') return null;
  const selector = event.data.find(line => line.startsWith('selector '))?.slice(9).trim();
  const html = event.data.filter(line => line.startsWith('elements ')).map(line => line.slice(9)).join('\n');
  const root = selector ? /^#([\w-]+)$/.exec(selector)?.[1]
    : /^\s*<[\w:-]+\b[^>]*\bid\s*=\s*["']([^"']+)["']/i.exec(html)?.[1];
  return root === 'dh-floors' || root === `dh-floor-${floorId}` ? root : null;
}
