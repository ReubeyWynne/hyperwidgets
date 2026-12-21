import { suite } from './support/suite.mjs';

suite('HTTP/2 streams on the demo', { app: 'Demo', script: 'streams.mjs', https: true });
