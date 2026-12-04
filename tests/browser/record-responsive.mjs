import { chromium } from 'playwright-core';
import { mkdirSync } from 'node:fs';

// Records the demo's /kit page in a frame that narrows from 1100 px to 390 px and widens again, for the README.
// On the way it opens the navigation drawer and the bottom sheet. Start a fresh demo on port 5080 first.
// The script writes responsive.webm to OUT (default /tmp/kit-video). record-kit.mjs has the ffmpeg step for the GIF.
const base = process.env.BASE_URL ?? 'https://localhost:5080';
const out = process.env.OUT ?? '/tmp/kit-video';
mkdirSync(out, { recursive: true });
const W = 1100, H = 730;

// The stage is a dark page with the demo in an iframe, a width label above it and a drawn pointer.
const stage = `<!doctype html><html><head><style>
html,body{margin:0;height:100%;background:#1d2021;overflow:hidden;font:12px ui-monospace,monospace;color:#bbb}
#wrap{position:absolute;top:30px;bottom:0;left:50%;transform:translateX(-50%);width:1100px;}
iframe{border:0;width:100%;height:100%;background:#fff;display:block}
#w{position:absolute;top:8px;left:0;right:0;text-align:center;letter-spacing:.05em}
#c{position:fixed;width:18px;height:18px;border-radius:50%;background:rgba(20,20,20,.35);border:2px solid #fff;box-shadow:0 0 0 1px rgba(0,0,0,.4);pointer-events:none;left:-40px;top:-40px;transform:translate(-50%,-50%);transition:scale .12s;z-index:9}
</style></head><body><div id="w"></div><div id="wrap"><iframe src="${base}/kit"></iframe></div><div id="c"></div>
<script>
const wrap=document.getElementById('wrap'),lab=document.getElementById('w');
const show=()=>lab.textContent=Math.round(wrap.getBoundingClientRect().width)+' px';
new ResizeObserver(show).observe(wrap);
window.setW=w=>{wrap.style.width=w+'px'};
window.cur=(x,y,s)=>{const c=document.getElementById('c');c.style.left=x+'px';c.style.top=y+'px';if(s!==undefined)c.style.scale=s};
</script></body></html>
`;

const b = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? '/usr/bin/google-chrome', args: ['--no-sandbox'] });
const ctx = await b.newContext({ ignoreHTTPSErrors: true, viewport: { width: W, height: H }, colorScheme: 'light', recordVideo: { dir: out, size: { width: W, height: H } } });
const p = await ctx.newPage();
await p.setContent(stage);
const f = p.frameLocator('iframe');
await p.waitForTimeout(1500);
let cx=W/2,cy=H/2;
const glide=async(x,y,steps=18)=>{for(let i=1;i<=steps;i++){const t=i/steps,e=t*t*(3-2*t);const nx=cx+(x-cx)*e,ny=cy+(y-cy)*e;await p.evaluate(([a,b])=>cur(a,b),[nx,ny]);await p.mouse.move(nx,ny);await p.waitForTimeout(16);}cx=x;cy=y;};
const click=async(sel,pause=800)=>{const bb=await f.locator(sel).first().boundingBox();await glide(bb.x+bb.width/2,bb.y+bb.height/2);await p.waitForTimeout(150);await p.evaluate(()=>document.getElementById('c').style.scale=0.7);await p.mouse.click(cx,cy);await p.evaluate(()=>document.getElementById('c').style.scale=1);await p.waitForTimeout(pause);};
const resize=async(from,to,ms)=>{const n=Math.round(ms/33);for(let i=1;i<=n;i++){const t=i/n,e=t*t*(3-2*t);await p.evaluate(w=>setW(w),Math.round(from+(to-from)*e));await p.waitForTimeout(33);}};
await p.evaluate(()=>cur(-40,-40));
await p.waitForTimeout(800);
await resize(1100,390,4500);
await p.waitForTimeout(1200);
// scroll the data list into view inside the frame
await f.locator('.ui-dl-head').first().evaluate(e=>e.closest('section,div').scrollIntoView({behavior:'smooth',block:'start'})).catch(()=>{});
await p.waitForTimeout(1600);
await f.locator('h1').first().evaluate(e=>e.scrollIntoView({behavior:'smooth'})).catch(()=>{});
await p.waitForTimeout(900);
await click('.ui-shell-menu',1300);
await click('nav.ui-shell-nav a:has-text("Kit")',1000);
await click('button[command=show-modal][commandfor=kit-sheet]',1600);
await click('#kit-sheet button:has-text("Done")',900);
await p.evaluate(()=>cur(-40,-40));
await resize(390,1100,4000);
await p.waitForTimeout(1500);

const video = p.video();
await p.close();
await video.saveAs(`${out}/responsive.webm`);
await video.delete();
await ctx.close();
await b.close();
console.log(`${out}/responsive.webm`);
