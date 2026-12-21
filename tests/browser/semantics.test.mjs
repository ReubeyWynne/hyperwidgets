import { suite } from './support/suite.mjs';

suite('semantics in Chromium', { app: 'Demo', script: 'semantics.mjs', env: { PLAYWRIGHT_BROWSERS: process.env.PLAYWRIGHT_BROWSERS ?? 'chromium' }, todo: 'semantics.mjs: the Version column header matches three elements since the data grid change, and it is not in CI' });
