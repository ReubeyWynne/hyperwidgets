import { chromium } from 'playwright-core';

// Checks the typed inputs, the file input and the form validation on the demo's /forms page.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const out = [];
const check = (n, ok, d = '') => out.push(`${ok ? 'PASS' : 'FAIL'} ${n} ${d}`);

const p = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 900, height: 900 } });
const posts = [];
const errs = [];
p.on('request', r => { if (r.method() === 'POST') posts.push(r.postData()); });
p.on('pageerror', e => errs.push(String(e)));
p.on('console', m => { if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errs.push(m.text()); });
await p.goto(base + '/forms');
await p.waitForSelector('form input[name=name]');
await p.waitForTimeout(500);

const types = await p.$$eval('form input,form textarea', e => e.map(x => `${x.type}:${x.name}`));
check('the form has text, number, date, text area and file fields', ['text:name', 'number:quantity', 'date:delivery', 'textarea:notes', 'file:attachment'].every(t => types.includes(t)), types.join(' '));

await p.click('button[type=submit]');
await p.waitForTimeout(300);
check('an empty required field blocks the request', posts.length === 0);

await p.fill('input[name=name]', 'Ada');
await p.fill('input[name=quantity]', '30');
await p.click('button[type=submit]');
await p.waitForTimeout(300);
check('a number above max blocks the request', posts.length === 0, await p.$eval('input[name=quantity]', e => e.validationMessage));

await p.fill('input[name=quantity]', '3');
await p.setInputFiles('input[name=attachment]', { name: 'a.pdf', mimeType: 'application/pdf', buffer: Buffer.from('hello pdf') });
await p.waitForTimeout(300);
await p.click('button[type=submit]');
await p.waitForTimeout(800);
const body = posts[0] ? JSON.parse(posts[0]) : {};
check('a valid form posts once', posts.length === 1);
check('the number signal is a number', body.orderQuantity === 3, JSON.stringify(body.orderQuantity));
check('the date signal holds an ISO date', /^\d{4}-\d{2}-\d{2}$/.test(body.orderDelivery ?? ''), body.orderDelivery);
check('the file signal holds the file as base64', body.orderAttachment?.[0]?.contents === Buffer.from('hello pdf').toString('base64'));
check('the server patches the result', (await p.textContent('#order-result')).includes('Placed 3 for Ada') && (await p.textContent('#order-result')).includes('9 bytes'));
check('no console errors', errs.length === 0, errs.join('; '));

await b.close();
console.log(out.join('\n'));
if (out.some(l => l.startsWith('FAIL'))) process.exit(1);
