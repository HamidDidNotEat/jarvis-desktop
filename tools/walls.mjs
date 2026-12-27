// Paints the wallpapers of the app (tools\walls\paint.html) and saves them:  node tools\walls.mjs [name ...]
//   walls\<name>.jpg           2560 x 1440, what Windows shows
//   ui\shared\img\<name>.jpg   1400 x 788, for the previews in the window
// Needs the test browser on port 9333 (Edge or Chrome with --headless=new --remote-debugging-port=9333)
import { writeFileSync, mkdirSync } from 'node:fs'; import { fileURLToPath } from 'node:url';
const root = new URL('../', import.meta.url), base = 'http://127.0.0.1:9333', only = process.argv.slice(2);
const tab = await (await fetch(`${base}/json/new?${encodeURIComponent(new URL('tools/walls/paint.html', root).href)}`, { method: 'PUT' })).json(), ws = new WebSocket(tab.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
let id = 0; const wait = new Map(); ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) { wait.get(m.id)?.(m); wait.delete(m.id); } };
const js = async code => { const m = await new Promise(r => { wait.set(++id, r); ws.send(JSON.stringify({ id, method: 'Runtime.evaluate', params: { expression: code, returnByValue: true, awaitPromise: true } })); }), x = m.result?.exceptionDetails; if (x) throw new Error(x.exception?.description ?? x.text); return m.result.result.value; };
for (let i = 0; i < 50 && !(await js(`typeof names`) === 'object'); i++) await new Promise(r => setTimeout(r, 100));
mkdirSync(new URL('walls/', root), { recursive: true }); const file = 'const file=(c,q)=>new Promise(r=>c.toBlob(b=>{const f=new FileReader();f.onload=()=>r(f.result.split(",")[1]);f.readAsDataURL(b)},"image/jpeg",q));';
for (const name of only.length ? only : await js('names')) {
  const t = Date.now(), [big, small] = await js(`(async()=>{${file}const c=paint(${JSON.stringify(name)}),s=sheet(1400,788),g=s.getContext('2d');g.imageSmoothingQuality='high';g.drawImage(c,0,0,1400,788.6);return[await file(c,.9),await file(s,.86)]})()`);
  for (const [path, data] of [[`walls/${name}.jpg`, big], [`ui/shared/img/${name}.jpg`, small]]) writeFileSync(new URL(path, root), Buffer.from(data, 'base64'));
  console.log(`${name}: ${(big.length * .75 / 1048576).toFixed(1)} MB, ${Date.now() - t} ms`);
}
ws.close(); await fetch(`${base}/json/close/${tab.id}`); process.exit(0);
