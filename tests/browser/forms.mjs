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

// Keyed order lines (plain POST round-trip: add, fill, move up, remove, save)
await p.click('#lines-form button[value="add"]');
await p.waitForSelector('#line-row-k3');
await p.fill('#lines-form input[name="Lines[k3].Label"]', 'Steel bolt');
await p.fill('#lines-form input[name="Lines[k3].Quantity"]', '7');
await p.click('#line-row-k3 button[value="up:k3"]');
await p.waitForFunction(() => {
  const rows = [...document.querySelectorAll('#lines-form [id^="line-row-"]')].map(e => e.id);
  return rows.indexOf('line-row-k3') < rows.indexOf('line-row-k2');
});
await p.click('#line-row-k1 button[value="remove:k1"]');
await p.waitForSelector('#line-row-k1', { state: 'detached' });
await p.click('#lines-form button[value="save"]');
await p.waitForSelector('#lines-summary');
const linesSummary = await p.textContent('#lines-summary');
check('keyed form round-trips add, remove and reorder',
  linesSummary?.includes('Saved 2 lines for Ada Lovelace: k3=Steel bolt(7), k2=Copper spring(5)'),
  linesSummary ?? '');

// Invalid number: HTTP 422, attempted value retained, summary anchor focuses control
await p.fill('#lines-form input[name="Lines[k2].Quantity"]', '12x');
const [invalidResp] = await Promise.all([
  p.waitForResponse(r => r.url().includes('/forms/lines') && r.request().method() === 'POST'),
  p.click('#lines-form button[value="save"]'),
]);
await p.waitForSelector('#lines-summary-errors[role="alert"]');
const invalidInfo = await p.evaluate(() => {
  const input = document.querySelector('#lines-form input[name="Lines[k2].Quantity"]');
  const desc = input?.getAttribute('aria-describedby');
  return {
    value: input?.value,
    invalid: input?.getAttribute('aria-invalid'),
    descText: desc ? document.getElementById(desc)?.textContent : '',
  };
});
check('invalid number returns 422, preserves 12x and links error via aria-describedby',
  invalidResp.status() === 422 && invalidInfo.value === '12x' && invalidInfo.invalid === 'true'
  && (invalidInfo.descText ?? '').includes('Enter a whole number.'),
  JSON.stringify({ status: invalidResp.status(), ...invalidInfo }));
await p.locator('#lines-summary-errors a[data-hw-part="form-summary-link"]').first().focus();
await p.keyboard.press('Enter');
check('summary anchor moves keyboard focus to the invalid field',
  await p.evaluate(() => document.activeElement?.getAttribute('name') === 'Lines[k2].Quantity'));

// Cross-field validation: total > 20 links both quantity inputs and summary anchors
await p.fill('#lines-form input[name="Lines[k3].Quantity"]', '15');
await p.fill('#lines-form input[name="Lines[k2].Quantity"]', '10');
const [crossResp] = await Promise.all([
  p.waitForResponse(r => r.url().includes('/forms/lines') && r.request().method() === 'POST'),
  p.click('#lines-form button[value="save"]'),
]);
await p.waitForSelector('#lines-summary-errors[role="alert"]');
const crossInfo = await p.evaluate(() => {
  const q3 = document.querySelector('#lines-form input[name="Lines[k3].Quantity"]');
  const q2 = document.querySelector('#lines-form input[name="Lines[k2].Quantity"]');
  const links = [...document.querySelectorAll('#lines-summary-errors a[data-hw-part="form-summary-link"]')].map(a => a.getAttribute('href'));
  return {
    summary: document.getElementById('lines-summary-errors')?.textContent ?? '',
    links,
    q3Invalid: q3?.getAttribute('aria-invalid'),
    q2Invalid: q2?.getAttribute('aria-invalid'),
    q3Desc: q3?.getAttribute('aria-describedby') ? document.getElementById(q3.getAttribute('aria-describedby'))?.textContent : '',
    q2Desc: q2?.getAttribute('aria-describedby') ? document.getElementById(q2.getAttribute('aria-describedby'))?.textContent : '',
  };
});
check('cross-field error returns 422 and links both quantity controls',
  crossResp.status() === 422
  && crossInfo.summary.includes('cannot exceed 20')
  && crossInfo.links.length === 2
  && crossInfo.q3Invalid === 'true' && crossInfo.q2Invalid === 'true'
  && (crossInfo.q3Desc ?? '').includes('cannot exceed 20')
  && (crossInfo.q2Desc ?? '').includes('cannot exceed 20'),
  JSON.stringify({ status: crossResp.status(), ...crossInfo }));
await p.locator('#lines-summary-errors a[data-hw-part="form-summary-link"]').nth(1).focus();
await p.keyboard.press('Enter');
check('cross-field summary second anchor focuses second quantity input',
  await p.evaluate(() => document.activeElement?.getAttribute('name') === 'Lines[k2].Quantity'));

const phone = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 390, height: 844 } });
await phone.goto(base + '/forms');
await phone.waitForSelector('#lines-form');
await phone.fill('#lines-form input[name="Lines[k2].Quantity"]', '12x');
await phone.click('#lines-form button[value="save"]');
await phone.waitForSelector('#lines-summary-errors[role="alert"]');
const phoneOverflow = await phone.evaluate(() => document.documentElement.scrollWidth > innerWidth);
check('forms page with error summary fits on a phone without horizontal overflow', !phoneOverflow);
await phone.close();

await b.close();
console.log(out.join('\n'));
if (out.some(l => l.startsWith('FAIL'))) process.exit(1);
