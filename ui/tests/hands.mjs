// Uses the window like a person: real mouse and key events through a browser, not scripted function calls.
//   node tests/hands.mjs            needs the test browser on port 9333 (Edge or Chrome with --headless=new --remote-debugging-port=9333)
//   node tests/hands.mjs --clicks    only the clicks and keys;   --sizes: only the check of all sizes. one after the other, a second page in the same browser slows the first one down
//   node tests/hands.mjs out.png    also saves a picture when something is wrong
import { pathToFileURL, fileURLToPath } from 'node:url'; import { writeFileSync } from 'node:fs';
const page = pathToFileURL(fileURLToPath(new URL('../index.html', import.meta.url))).href, base = 'http://127.0.0.1:9333', sleep = ms => new Promise(r => setTimeout(r, ms));
const tab = await (await fetch(base + '/json/new?about:blank', { method: 'PUT' })).json(), ws = new WebSocket(tab.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
let id = 0, wrong = 0, right = 0; const wait = new Map(), errors = [];
ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) { wait.get(m.id)?.(m.result ?? m); wait.delete(m.id); } else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description ?? 'error'); };
const send = (method, params = {}) => new Promise(r => { wait.set(++id, r); ws.send(JSON.stringify({ id, method, params })); });
const js = async code => { const r = await send('Runtime.evaluate', { expression: code, returnByValue: true, awaitPromise: true }); if (r.exceptionDetails) errors.push('test: ' + (r.exceptionDetails.exception?.description ?? r.exceptionDetails.text)); return r.result?.value; };

// ---------- hands ----------
const mouse = (type, x, y, extra = {}) => send('Input.dispatchMouseEvent', { type, x, y, button: type === 'mouseMoved' && !extra.buttons ? 'none' : 'left', clickCount: 1, ...extra });
const clickAt = async (x, y) => { await mouse('mouseMoved', x, y); await mouse('mousePressed', x, y, { buttons: 1 }); await sleep(30); await mouse('mouseReleased', x, y); };
/** where a person would hit this element: its middle, as soon as nothing covers it (dx, dy: another point, 0 to 1) */
const spot = (css, dx = .5, dy = .5) => js(`(()=>{const e=document.querySelector(${JSON.stringify(css)});if(!e)return null;const r=e.getBoundingClientRect(),x=r.x+r.width*${dx},y=r.y+r.height*${dy},h=document.elementFromPoint(x,y);return h&&e.contains(h)?[x,y]:null})()`);
const click = async (css, dx, dy, rest = 60) => { let p; for (let i = 0; i < 25 && !(p = await spot(css, dx, dy)); i++) await sleep(80); if (!p) { console.log(`  not found or covered: ${css}`); wrong++; return; } await clickAt(...p); await sleep(rest); };
const CODE = { Enter: 13, Escape: 27, ArrowLeft: 37, ArrowUp: 38, ArrowRight: 39, ArrowDown: 40, Tab: 9, F8: 119, z: 90 };
const press = async (key, modifiers = 0) => { const e = { key, code: key.length === 1 ? 'Key' + key.toUpperCase() : key, windowsVirtualKeyCode: CODE[key], modifiers }; await send('Input.dispatchKeyEvent', { type: 'keyDown', ...e, ...(key === 'Enter' ? { text: '\r' } : {}) }); await send('Input.dispatchKeyEvent', { type: 'keyUp', ...e }); };
const type = async text => { for (const c of text) await send('Input.dispatchKeyEvent', { type: 'char', text: c }); };
const drag = async (x1, y1, x2, y2, ms) => { await mouse('mouseMoved', x1, y1); await mouse('mousePressed', x1, y1, { buttons: 1 }); for (let i = 1; i <= 12; i++) { await mouse('mouseMoved', x1 + (x2 - x1) * i / 12, y1 + (y2 - y1) * i / 12, { buttons: 1 }); await sleep(ms / 12); } await mouse('mouseReleased', x2, y2); };
const wheel = (x, y, deltaY) => mouse('mouseWheel', x, y, { deltaX: 0, deltaY, button: 'none' });

