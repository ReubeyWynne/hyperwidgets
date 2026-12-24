import { suite } from './support/suite.mjs';

// The app starts with the process environment, so this turns on antiforgery tokens for it.
process.env.HYPER_CSRF = 'token';
suite('sign-in without script with antiforgery tokens', { app: 'Demo', script: 'login.mjs' });
