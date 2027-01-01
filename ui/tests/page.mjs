// Pictures of pages for checking by eye (demo in a browser): node ui/tests/page.mjs <folder> canvas app ...      needs the browser of hands.mjs
import { writeFileSync } from 'node:fs'; import { resolve, join } from 'node:path'; import { pathToFileURL } from 'node:url';
const [folder, ...pages] = process.argv.slice(2), sleep = ms => new Promise(r => setTimeout(r, ms)); const tab = await (await fetch('http://127.0.0.1:9333/json/new?' + encodeURIComponent(pathToFileURL(resolve('ui/index.html')).href), { method: 'PUT' })).json();
const ws = new WebSocket(tab.webSocketDebuggerUrl), wait = new Map(); let id = 0; await new Promise(r => ws.onopen = r); ws.onmessage = e => { const m = JSON.parse(e.data); wait.get(m.id)?.(m.result); }; const send = (method, params = {}) => new Promise(r => { wait.set(++id, r); ws.send(JSON.stringify({ id, method, params })); });
await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 800, deviceScaleFactor: 1, mobile: false }); await sleep(1200);
for (const p of pages) { await send('Runtime.evaluate', { expression: `document.querySelector('.g-nav [data-page=${p}]').click()` }); await sleep(900); writeFileSync(join(folder, `page-${p}.png`), Buffer.from((await send('Page.captureScreenshot')).data, 'base64')); }
await fetch('http://127.0.0.1:9333/json/close/' + tab.id); process.exit(0);