// ---------- eyes ----------
const expect = async (what, code, good) => { let v = await js(code); for (let i = 0; i < 40 && !good(v); i++) { await sleep(100); v = await js(code); } if (good(v)) right++; else { wrong++; console.log(`  WRONG ${what}: ${JSON.stringify(v)}`); } };
const step = text => console.log('  ' + text);
const AT = `(()=>{const m=document.querySelector('.m-map');return[m.dataset.at||'desk',document.querySelector('.g-nav [aria-current]').dataset.page,document.querySelector('.g-head h1').textContent]})()`;
const WORLD = `document.querySelector('.m-world').style.transform`, SELF = `document.activeElement.closest('[data-page],[data-do],[data-opt],[data-go]')?.outerHTML.slice(0,90)`;
const NAMES = { desk: 'Your desk', colors: 'Colors', bar: 'Bar', dock: 'Dock', windows: 'Windows', motion: 'Motion', wallpaper: 'Wallpaper' };
const camera = (part, how) => expect(`${how}: the camera, the list and the header are at "${NAMES[part]}"`, AT, v => v && v[0] === part && v[1] === part && v[2] === NAMES[part]);
const settled = async () => { let a = ''; for (let i = 0; i < 40; i++) { const b = await js(WORLD); if (a === b) return; a = b; await sleep(70); } };
const open = async (query = '', w = 1600, h = 1000) => {
  await send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile: false });
  await send('Page.navigate', { url: page + query }); await sleep(400); for (let i = 0; i < 50 && !(await js(`document.readyState==='complete'&&!!document.querySelector('.g-nav [aria-current]')`)); i++) await sleep(100); await js('document.fonts.ready.then(()=>1)'); await sleep(200);
};
await send('Page.enable'); await send('Runtime.enable'); await send('Page.bringToFront'); await send('Emulation.setFocusEmulationEnabled', { enabled: true });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{const f=window.requestAnimationFrame.bind(window);window.frames_=0;window.requestAnimationFrame=c=>{window.frames_++;return f(c)}}` });

const part = process.argv.includes('--sizes') ? 'sizes' : process.argv.includes('--clicks') ? 'clicks' : '';
if (part !== 'sizes') {
await open(); step('both ways to every part');
const THING = { colors: ['.m-screen:nth-child(2) .logo i:nth-child(3)'], bar: ['.m-screen:nth-child(2) .bar', .3, .5], dock: ['.m-screen:nth-child(2) .dock', .2, .5], windows: ['.m-screen:nth-child(2) .term', .5, .9], motion: ['.m-screen:nth-child(1) .model', .3, .5], wallpaper: ['.m-screen:nth-child(1)', .25, .85] };
for (const part of Object.keys(THING)) { await click(`[data-page=${part}]`); await camera(part, 'by name'); await expect(`the choices for "${part}" are there`, `(()=>{const p=document.querySelector('[data-panel=${part}]');return!p.inert&&getComputedStyle(p).visibility==='visible'})()`, v => v === true); }
const BACK = [() => press('Escape'), () => click('.m-whole'), async () => { const p = await spot('.m-map', .5, .5); await wheel(p[0], p[1], 240); }, () => click('[data-page=desk]')];
await click('[data-page=desk]'); let n = 0;
for (const [part, where] of Object.entries(THING)) for (const label of [false, true]) {
  await settled(); if (label) await click(`[data-go=${part}]`); else await click(...where); await camera(part, label ? 'by its label' : 'by the thing itself'); await settled();
  await BACK[n % 4](); await camera('desk', ['Esc', 'the button', 'the wheel', 'the name'][n % 4] + ' goes back'); n++;
}
await settled(); await click('[data-go=dock]'); await settled(); await click('.m-map', .03, .9); await camera('desk', 'a click on the empty ground'); await settled();
await click('[data-page=bar]', .5, .5, 70); await click('[data-page=dock]'); await camera('dock', 'a new target in the middle of a flight'); await settled();

step('by keyboard, without a flight');
await click('[data-page=desk]'); await settled(); await press('ArrowDown'); await camera('colors', 'arrow down'); const one = await js(WORLD); await sleep(250); await expect('the camera is simply there', WORLD, v => v === one);
await expect('the list keeps the focus', SELF, v => v?.includes('data-page="colors"')); await press('Escape'); await camera('desk', 'Esc'); await expect('the focus is on "Your desk"', SELF, v => v?.includes('data-page="desk"'));

step('drag, wheel');
await settled(); const m = await spot('.m-map', .5, .08), before = await js(WORLD); await drag(m[0], m[1], m[0] - 160, m[1] + 60, 120); await sleep(60); const free = await js(WORLD); await expect('the map glides on after a flick', WORLD, v => v !== free && v !== before); await settled(); await press('Escape'); await settled();
await expect('the whole desk is back', WORLD, v => v === before);
const q = await spot('.m-screen:nth-child(2) .logo', .5, .5), mid = `(()=>{const r=document.querySelector('.m-screen:nth-child(2) .logo').getBoundingClientRect();return[r.x+r.width/2,r.y+r.height/2,r.width]})()`, small = await js(mid); await wheel(q[0], q[1], -300); await sleep(100); await settled();
await expect('the wheel zooms toward the pointer', mid, v => v[2] > small[2] * 1.5 && Math.abs(v[0] - small[0]) < 3 && Math.abs(v[1] - small[1]) < 3); await press('Escape'); await settled();

step('change, search, another look');
await click('[data-page=bar]'); await camera('bar', 'by name'); await settled(); await click('[data-opt="bar:1"]'); await expect('"Full width" is chosen', `[App.look().bar,document.querySelector('[data-page=bar] small').textContent,document.querySelector('[data-opt="bar:1"] input').checked]`, v => v[0] === 'strip' && v[1] === 'Full width' && v[2]);
await click('.g-search input'); await type('rose'); await expect('the search finds one color', `document.querySelector('.g-found li b')?.textContent`, v => v === 'Rose'); await press('Enter'); await camera('colors', 'the search'); await expect('the found choice is marked and has the focus', `[!!document.querySelector('[data-opt="accent:5"].g-flash'),document.activeElement.dataset.i]`, v => v[0] && v[1] === '5');
await click('.g-search input'); await type('slightly'); await click('.g-found li'); await camera('windows', 'the search, by mouse'); await expect('one single choice is marked', `document.querySelectorAll('[data-opt="corners:1"] .g-flash').length`, v => v === 1);
await click('.g-search input'); await type('blue ci'); await press('Enter'); await expect('the search finds a color of a look', `[document.querySelector('.g-nav [aria-current]').dataset.page,document.activeElement.dataset.variant]`, v => v[0] === 'looks' && v[1] === 'city');
await click('[data-page=dock]'); await settled(); await click('.g-chip:has([data-look=workbench])'); await expect('a look from the header', `[App.state.selected,document.querySelector('.m-map').dataset.at,document.querySelector('.g-now-name').textContent]`, v => v[0] === 'workbench' && v[1] === 'dock' && v[2] === 'Workbench');
await sleep(500); await click('[data-opt="dock:0"]'); await expect('a change of this look', 'App.look().dock', v => v === 'float'); await click('.g-use [data-do=reset]'); await expect('"Reset changes"', 'App.look().dock', v => v === 'side');

step('use it, go back, keep it');
await click('.g-chip:has([data-look=monolith])'); await expect('Monolith again', 'App.state.selected', v => v === 'monolith'); await sleep(500);
await click('.g-use [data-do=use]'); await expect('the question counts down', '[App.state.active.id,App.state.keepLeft]', v => v[0] === 'monolith' && v[1] > 5); await expect('"Keep it" has the focus', SELF, v => v?.includes('data-do="keep"'));
await sleep(500); await press('Escape'); await expect('Esc goes back to my Windows', '[App.state.active.id,document.querySelector("#appwin").classList.contains("folded")]', v => v[0] === 'mywindows' && !v[1]);
await sleep(300); await click('.g-use [data-do=use]'); await expect('used a second time', SELF, v => v?.includes('data-do="keep"')); await sleep(500); await press('Enter'); await expect('Enter keeps it', '[App.state.active.id,App.state.keepLeft,App.state.history.length]', v => v[0] === 'monolith' && v[1] === 0 && v[2] === 1);
await expect('the window says so', `document.querySelector('.g-use').textContent`, v => v.includes('is in use now'));

step('put back');
await click('[data-page=back]'); const many = await js('App.changes().length'); await click('[data-back=dock]'); await expect('one thing is put back', '[App.changes().length,App.active().dock]', v => v[0] === many - 1 && v[1] === 'none'); await click('.g-head [data-do=undo]'); await expect('"Undo"', 'App.active().dock', v => v === 'float');
await click('[data-do=all]'); await expect('everything is put back', `[App.changes().length,document.querySelector('.g-row h2').textContent]`, v => v[0] === 0 && v[1] === 'Nothing to put back.');

step('nothing runs while nothing moves');
for (const p of ['looks', 'desk', 'wallpaper', 'motion', 'performance', 'back']) { await click(`[data-page=${p}]`); await sleep(p === 'motion' ? 2200 : 900); if (p === 'wallpaper') await sleep(9000); await js('window.frames_=0'); await sleep(600); await expect(`"${p}" rests`, `[window.frames_,document.getAnimations().filter(a=>a.playState==='running').length]`, v => v[0] === 0 && v[1] === 0); }

step('a slow Windows: every call takes effect half a second later');
await open(); await js(`for(const f of ['select','setVariant','tune','resetTunes','apply','keep','revert','undoLast','putBack','putAllBack']){const g=App[f];App[f]=(...a)=>{setTimeout(()=>g(...a),500)}}`);
await click('[data-page=bar]'); await settled(); await click('.g-chip:has([data-look=saturn])'); await expect('the look changes when Windows says so', `document.querySelector('.g-now-name').textContent`, v => v === 'Saturn'); await sleep(500); await click('[data-opt="bar:0"]'); await expect('a change', `document.querySelector('[data-page=bar] small').textContent`, v => v === 'Island');
await click('.g-use [data-do=use]'); await expect('the button waits', `document.querySelector('.g-use [data-do=use]')?.disabled`, v => v === true); await expect('then the question comes', SELF, v => v?.includes('data-do="keep"')); await sleep(500); await click('.g-keep [data-do=keep]'); await expect('and the window opens again', `[document.querySelector('#appwin').classList.contains('folded'),document.querySelector('.g-use').textContent.includes('is in use now')]`, v => !v[0] && v[1]);
await click('[data-page=back]'); await click('[data-do=all]'); await expect('put back', `document.querySelector('.g-row h2')?.textContent`, v => v === 'Nothing to put back.');

step('animated wallpaper: a click opens Wallpaper Engine, the arrow keys only choose, without it the way to Steam');
await open('?app=1'); await js(`window.opened=0;App.openEngine=()=>opened++`); await click('[data-page=wallpaper]'); await settled(); await click('[data-opt="wall:engine"] .m-pic'); await expect('one click: chosen, and opened once', `[App.look().wall,opened,document.querySelector('.m-engine').checkVisibility(),document.querySelector('[data-page=wallpaper] small').textContent]`, v => v[0] === 'engine' && v[1] === 1 && v[2] && v[3] === 'Animated');
await press('ArrowRight'); await press('ArrowLeft'); await expect('the arrow keys choose without opening', `[App.look().wall,opened]`, v => v[0] === 'engine' && v[1] === 1); await sleep(1600); await click('.m-engine'); await expect('the button opens it again', 'opened', v => v === 2); await click('[data-switch=moving]'); await expect('it can stand still', `[App.look().moving,App.moves(App.look())]`, v => v[0] === false && v[1] === false);
await open('?app=1'); await js(`DATA.pc.engine=false;DATA.pc.engineOwn=false;window.opened=0;App.openEngine=()=>opened++`); await click('[data-page=wallpaper]'); await settled(); await click('.m-add[data-engine]'); await expect('not installed: only the way to Steam', `[App.look().wall,opened,document.querySelector('.m-engine').checkVisibility(),document.querySelector('[data-switch=moving]').checkVisibility(),document.querySelector('[data-panel=wallpaper] .m-fact').textContent.includes('paid program on Steam')]`, v => v[0] === 'forest' && v[1] === 1 && !v[2] && !v[3] && v[4]);
step('this app: switches, a new hotkey, a look of my own, the question before the first real change');
await open('?app=1'); await click('[data-page=app]'); await click('[data-app=autostart]'); await expect('start with Windows is on', `[App.state.app.autostart,document.querySelector('[data-app=autostart]').getAttribute('aria-checked')]`, v => v[0] === true && v[1] === 'true');
await click('[data-key-for=launcher]'); await expect('it waits for keys', `document.querySelector('.g-press')?.textContent`, v => !!v); await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'k', code: 'KeyK', windowsVirtualKeyCode: 75, modifiers: 3 }); await expect('the new hotkey', `App.state.app.launcherKey+'|'+[...document.querySelectorAll('[data-row=key-launcher] kbd')].map(k=>k.textContent).join()`, v => v === 'Ctrl+Alt+K|Ctrl,Alt,K');
await click('[data-key-for=canvas]'); await press('Escape'); await expect('Esc keeps the old keys', `[App.state.app.canvasKey,document.querySelector('.g-press')]`, v => v[0] === 'Ctrl+Alt+J' && v[1] === null);
await click('[data-page=wallpaper]'); await settled(); await click('[data-opt="wall:city"] .m-pic'); await expect('a picture brings its colors', `[App.look().wall,App.look().accent,getComputedStyle(document.querySelector('#appwin')).getPropertyValue('--accent').trim()]`, v => v[0] === 'city' && v[1] === '#a0baf4'); await click('[data-page=colors]'); await settled(); await click('[data-switch=glass]'); await click('[data-page=bar]'); await settled(); await click('[data-page-to=screens]'); await expect('from the bar to its screens', `document.querySelector('.g-nav [aria-current]').dataset.page`, v => v === 'screens'); await click('[data-page=looks]'); await click('.g-hero [data-do=save]'); await expect('it asks for a name', `document.activeElement.matches('.g-box input')`, v => v === true); await type('Evening'); await press('Enter');
await expect('my own look is there and chosen', `[App.look().name,App.look().glass,App.look().wall,document.querySelector('.g-hero h2').textContent,document.querySelectorAll('.g-set-l .g-chip').length]`, v => v[0] === 'Evening' && v[1] === false && v[2] === 'city' && v[3] === 'Evening' && v[4] === 6); await click('.g-hero [data-do=drop]'); await click('.g-ask [data-ask="1"]'); await expect('deleted again', `App.looks.some(l=>l.name==='Evening')`, v => v === false);
await js(`App.plan=()=>setTimeout(()=>{App.state.plan=[{label:'Accent color',was:'a',now:'b<i>'}];App.emit('plan')},80);window.used=[];App.apply=r=>used.push(r===true)`); await click('.g-hero [data-do=use]'); await expect('the question with the list', `[document.querySelector('.g-ask').classList.contains('open'),document.querySelector('.g-plan li b')?.textContent,document.querySelector('.g-plan i')]`, v => v[0] && v[1] === 'Accent color' && v[2] === null); await press('Escape'); await expect('Esc: nothing happens', `[used.length,document.querySelector('.g-ask').classList.contains('open')]`, v => v[0] === 0 && !v[1]);
await click('.g-hero [data-do=use]'); await click('.g-ask .g-main'); await expect('yes: for real', `used.join()`, v => v === 'true');
}
if (part !== 'clicks') {
step('every label, in all looks with all bars and docks, in four sizes');
const LABELS = `(()=>{const out=[],m=document.querySelector('.m-map'),box=e=>{const a=e.getBoundingClientRect(),b=m.getBoundingClientRect();return{x:a.x-b.x,y:a.y-b.y,r:a.right-b.x,b:a.bottom-b.y,n:e.textContent.slice(0,18)}},S={w:m.clientWidth,h:m.clientHeight};
 const looks=DATA.looks.flatMap(l=>(l.variants??[{}]).map(v=>[l.id,v.id])),bars=DATA.tunes.find(t=>t.key==='bar').options,docks=DATA.tunes.find(t=>t.key==='dock').options;let count=0;
 for(const[id,v]of looks){App.select(id);if(v)App.setVariant(v);App.resetTunes();for(const c of[0,4])for(const[bar]of bars)for(const[dock]of docks){App.tune('corners',c);App.tune('bar',bar);App.tune('dock',dock);count++;
  const T=[...m.querySelectorAll('.m-label > span,.m-place > span,.m-hint')].map(box),L=[...m.querySelectorAll('.m-wires .wire')].map(p=>{const[,x,y0,y1,x1]=p.getAttribute('d').match(/M([-\\d.]+) ([-\\d.]+)V([-\\d.]+)(?:H([-\\d.]+))?/).map(Number);return{x:Math.min(x,x1||x),r:Math.max(x,x1||x),y:Math.min(y0,y1),b:Math.max(y0,y1),n:p.parentNode.dataset.p}});
  const name=[id,v,bar,dock].join(' '),hit=(a,b,g)=>a.x-g<b.r&&b.x-g<a.r&&a.y-g<b.b&&b.y-g<a.b;
  if([...m.querySelectorAll('.m-label')].some(l=>l.classList.contains('away')))out.push(name+': a label is missing');
  T.forEach((t,i)=>{if(t.x<6||t.y<6||t.r>S.w-6||t.b>S.h-6)out.push(name+': cut: '+t.n);T.slice(i+1).forEach(u=>{if(hit(t,u,2))out.push(name+': '+t.n+' touches '+u.n)});L.forEach(l=>{if(hit(t,l,2))out.push(name+': the line of '+l.n+' crosses '+t.n)})});
 }}return{count,out}})()`;
// The choices beside a part: inside the stage, not cut, with a line that starts at their edge
const PANELS = `(()=>{const out=[],m=document.querySelector('.m-map'),b=m.getBoundingClientRect();let count=0;const looks=DATA.looks.flatMap(l=>(l.variants??[{}]).map(v=>[l.id,v.id]));
 for(const part of Stage.PARTS){document.querySelector('[data-page='+part+']').click();for(const[id,v]of looks){App.select(id);if(v)App.setVariant(v);App.resetTunes();for(const key of DATA.tunes.filter(t=>t.part===part&&t.options&&t.key!=='accent').map(t=>t.key).concat('',part==='wallpaper'?['wall']:[]))for(const[value]of key==='wall'?[['engine'],['forest']]:key?DATA.tunes.find(t=>t.key===key).options:[['']]){if(key)App.tune(key,value);count++;
  const p=m.querySelector('[data-panel='+part+']'),r=p.getBoundingClientRect(),x=r.x-b.x,y=r.y-b.y,name=[part,id,v,value].join(' '),w=m.querySelector('.m-whole').getBoundingClientRect(),[,lx,ly,ey,ex]=m.querySelector('.m-wires [data-p='+part+'] .wire').getAttribute('d').match(/M([-\\d.]+) ([-\\d.]+)V([-\\d.]+)(?:H([-\\d.]+))?/).map(Number);
  if(x<8||y<8||x+r.width>m.clientWidth-8||y+r.height>m.clientHeight-8)out.push(name+': outside '+[x,y,r.width,r.height].map(Math.round));if(p.scrollHeight>p.clientHeight+1)out.push(name+': too high by '+(p.scrollHeight-p.clientHeight));
  if(w.x<r.right&&r.x<w.right&&w.y<r.bottom&&r.y<w.bottom)out.push(name+': "Whole desk" is on the choices');if(lx<x-2||lx>x+r.width+2||ly<y-2||ly>y+r.height+2)out.push(name+': the line starts beside the choices');const tx=ex||lx;if(tx<2||tx>m.clientWidth-2||ey<2||ey>m.clientHeight-2)out.push(name+': the line leaves the stage');if(tx>x+3&&tx<x+r.width-3&&ey>y+3&&ey<y+r.height-3)out.push(name+': the thing is behind its choices');
 }}}return{count,out}})()`;
for (const [w, h] of [[960, 640], [1180, 780], [1600, 900], [2560, 1440]]) {
  await open('?app=1', w, h); await click('[data-page=desk]'); await settled(); await press('F8');
  for (const [what, code] of [['labels', LABELS], ['choices', PANELS]]) { if (what === 'labels') await js(`document.querySelector('[data-page=desk]').click()`); const r = await js(code); if (r && !r.out.length) { right++; console.log(`    ${w} x ${h}: ${what} fine in ${r.count} combinations`); } else { wrong++; console.log(`    WRONG ${w} x ${h}: ${what}, ${r?.out.length} of ${r?.count}:\n      ${r?.out.slice(0, 12).join('\n      ')}`); } }
  await expect('no text is cut', `[...document.querySelectorAll('.g-head-text p,.g-now-name,.g-nav button,.g-use p,.g-use h2')].filter(e=>e.offsetParent&&e.scrollWidth>e.clientWidth+1).map(e=>e.textContent)`, v => v?.length === 0);
}
}
if (part !== 'sizes') {
step('practice mode, window buttons');
await open('?app=1&practice=1', 1180, 780); await expect('the window says that this is practice', `document.querySelector('.g-practice').checkVisibility()`, v => v === true); await js(`window.done=[];Host.window=a=>done.push(a)`); for (const b of ['minimize', 'maximize', 'close']) await click(`[data-win=${b}]`); await expect('the three buttons reach Windows', 'done.join()', v => v === 'minimize,maximize,close');
}
await expect('no page errors', JSON.stringify(errors.slice(0, 2)), v => !errors.length);

console.log(wrong ? `${wrong} wrong, ${right} right` : `all fine: ${right} checks`); const picture = process.argv.slice(2).find(a => !a.startsWith('--')); if (wrong && picture) writeFileSync(picture, Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
ws.close(); await fetch(base + '/json/close/' + tab.id).catch(() => 0); process.exit(wrong ? 1 : 0);
