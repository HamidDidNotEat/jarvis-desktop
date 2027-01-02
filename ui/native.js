// Connects the interface with the real app. Only active inside the app; in a browser the demo behaviour of app.js stays.
// The app decides and answers with its state; the page only asks and shows.
(() => {
  if (!window.chrome?.webview) return;
  // The app answers every request with one message, also when it refuses. So the page never waits for nothing.
  const send = m => chrome.webview.postMessage(m), S = App.state, chosen = () => ({ id: S.selected, variant: S.variant[S.selected] ?? null, tunes: { ...S.tunes } });

  // ---------- the log: what is done here and what goes wrong. Never what is typed ----------
  let second = 0, notes = 0; const note = (level, text) => { const now = Math.floor(performance.now() / 1000); if (now !== second) { second = now; notes = 0; } if (++notes <= 40) send({ cmd: 'log', level, text: String(text).slice(0, 2000) }); }, file = f => String(f ?? '').split('/').pop();
  addEventListener('error', e => note('X', e.message ? `${e.message} in ${file(e.filename)}:${e.lineno}:${e.colno}\n    ${(e.error?.stack ?? '').replace(/\n\s*/g, '\n    ')}` : `Not loaded: ${e.target?.tagName} ${e.target?.src || e.target?.href || ''}`), true);
  addEventListener('unhandledrejection', e => note('X', 'Nobody waited for this error: ' + (e.reason?.stack ?? e.reason)));
  for (const [k, level] of [['error', 'X'], ['warn', '!']]) { const was = console[k]; console[k] = (...a) => { note(level, a.map(x => x?.stack ?? x).join(' ')); was.apply(console, a); }; }
  addEventListener('click', e => { const t = e.target.closest?.('button,label,a,input,[data-part]') ?? e.target, d = Object.entries(t.dataset ?? {}).map(([k, v]) => k + (v ? '=' + v : '')).join(' '); note(' ', `${e.detail ? 'click' : 'key press'} on ${t.tagName.toLowerCase()} [${d || t.className}] "${(t.getAttribute('aria-label') || t.textContent || '').trim().replace(/\s+/g, ' ').slice(0, 50)}" at ${Math.round(e.clientX)},${Math.round(e.clientY)}`); }, true);
  addEventListener('keydown', e => { if (!e.repeat && (/^(Escape|Enter|Tab|Arrow|Page|Home|End|F\d)/.test(e.key) || e.ctrlKey && e.key.length === 1 && !e.altKey)) note(' ', `key ${e.ctrlKey ? 'Ctrl+' : ''}${e.key}`); }, true);
  try { new PerformanceObserver(l => { for (const e of l.getEntries()) if (e.duration > 150) note('!', `slow picture: ${Math.round(e.duration)} ms${e.scripts?.length ? ', because of ' + e.scripts.map(s => `${s.invoker} ${s.sourceFunctionName || ''} ${Math.round(s.duration)} ms`).join('; ') : ', drawing'}`); }).observe({ type: 'long-animation-frame', buffered: true }); } catch { /* an older WebView2 */ }
  let sized = 0; const size = () => note(' ', `size ${innerWidth}x${innerHeight}, scale ${devicePixelRatio}, screen ${screen.width}x${screen.height}, calm ${matchMedia('(prefers-reduced-motion: reduce)').matches}`); addEventListener('resize', () => { clearTimeout(sized); sized = setTimeout(size, 600); });
  const said = c => c ? `${c.id}${c.variant ? '/' + c.variant : ''}${Object.keys(c.tunes ?? {}).length ? ' ' + JSON.stringify(c.tunes) : ''}` : 'none';
  App.on(why => { if (why !== 'tick') note(' ', `${why}: chosen ${said(chosen())}, in use ${said(S.active)}${S.keepLeft ? `, keep question ${S.keepLeft} s` : ''}${S.changing ? ', changing' : ''}, page ${document.querySelector('.g-nav [aria-current]')?.dataset.page}`); });
  addEventListener('load', () => { size(); note(' ', `page ready after ${Math.round(performance.now())} ms`); });
  App.report = () => send({ cmd: 'report' });

  if (window.Host) Host.window = action => send({ cmd: 'window', action });
  App.apply = real => { if (!App.isActive()) send({ cmd: 'apply', look: chosen(), real: real === true }); };
  App.keep = () => { const l = App.active(); send({ cmd: 'keep', title: l.name + (l.variantName ? ', ' + l.variantName : '') }); };
  App.revert = () => send({ cmd: 'revert' });
  App.undoLast = () => { if (S.history.length) send({ cmd: 'undoLast' }); };
  App.putAllBack = () => send({ cmd: 'putAllBack' });
  App.putBack = key => { if (App.changes().length <= 1) return App.putAllBack(); send({ cmd: 'putBack', values: { [key]: App.original(key) } }); };
  App.measure = () => { if (!S.measuring) send({ cmd: 'measure' }); };
  App.canvas = () => send({ cmd: 'canvas' }); App.launcher = () => send({ cmd: 'launcher' }); App.snap = () => send({ cmd: 'snap' });
  App.plan = () => send({ cmd: 'plan', look: chosen() });
  App.saveLook = name => send({ cmd: 'saveLook', look: chosen(), name }); App.deleteLook = id => { if (S.selected === id) { S.selected = 'monolith'; S.tunes = {}; } send({ cmd: 'deleteLook', id }); };
  App.setReal = on => send({ cmd: 'real', on }); App.setSwitch = (name, on) => send({ cmd: 'switch', name, on }); App.setKey = (name, keys) => send({ cmd: 'key', name, keys }); App.sleepKeys = on => send({ cmd: 'sleepKeys', on });
  App.set = (name, value) => send({ cmd: 'set', name, value }); App.askApps = () => send({ cmd: 'apps' }); App.setApps = apps => send({ cmd: 'setApps', apps }); App.ownApps = () => send({ cmd: 'ownApps' });
  App.pick = () => send({ cmd: 'pick' }); App.removePicture = id => { if (S.tunes.wall === id) delete S.tunes.wall; send({ cmd: 'removePicture', id }); };
  App.openEngine = () => send({ cmd: 'engine' }); let looked = 0; addEventListener('focus', () => { if ((App.look().wall === 'engine' || !DATA.pc.engine) && Date.now() - looked > 4000) { looked = Date.now(); send({ cmd: 'engineLook' }); } });   // back from Wallpaper Engine, or from Steam: what does it show, is it there now?
  App.restorePoint = () => send({ cmd: 'restorePoint' }); App.openFolder = () => send({ cmd: 'folder' }); App.goodbye = () => send({ cmd: 'goodbye' });

  /** The measured numbers replace the ones that came with the app. */
  const ALONE = DATA.parts.app.memory;                                              // the background part without bar and dock
  const take = m => {
    const full = m.card ? m.card.clock / m.card.maxClock : 0;                    // a card at rest runs slowly: count its share of the full speed
    for (const [name, c] of Object.entries(m.parts)) if (DATA.parts[name]) Object.assign(DATA.parts[name], { memory: Math.round(c.memory), cpu: c.cpu, card: +((c.card ?? 0) * full).toFixed(1), from: 'measured just now' });
    // Bar and dock live inside the app. What the app needs more than on its own (measured before) belongs to them.
    const P = DATA.parts, now = App.active(), drawn = now.bar !== 'taskbar' || now.dock !== 'none';
    if (m.parts.app && drawn) { Object.assign(P.bars, { memory: Math.max(1, Math.round(m.parts.app.memory) - ALONE), cpu: m.parts.app.cpu, from: 'measured just now' }); Object.assign(P.app, { memory: ALONE, cpu: 0 }); }
    S.window = m.parts.window ? { memory: Math.round(m.parts.window.memory), cpu: m.parts.window.cpu } : null; S.whole = { memory: m.memoryInUseGB, card: m.card };
  };
  /** This PC as it really is: screens, memory, the user's own pictures and looks, the switches. */
  const learn = f => {
    Object.assign(DATA.pc, f.pc); Object.assign(S.own, f.own); S.app = f.app; S.mine = f.mine; S.changes = f.changes; S.refused = f.refused;
    for (const [id, w] of Object.entries(DATA.walls)) if (w.mine) delete DATA.walls[id]; if (!f.walls.some(w => w.id === 'engine')) Object.assign(DATA.engine, { accent: '#c9cdd2', src: 'lean.jpg' });   // not seen yet
    for (const w of f.walls) { const src = w.src && 'https://pictures.jarvis-desktop.example/' + w.src; if (w.id === 'own') Object.assign(DATA.own, w, { src: src || 'lean.jpg' }); else if (w.id === 'engine') Object.assign(DATA.engine, w, { src: src || 'lean.jpg' }); else DATA.walls[w.id] = { ...w, src, mine: true }; }
    if (!DATA.pc.terminal) Object.assign(DATA.tunes.find(t => t.key === 'titles'), { line: 'Windows Terminal is not installed here. Only it can hide its title bar.' });
    if (S.selected !== 'monolith' && !App.looks.some(l => l.id === S.selected)) { S.selected = 'monolith'; S.tunes = {}; }
  };
  let first = true;
  chrome.webview.addEventListener('message', ({ data }) => {
    Object.assign(S, data.state); if (data.facts) learn(data.facts); if (data.measured) take(data.measured); if (data.plan) S.plan = data.plan; if (data.apps) S.apps = data.apps;
    if (data.why === 'saved') { S.selected = data.facts.id; S.tunes = {}; } if (data.why === 'added') S.tunes.wall = data.facts.id;
    if (first && data.why === 'ready') { first = false; if (S.active.id !== 'mywindows') { S.selected = S.active.id; if (S.active.variant) S.variant[S.active.id] = S.active.variant; S.tunes = { ...S.active.tunes }; } }       // the window opens with the look that is in use
    App.emit(data.why);
  });
  send({ cmd: 'ready' });
})();
