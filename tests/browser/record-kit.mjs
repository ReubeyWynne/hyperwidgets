import { chromium } from 'playwright-core';
import { mkdirSync } from 'node:fs';

// Records the demo's /kit page for the README: a popover, a menu, a dialog, a sheet and the theme toggle.
// Start a fresh demo on port 5080 first. The script writes kit.webm to OUT (default /tmp/kit-video).
//
// This ffmpeg command turns the video into docs/images/kit.gif. Build the palette from a few key frames plus
// a swatch of their saturated colours, or the small red and amber details fade to grey:
//   ffmpeg -i kit.webm -i palette.png -lavfi "fps=10,scale=820:-1:flags=lanczos[x];[x][1:v]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" kit.gif
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const out = process.env.OUT ?? '/tmp/kit-video';
mkdirSync(out, { recursive: true });
const W = 1100, H = 700;

const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: W, height: H }, colorScheme: 'light', recordVideo: { dir: out, size: { width: W, height: H } } });

// A video has no pointer, so the page draws one. It sits in the top layer, above modal dialogs.
await context.addInitScript(() => addEventListener('DOMContentLoaded', () => {
  const dot = document.createElement('div');
  dot.setAttribute('popover', 'manual');
  Object.assign(dot.style, {
    position: 'fixed', inset: 'auto', margin: 0, padding: 0, width: '18px', height: '18px', borderRadius: '50%',
    background: 'rgba(20,20,20,.35)', border: '2px solid #fff', boxShadow: '0 0 0 1px rgba(0,0,0,.4)',
    pointerEvents: 'none', left: '-40px', top: '-40px', transform: 'translate(-50%,-50%)', transition: 'scale .12s',
  });
  document.body.append(dot);
  dot.showPopover();
  const raise = () => { try { dot.hidePopover(); dot.showPopover(); } catch { } };
  addEventListener('mousemove', e => { dot.style.left = e.clientX + 'px'; dot.style.top = e.clientY + 'px'; }, true);
  addEventListener('mousedown', () => dot.style.scale = '0.7', true);
  addEventListener('mouseup', () => { dot.style.scale = '1'; setTimeout(raise, 30); setTimeout(raise, 250); }, true);
  addEventListener('keydown', () => setTimeout(raise, 30), true);
}));

const page = await context.newPage();
const moveTo = async selector => {
  const box = await page.locator(selector).first().boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2, { steps: 18 });
};
const click = async (selector, pause = 700) => {
  await moveTo(selector);
  await page.waitForTimeout(150);
  await page.mouse.down(); await page.waitForTimeout(80); await page.mouse.up();
  await page.waitForTimeout(pause);
};

await page.goto(base + '/kit');
await page.waitForTimeout(800);
await page.mouse.move(W / 2, H / 2);
await page.waitForTimeout(600);
await click('button[commandfor=kit-info]', 1400);
await page.keyboard.press('Escape'); await page.waitForTimeout(400);
await click('button[commandfor=kit-menu]');
await click('#kit-menu button:has-text("Archive")', 1100);
await click('button[command=show-modal][commandfor=kit-dialog]', 600);
await click('#kit-dialog input[type=email]', 0);
await page.keyboard.type('ada@example.com', { delay: 55 }); await page.waitForTimeout(400);
await click('#kit-dialog button:has-text("Send invite")', 1100);
await click('button[command=show-modal][commandfor=kit-sheet]', 1300);
await click('#kit-sheet button:has-text("Done")');
await click('button:has-text("Theme:")');          // system to light
await click('button:has-text("Theme:")', 1800);    // light to dark

const video = page.video();
await page.close();
await video.saveAs(`${out}/kit.webm`);
await video.delete();
await context.close();
await browser.close();
console.log(`${out}/kit.webm`);
