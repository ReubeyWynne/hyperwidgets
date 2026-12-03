import { chromium } from 'playwright-core';
import { mkdirSync } from 'node:fs';

// Checks the theme tokens in four states: the system mode light or dark, each with and without a forced mode.
// Set SHOTS to a folder to keep a screenshot of the home and About pages in each state.
const base = process.env.BASE_URL ?? 'http://localhost:5080';
const shots = process.env.SHOTS ?? '/tmp/pwtest';
mkdirSync(shots, { recursive: true });
const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const results = [];
const check = (name, ok, detail = '') => results.push(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}`);

const rgb = hex => {
  const n = parseInt(hex.slice(1), 16);
  return `rgb(${n >> 16}, ${(n >> 8) & 255}, ${n & 255})`;
};
const light = { surface: '#f8fafc', onSurface: '#1f2937', container: '#ffffff', primary: '#4f46e5' };
const dark = { surface: '#0b1020', onSurface: '#e2e8f0', container: '#161b33', primary: '#a5b4fc' };

const style = (page, selector, property) =>
  page.locator(selector).first().evaluate((e, p) => getComputedStyle(e)[p], property);

async function open(system, forced) {
  const context = await browser.newContext({ viewport: { width: 1100, height: 760 }, colorScheme: system });
  if (forced) await context.addCookies([{ name: 'hw-theme', value: forced, url: base }]);
  const page = await context.newPage();
  const errors = [];
  page.on('pageerror', e => errors.push(String(e)));
  page.on('console', m => { if (m.type() === 'error' && !(m.location().url ?? '').endsWith('/favicon.ico')) errors.push(m.text()); });
  return { context, page, errors };
}

const states = [
  { system: 'light', forced: null, expect: light },
  { system: 'dark', forced: null, expect: dark },
  { system: 'dark', forced: 'light', expect: light },
  { system: 'light', forced: 'dark', expect: dark },
];

for (const { system, forced, expect } of states) {
  const label = `${system} system${forced ? `, forced ${forced}` : ''}`;
  const { context, page, errors } = await open(system, forced);
  await page.goto(base + '/');
  await page.waitForTimeout(300);

  check(`${label}: data-theme`, (await page.evaluate(() => document.documentElement.dataset.theme ?? null)) === forced);
  check(`${label}: page background`, (await style(page, 'body', 'backgroundColor')) === rgb(expect.surface), await style(page, 'body', 'backgroundColor'));
  check(`${label}: page text`, (await style(page, '#app', 'color')) === rgb(expect.onSurface), await style(page, '#app', 'color'));
  check(`${label}: card`, (await style(page, '#counter', 'backgroundColor')) === rgb(expect.container), await style(page, '#counter', 'backgroundColor'));
  check(`${label}: filled button`, (await style(page, '#counter button:has-text("+")', 'backgroundColor')) === rgb(expect.primary));

  // The nav bar is dark in every state, and its text must use the dark text colour, not the one inherited from the body.
  check(`${label}: nav background`, (await style(page, '#nav', 'backgroundColor')) === rgb(dark.container), await style(page, '#nav', 'backgroundColor'));
  check(`${label}: nav text`, (await style(page, '#nav > div > span', 'color')) === rgb(dark.onSurface), await style(page, '#nav > div > span', 'color'));
  const toggleLabel = (await page.locator('#nav button[title]').innerText()).trim();
  check(`${label}: toggle label`, toggleLabel.endsWith({ light: 'Light', dark: 'Dark' }[forced] ?? 'System'), toggleLabel);
  await page.screenshot({ path: `${shots}/home-${system}-system${forced ? `-forced-${forced}` : ''}.png` });

  await page.goto(base + '/settings/about');
  await page.waitForTimeout(300);
  const card = title => `xpath=//span[text()="${title}"]/ancestor::div[contains(@style,"border:")][1]`;
  check(`${label}: always-light card`, (await style(page, card('Always light'), 'backgroundColor')) === rgb(light.container));
  check(`${label}: always-light text`, (await style(page, card('Always light'), 'color')) === rgb(light.onSurface));
  check(`${label}: always-dark card`, (await style(page, card('Always dark'), 'backgroundColor')) === rgb(dark.container));
  check(`${label}: always-dark text`, (await style(page, card('Always dark'), 'color')) === rgb(dark.onSurface));
  const promoButton = await style(page, `${card('Promo theme')} >> button:has-text("Filled")`, 'backgroundColor');
  check(`${label}: promo primary`, promoButton === rgb(expect === light ? '#0f766e' : '#5eead4'), promoButton);
  const success = await page.locator('span', { hasText: /^Saved$/ }).nth(1).evaluate(e => getComputedStyle(e).color);
  check(`${label}: extra role`, success === rgb('#4ade80'), success);
  await page.screenshot({ path: `${shots}/about-${system}-system${forced ? `-forced-${forced}` : ''}.png`, fullPage: true });

  check(`${label}: no console errors`, errors.length === 0, errors.join(' | '));
  await context.close();
}

// The toggle cycles system, light, dark and back without a request, and the choice survives navigation and reload.
{
  const { context, page, errors } = await open('light', null);
  await page.goto(base + '/');
  await page.waitForTimeout(300);
  let requests = 0;
  page.on('request', () => requests++);
  const toggle = page.locator('#nav button[title]');
  const mode = () => page.evaluate(() => document.documentElement.dataset.theme ?? 'system');
  const cookie = async () => (await context.cookies()).find(c => c.name === 'hw-theme')?.value ?? null;

  await toggle.click();
  check('toggle: light', (await mode()) === 'light' && (await cookie()) === 'light' && (await toggle.innerText()).trim().endsWith('Light'));
  await toggle.click();
  check('toggle: dark', (await mode()) === 'dark' && (await cookie()) === 'dark', `${await mode()} ${await cookie()}`);
  check('toggle: page turns dark', (await style(page, 'body', 'backgroundColor')) === rgb(dark.surface));
  check('toggle: no requests', requests === 0, requests);

  await page.click('#nav a[href="/todos"]');
  await page.waitForTimeout(500);
  check('toggle: navigation keeps the mode', page.url().endsWith('/todos') && (await mode()) === 'dark');
  await page.reload();
  await page.waitForTimeout(300);
  check('toggle: reload keeps the mode', (await mode()) === 'dark' && (await style(page, 'body', 'backgroundColor')) === rgb(dark.surface));

  await toggle.click();
  check('toggle: back to system', (await mode()) === 'system' && (await cookie()) === null && (await style(page, 'body', 'backgroundColor')) === rgb(light.surface));
  check('toggle: no console errors', errors.length === 0, errors.join(' | '));
  await context.close();
}

await browser.close();
console.log(results.join('\n'));
if (results.some(r => r.startsWith('FAIL'))) process.exit(1);
