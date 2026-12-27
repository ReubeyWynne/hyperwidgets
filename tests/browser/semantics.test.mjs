import { suite } from './support/suite.mjs';

const engines = process.env.PLAYWRIGHT_BROWSERS ?? 'chromium';
suite(`semantics in ${engines}`, {
  app: 'Demo',
  script: 'semantics.mjs',
  env: { PLAYWRIGHT_BROWSERS: engines },
});
