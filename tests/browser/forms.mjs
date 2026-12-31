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
const orderForm = p.locator('form:has(#order-result)');
const orderSubmit = orderForm.locator('button[type="submit"]');
await p.waitForFunction(() => /^\d{4}-\d{2}-\d{2}$/.test(document.querySelector('input[name=delivery]')?.value ?? ''));

const disclosure = p.locator('details summary').first();
await disclosure.focus();
check('the disclosure summary is keyboard focusable', await disclosure.evaluate(e => document.activeElement === e));
await p.keyboard.press('Enter');
check('Enter toggles the native disclosure', await disclosure.locator('xpath=..').evaluate(e => e.open));
await p.keyboard.press('Space');
check('Space toggles the native disclosure closed', !(await disclosure.locator('xpath=..').evaluate(e => e.open)));

const types = await p.$$eval('form input,form textarea', e => e.map(x => `${x.type}:${x.name}`));
check('the form has text, number, date and text area fields', ['text:name', 'number:quantity', 'date:delivery', 'textarea:notes'].every(t => types.includes(t)), types.join(' '));

const rejectedBy = async name => {
  const field = orderForm.locator(`input[name="${name}"]`);
  await field.evaluate(input => input.addEventListener('invalid', () => { input.dataset.testInvalid = ''; }, { once: true }));
  await orderSubmit.click();
  await orderForm.locator(`input[name="${name}"][data-test-invalid]`).waitFor();
};
await rejectedBy('name');
check('an empty required field blocks the request', posts.length === 0);

await p.fill('input[name=name]', 'Ada');
await p.fill('input[name=quantity]', '30');
await rejectedBy('quantity');
check('a number above max blocks the request', posts.length === 0, await p.$eval('input[name=quantity]', e => e.validationMessage));

const matchPost = (request, path) => request.method() === 'POST' && new URL(request.url()).pathname === path;
await p.fill('input[name=quantity]', '3');
const [orderPost] = await Promise.all([
  p.waitForRequest(r => matchPost(r, '/regions/order')),
  orderSubmit.click(),
]);
await p.locator('#order-result').filter({ hasText: 'Placed 3 for Ada' }).waitFor();
const body = orderPost.postDataJSON();
check('a valid form posts once', posts.length === 1);
check('the number signal is a number', body.orderQuantity === 3, JSON.stringify(body.orderQuantity));
check('the date signal holds an ISO date', /^\d{4}-\d{2}-\d{2}$/.test(body.orderDelivery ?? ''), body.orderDelivery);
check('the server patches the result', (await p.textContent('#order-result')).includes('Placed 3 for Ada'));
check('the order sends no file in its signals', !('orderAttachment' in body), Object.keys(body).join(','));
check('no console errors', errs.length === 0, errs.join('; '));

// Keyed order lines (plain POST round-trip: add, fill, move up, remove, save)
await p.click('#lines-form button[value="add"]');
check('the clicked named submitter is sent in the native form post', new URLSearchParams(posts.at(-1) ?? '').get('op') === 'add', posts.at(-1) ?? '');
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

// Edit state, protected input, double submit and concurrent edits on the keyed lines form
const form = '#lines-form';
const state = (page = p) => page.locator(form).getAttribute('data-state');
await p.goto(base + '/forms');
await p.waitForSelector(form);
check('a form that nobody has edited is clean', (await state()) === 'clean');
await p.fill(`${form} input[name="Customer"]`, 'Typed but unsaved');
check('the first edit makes the form dirty', (await state()) === 'dirty');

await orderForm.locator('input[name="name"]').fill('Grace');
await Promise.all([
  p.waitForRequest(r => matchPost(r, '/regions/order')),
  orderSubmit.click(),
]);
await p.locator('#order-result').filter({ hasText: /Placed \d+ for Grace/ }).waitFor();
check('an unrelated patch keeps the typed text and the dirty state',
  (await p.inputValue(`${form} input[name="Customer"]`)) === 'Typed but unsaved' && (await state()) === 'dirty');

// A save in flight: the form reports pending, and a second submission is ignored
const saves = [];
const onSave = r => { if (r.method() === 'POST' && r.url().endsWith('/forms/lines')) saves.push(r.postData()); };
p.on('request', onSave);
const inFlight = await p.evaluate(sel => {
  const f = document.querySelector(sel);
  const save = f.querySelector('button[value="save"]');
  const seen = [];
  f.addEventListener('submit', () => seen.push(f.dataset.state));
  f.requestSubmit(save);
  const afterFirst = { state: f.dataset.state, busy: f.getAttribute('aria-busy'), disabled: save.getAttribute('aria-disabled') };
  f.requestSubmit(save);
  return { afterFirst, seen };
}, form);
check('a submission in flight makes the form pending and busy',
  inFlight.afterFirst.state === 'pending' && inFlight.afterFirst.busy === 'true' && inFlight.afterFirst.disabled === 'true', JSON.stringify(inFlight));
