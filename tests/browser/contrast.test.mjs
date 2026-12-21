import { suite } from './support/suite.mjs';

suite('contrast on the demo', { app: 'Demo', script: 'contrast.mjs', env: { VIRTUAL_ONLY: '1' } });
