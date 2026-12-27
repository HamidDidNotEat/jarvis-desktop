// Connects the interface with the real app. Only active inside the app; in a browser the demo behaviour of app.js stays.
// The app decides and answers with its state; the page only asks and shows.
(() => {
  if (!window.chrome?.webview) return;
  // The app answers every request with one message, also when it refuses. So the page never waits for nothing.
  const send = m => chrome.webview.postMessage(m), S = App.state, chosen = () => ({ id: S.selected, variant: S.variant[S.selected] ?? null, tunes: { ...S.tunes } });
  if (window.Host) Host.window = action => send({ cmd: 'window', action });
  App.apply = real => { if (!App.isActive()) send({ cmd: 'apply', look: chosen(), real: real === true }); };
  App.keep = () => { const l = App.active(); send({ cmd: 'keep', title: l.name + (l.variantName ? ', ' + l.variantName : '') }); };
  App.revert = () => send({ cmd: 'revert' });
  App.undoLast = () => { if (S.history.length) send({ cmd: 'undoLast' }); };
  App.putAllBack = () => send({ cmd: 'putAllBack' });
  App.putBack = key => { if (App.changes().length <= 1) return App.putAllBack(); send({ cmd: 'putBack', values: { [key]: App.original(key) } }); };
  App.measure = () => { if (!S.measuring) send({ cmd: 'measure' }); };
  App.canvas = () => send({ cmd: 'canvas' }); App.launcher = () => send({ cmd: 'launcher' });
  App.plan = () => send({ cmd: 'plan', look: chosen() });
  App.saveLook = name => send({ cmd: 'saveLook', look: chosen(), name }); App.deleteLook = id => { if (S.selected === id) { S.selected = 'monolith'; S.tunes = {}; } send({ cmd: 'deleteLook', id }); };
  App.setReal = on => send({ cmd: 'real', on }); App.setSwitch = (name, on) => send({ cmd: 'switch', name, on }); App.setKey = (name, keys) => send({ cmd: 'key', name, keys }); App.sleepKeys = on => send({ cmd: 'sleepKeys', on });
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
    Object.assign(S, data.state); if (data.facts) learn(data.facts); if (data.measured) take(data.measured); if (data.plan) S.plan = data.plan;
    if (data.why === 'saved') { S.selected = data.facts.id; S.tunes = {}; } if (data.why === 'added') S.tunes.wall = data.facts.id;
    if (first && data.why === 'ready') { first = false; if (S.active.id !== 'mywindows') { S.selected = S.active.id; if (S.active.variant) S.variant[S.active.id] = S.active.variant; S.tunes = { ...S.active.tunes }; } }       // the window opens with the look that is in use
    App.emit(data.why);
  });
  send({ cmd: 'ready' });
})();