check('a second submission during the first is ignored', inFlight.seen.length === 1, JSON.stringify(inFlight.seen));
await p.locator('#lines-summary').waitFor();
p.off('request', onSave);
check('only one save request reaches the server', saves.length === 1, String(saves.length));
check('a successful save redirects to a clean form that shows the result',
  new URL(p.url()).pathname === '/forms' && (await state()) === 'clean'
  && (await p.inputValue(`${form} input[name="Customer"]`)) === 'Typed but unsaved');

// A failed save returns a clean form that keeps the attempt
await p.fill(`${form} input[name="Lines[k2].Quantity"]`, '12x');
await Promise.all([p.waitForResponse(r => r.url().endsWith('/forms/lines')), p.click(`${form} button[value="save"]`)]);
await p.waitForSelector('#lines-summary-errors[role="alert"]');
check('a failed save leaves no pending state and keeps the attempt',
  (await state()) === 'clean' && (await p.inputValue(`${form} input[name="Lines[k2].Quantity"]`)) === '12x'
  && (await p.locator(form).getAttribute('aria-busy')) === null);

// Correcting the failed value and saving again succeeds
await p.fill(`${form} input[name="Lines[k2].Quantity"]`, '3');
await p.click(`${form} button[value="save"]`);
await p.locator('#lines-summary').waitFor();
check('correcting the invalid value and saving again succeeds',
  (await p.locator('#lines-summary-errors[role="alert"]').count()) === 0 && (await p.locator('#lines-summary').innerText()).includes('k2=Copper spring(3)'),
  await p.locator('#lines-summary').innerText());

// A concurrent edit: another user saves first, so this form conflicts and keeps the attempt
await p.goto(base + '/forms');
await p.waitForSelector(form);
const staleVersion = await p.inputValue(`${form} input[name="__version"]`);
await p.evaluate(() => fetch('/forms/other-user', { method: 'POST' }));
await p.fill(`${form} input[name="Customer"]`, 'Ada after the other save');
const conflictResponse = await Promise.all([p.waitForResponse(r => r.url().endsWith('/forms/lines')), p.click(`${form} button[value="save"]`)]);
await p.waitForSelector('#lines-conflict[role="alert"]');
const conflict = await p.evaluate(sel => ({
  state: document.querySelector(sel).dataset.state,
  attempt: document.querySelector(`${sel} input[name="Customer"]`).value,
  notice: document.querySelector('#lines-conflict').textContent,
  version: document.querySelector(`${sel} input[name="__version"]`).value,
}), form);
check('a stale save returns 422 with the conflict state', conflictResponse[0].status() === 422 && conflict.state === 'conflict', JSON.stringify(conflict));
check('the conflict shows the server values and keeps the attempt',
  conflict.notice.includes('Grace Hopper') && conflict.attempt === 'Ada after the other save');
check('the conflict carries the server version so that saving again succeeds on purpose',
  conflict.version !== staleVersion);
await p.click(`${form} button[value="save"]`);
await p.locator('#lines-summary').waitFor();
check('saving again after a conflict replaces the server values',
  (await p.inputValue(`${form} input[name="Customer"]`)) === 'Ada after the other save' && (await p.locator('#lines-conflict').count()) === 0);

const phone = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 390, height: 844 } });
await phone.goto(base + '/forms');
await phone.waitForSelector('#lines-form');
await phone.fill('#lines-form input[name="Lines[k2].Quantity"]', '12x');
await phone.click('#lines-form button[value="save"]');
await phone.waitForSelector('#lines-summary-errors[role="alert"]');
const phoneOverflow = await phone.evaluate(() => document.documentElement.scrollWidth > innerWidth);
check('forms page with error summary fits on a phone without horizontal overflow', !phoneOverflow);
await phone.close();

// A form in a dialog sends its own fields and no signals, and the answer closes the dialog.
const guest = await b.newPage({ ignoreHTTPSErrors: true, viewport: { width: 900, height: 900 } });
const guestErrors = [];
const guestPosts = [];
guest.on('pageerror', e => guestErrors.push(String(e)));
guest.on('request', r => { if (r.method() === 'POST') guestPosts.push(r); });
await guest.goto(base + '/forms');
await guest.waitForTimeout(300);
await guest.click('button:has-text("Sign the guest book")');
const isOpen = () => guest.$eval('#guest-sign', d => d.open);
check('the guest dialog opens', await isOpen());
await guest.click('#guest-form button[type=submit]');
await guest.waitForTimeout(200);
check('an empty name is not sent', guestPosts.length === 0 && await isOpen());
await guest.fill('#guest-form input[name=guest]', 'Grace & Co');
await guest.locator('#guest-form').evaluate(form => {
  for (const [name, value, checked] of [
    ['tags', 'first'], ['tags', 'second'], ['selected', 'yes', true], ['omitted', 'no', false],
  ]) {
    const input = document.createElement('input');
    input.type = checked === undefined ? 'hidden' : 'checkbox';
    input.name = name;
    input.value = value;
    input.checked = checked ?? false;
    form.append(input);
  }
});
await guest.click('#guest-form button[type=submit]');
await guest.waitForSelector('#guest-list > :has-text("Grace & Co"), #guest-list > :text("Grace & Co")');
const guestFields = new URLSearchParams(guestPosts[0]?.postData() ?? '');
check('enhanced Submit sends the clicked named submitter and successful form fields',
  guestPosts.length === 1 && guestFields.size === 5 && guestFields.get('guest') === 'Grace & Co'
  && guestFields.get('op') === 'sign' && guestFields.getAll('tags').join(',') === 'first,second'
  && guestFields.get('selected') === 'yes' && !guestFields.has('omitted'), guestFields.toString());
