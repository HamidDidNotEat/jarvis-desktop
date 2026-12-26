// Uses a design like a person: real mouse and key events through the browser, not scripted function calls.
//   node tools/hands.mjs stage|glass|map      (needs the test browser on port 9333)
import { pathToFileURL } from 'node:url'; import { resolve } from 'node:path';
const name = process.argv[2], base = 'http://127.0.0.1:9333', sleep = ms => new Promise(r => setTimeout(r, ms));
const tab = await (await fetch(base + '/json/new?about:blank', { method: 'PUT' })).json(), ws = new WebSocket(tab.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
let id = 0, wrong = 0; const wait = new Map(), errors = [];
ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) wait.get(m.id)?.(m.result ?? m); else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description ?? 'error'); };
const send = (method, params = {}) => new Promise(r => { wait.set(++id, r); ws.send(JSON.stringify({ id, method, params })); });
const js = async code => (await send('Runtime.evaluate', { expression: code, returnByValue: true, awaitPromise: true })).result?.value;
const mouse = (type, x, y, extra = {}) => send('Input.dispatchMouseEvent', { type, x, y, button: type === 'mouseMoved' && !extra.buttons ? 'none' : 'left', clickCount: 1, ...extra });
const clickAt = async (x, y) => { await mouse('mouseMoved', x, y); await mouse('mousePressed', x, y, { buttons: 1 }); await sleep(40); await mouse('mouseReleased', x, y); };
/** clicks what a person would see: the visible button or label with this text */
const click = async text => {
  const p = await js(`(()=>{const t=${JSON.stringify(text)};const all=[...document.querySelectorAll('button,[role=button],[role=radio],[data-go],a,label')].filter(e=>{const r=e.getBoundingClientRect(),s=getComputedStyle(e);return r.width>4&&s.visibility!=='hidden'&&[e.innerText,e.getAttribute('aria-label')].some(n=>n&&(n.trim().startsWith(t)||n.trim().split('\\n').some(l=>l.trim()===t)))});for(const e of all){const r=e.getBoundingClientRect(),x=r.x+r.width/2,y=r.y+Math.min(r.height/2,16),h=document.elementFromPoint(x,y);if(h&&(e.contains(h)||h.contains(e)))return[x,y]}return null})()`);
  if (!p) { console.log(`  not found or covered: "${text}"`); wrong++; return; } await clickAt(...p); await sleep(250);
};
const keys = { Enter: 13, Escape: 27, ArrowLeft: 37, ArrowRight: 39, Tab: 9 };
const press = async k => { const e = { key: k, code: k, windowsVirtualKeyCode: keys[k] }; await send('Input.dispatchKeyEvent', { type: 'keyDown', ...e, ...(k === 'Enter' ? { text: '\r' } : {}) }); await send('Input.dispatchKeyEvent', { type: 'keyUp', ...e }); };
const drag = async (x1, y1, x2, y2, ms) => { await mouse('mouseMoved', x1, y1); await mouse('mousePressed', x1, y1, { buttons: 1 }); for (let i = 1; i <= 12; i++) { await mouse('mouseMoved', x1 + (x2 - x1) * i / 12, y1 + (y2 - y1) * i / 12, { buttons: 1 }); await sleep(ms / 12); } await mouse('mouseReleased', x2, y2); };
const expect = async (what, code, good) => { let v = await js(code); for (let i = 0; i < 40 && !good(v); i++) { await sleep(150); v = await js(code); } const ok = good(v); if (!ok) wrong++; console.log(`  ${ok ? 'ok   ' : 'WRONG'} ${what}${ok ? '' : ': ' + JSON.stringify(v)}`); };
const S = 'App.state.selected', A = 'App.state.active.id', K = 'App.state.keepLeft', F = 'document.activeElement.innerText.trim()';
await send('Page.enable'); await send('Runtime.enable'); await send('Emulation.setDeviceMetricsOverride', { width: 1600, height: 1000, deviceScaleFactor: 1, mobile: false }); await send('Page.bringToFront'); await send('Emulation.setFocusEmulationEnabled', { enabled: true });
await send('Page.navigate', { url: pathToFileURL(resolve(name + '/index.html')).href }); await sleep(1500); console.log(name);
if (name === 'stage') {
  await drag(900, 400, 420, 400, 160); await sleep(1300); await expect('a flick to the left brings another look', S, v => v !== 'monolith');
  await press('ArrowLeft'); await sleep(400); await press('ArrowLeft'); await sleep(400); await expect('left key goes back through the looks', S, v => ['monolith', 'lean', 'saturn'].includes(v));
  await js(`App.select('monolith')`); await sleep(900); await click('Bar'); await sleep(500); await click('Full width'); await sleep(400); await expect('bar changed by click', 'App.look().bar', v => v === 'strip'); await press('Escape'); await sleep(400);
} else if (name === 'glass') {
  await click('Blue city'); await sleep(900); await expect('variant changed by click', 'App.look().variant', v => v === 'city');
  await click('Dock'); await sleep(900); await js(`window.hit=[];for(const t of ['pointerdown','mousedown','click'])addEventListener(t,e=>hit.push(t+' '+e.target.tagName+'.'+e.target.className+' '+(e.target.innerText||'').slice(0,20)),true)`); await click('Left side'); await sleep(400); if (await js('App.look().dock') !== 'side') console.log('  what got the click:', await js('JSON.stringify(hit)')); await expect('dock changed by click', 'App.look().dock', v => v === 'side');
} else {
  await click('Bar'); await sleep(900); await click('Full width'); await sleep(500); await expect('camera at the bar, bar changed by click', 'App.look().bar', v => v === 'strip'); await press('Escape'); await sleep(700);
  await click('Dock'); await sleep(900); await click('Left side'); await sleep(500); await expect('dock changed by click', 'App.look().dock', v => v === 'side'); await press('Escape'); await sleep(700);
  await mouse('mouseWheel', 1100, 500, { deltaX: 0, deltaY: -400, button: 'none' }); await sleep(700); await drag(1100, 760, 900, 700, 200); await sleep(700); await press('Escape'); await sleep(700);
}
await click('Use this look'); await expect('the look is in use and the question counts down', `[${A},${K}]`, v => v[0] === 'monolith' && v[1] > 5); await expect('"Keep it" has the focus', F, v => v.startsWith('Keep it'));
await sleep(600); await press('Escape'); await expect('Esc goes back to my Windows', A, v => v === 'mywindows');
await sleep(900); await click('Use this look'); await expect('used a second time', F, v => v.startsWith('Keep it')); await sleep(600); await press('Enter'); await expect('Enter keeps it', `[${A},${K},App.state.history.length]`, v => v[0] === 'monolith' && v[1] === 0 && v[2] === 1);
await expect('no page errors', JSON.stringify(errors.slice(0, 2)), v => !errors.length);
console.log(wrong ? `  ${wrong} wrong` : '  all fine'); if (wrong && process.argv[3]) { const { writeFileSync } = await import('node:fs'); writeFileSync(process.argv[3], Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64')); } ws.close(); await fetch(base + '/json/close/' + tab.id).catch(() => 0); process.exit(wrong ? 1 : 0);
