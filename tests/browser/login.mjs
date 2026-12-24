import { chromium } from 'playwright-core';

// Signs in on the demo's /login page with JavaScript turned off. The page sends no script, so the form posts natively.
// Run it against an app in either CSRF mode: HYPER_CSRF=token makes the form carry the antiforgery token.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const out = [];
const check = (n, ok, d = '') => out.push(`${ok ? 'PASS' : 'FAIL'} ${n} ${d}`);

const context = await b.newContext({ ignoreHTTPSErrors: true, javaScriptEnabled: false });
const p = await context.newPage();

const first = await p.goto(base + '/login');
const html = await p.content();
check('the page answers 200', first.status() === 200, String(first.status()));
check('the page has no script element and no Datastar expression', !/<script/i.test(html) && !/\sdata-(on|bind|init|signals)/.test(html));
check('the policy refuses all script', (first.headers()['content-security-policy'] ?? '').includes("script-src 'none'"), first.headers()['content-security-policy']);

await p.fill('input[name=user]', 'ada');
await p.fill('input[name=password]', 'not-the-password');
const [bad] = await Promise.all([p.waitForNavigation(), p.click('button[type=submit]')]);
const failed = await p.content();
check('a wrong password answers 401 with the error', bad.status() === 401 && (failed.includes("don't match") || failed.includes('don&#39;t match')), String(bad.status()));
check('a failed sign-in keeps the user name', await p.inputValue('input[name=user]') === 'ada');
check('a failed sign-in never sends the password back', !failed.includes('not-the-password') && await p.inputValue('input[name=password]') === '');

await p.fill('input[name=password]', 'analytical');
await Promise.all([p.waitForURL(u => new URL(u).pathname === '/'), p.click('button[type=submit]')]);
check('the right password leaves the sign-in page', new URL(p.url()).pathname === '/', p.url());

console.log(out.join('\n'));
await b.close();
process.exit(out.some(l => l.startsWith('FAIL')) ? 1 : 0);