await guest.waitForFunction(() => !document.getElementById('guest-sign').open);
check('the answer closes the dialog', !(await isOpen()));
check('the guest book has no script errors', guestErrors.length === 0, guestErrors.join('; '));
await guest.close();

// The attachment form is a plain multipart post, so the file never goes into a signal.
const upload = await b.newPage({ ignoreHTTPSErrors: true });
const uploadPosts = [];
upload.on('request', r => { if (r.method() === 'POST') uploadPosts.push(r); });
await upload.goto(base + '/forms');
await upload.waitForSelector('form[enctype="multipart/form-data"] input[type=file][name=attachment]');
await upload.setInputFiles('input[name=attachment]', { name: 'a.pdf', mimeType: 'application/pdf', buffer: Buffer.from('hello pdf') });
await Promise.all([upload.waitForURL(u => new URL(u).pathname === '/forms/attachment'), upload.click('form[enctype="multipart/form-data"] button[type=submit]')]);
check('a native multipart post sends the file', uploadPosts.length === 1 && (uploadPosts[0].headers()['content-type'] ?? '').startsWith('multipart/form-data'), uploadPosts[0]?.headers()['content-type']);
check('the server reads the file from the form', (await upload.textContent('#attachment-result')).includes('Received a.pdf (9 bytes)'));
await upload.close();

// Exercise real document submissions with scripts disabled.
const plain = await b.newPage({ javaScriptEnabled: false, ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 } });
await plain.goto(base + '/forms');
const quantity = plain.locator('#lines-form input[name="Lines[k2].Quantity"]');
const priority = plain.locator('#line-row-k2 input[value="priority"]');
const gift = plain.locator('#line-row-k2 input[value="gift"]');
await quantity.fill('12x');
await priority.check();
await gift.check();

const plainSubmit = async selector => {
  const [response] = await Promise.all([
    plain.waitForNavigation(),
    plain.locator(selector).click(),
  ]);
  return response.status();
};
const moved = await plainSubmit('#line-row-k2 button[value="up:k2"]');
check('a no-JS reorder preserves malformed text and both checkbox values',
  moved === 200 && await quantity.inputValue() === '12x' && await priority.isChecked() && await gift.isChecked()
  && await plain.locator('#lines-form input[name="Lines.index"]').first().inputValue() === 'k2');
await priority.uncheck();
await gift.uncheck();
const added = await plainSubmit('#lines-form button[value="add"]');
const rowKeys = await plain.locator('#lines-form input[name="Lines.index"]').evaluateAll(fields => fields.map(field => field.value));
const addedKey = rowKeys.at(-1);
check('a no-JS add preserves malformed text and the deliberate clear',
  added === 200 && rowKeys.length === 3 && await quantity.inputValue() === '12x' && !await priority.isChecked() && !await gift.isChecked());
const removed = await plainSubmit(`#line-row-${addedKey} button[value="remove:${addedKey}"]`);
const invalid = await plainSubmit('#lines-form button[value="save"]');
check('a no-JS remove and invalid save preserve the attempt and return the summary',
  removed === 200 && invalid === 422 && await quantity.inputValue() === '12x'
  && await plain.locator('#lines-summary-errors[role="alert"]').count() === 1);
await plain.close();

const enhanced = await p.locator(form).evaluate(async form => {
  const body = new URLSearchParams(new FormData(form, form.querySelector('button[value="save"]')));
  body.set('Lines[k2].Quantity', '12x');
  const response = await fetch(form.action, { method: 'POST', headers: { 'Datastar-Request': 'true' }, body });
  return { type: response.headers.get('content-type'), body: await response.text() };
});
check('the enhanced order response includes the same attempted value and validation summary',
  enhanced.type?.startsWith('text/event-stream') && enhanced.body.includes('12x')
  && enhanced.body.includes('Enter a whole number.') && enhanced.body.includes('datastar-patch-elements'));

await b.close();
console.log(out.join('\n'));
if (out.some(l => l.startsWith('FAIL'))) process.exit(1);
