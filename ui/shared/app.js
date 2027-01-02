// The behaviour behind every design: which look is chosen, what is tuned, what it costs, and how to go back.
// Designs only call these functions and redraw on App.on(...). They never keep their own copy of the state.
(() => {
  const listeners = new Set(), OWN = ['accent', 'dark', 'glass', 'motion', 'wall'];   // these can go back to "as in my own Windows"
  const s = { selected: 'monolith', variant: { monolith: 'forest' }, tunes: {}, active: { id: 'mywindows', tunes: {} }, before: null, keepLeft: 0, history: [], measuring: 0, mine: [], practice: /[?&]practice=1\b/.test(location.search),
    app: { real: false, autostart: false, icon: false, endless: true, beside: true, together: true, dots: false, icons: false, range: 50, barShow: 'room', dockShow: 'room', barOn: 'all', dockOn: 'main', openKey: 'Ctrl+Alt+F11', homeKey: 'Ctrl+Alt+F9', snapKey: 'Ctrl+Alt+PrintScreen', canvasKey: 'Ctrl+Alt+J', launcherKey: 'Alt+Space', flyKeys: 'Ctrl+Alt+Win', reportKey: 'Ctrl+Alt+F10', taken: [], version: '1.0.0', folder: '' }, changes: [], refused: [], own: { accent: '#4cc2ff', dark: true, glass: true, motion: 'soft' } };
  let timer = 0;
  const say = why => listeners.forEach(f => f(why, s)), base = id => DATA.looks.find(l => l.id === id);
  const wallOf = id => id === 'own' ? DATA.own : id === 'engine' ? DATA.engine : DATA.walls[id] ?? DATA.own;
  const color = (l, id, keep) => { const w = wallOf(id); return { ...l, wall: id, tint: w.tint, ground: w.ground, veil: w.veil, ...(keep ? {} : { accent: w.accent, on: w.on }) }; };
  const build = (id, variant, tunes = {}) => {
    const mine = s.mine.find(m => m.id === id); let l;
    if (mine) l = { ...build(mine.state.id, mine.state.variant, mine.state.tunes), id, name: mine.name, line: 'A look you have saved.', mine: true, variant: undefined, variantName: undefined, variants: undefined };
    else {
      const b = base(id) ?? base('mywindows'), v = b.variants?.find(x => x.id === variant) ?? b.variants?.[0] ?? {};
      l = { ...b, ...v, id: b.id, name: b.name, line: b.line, variant: v.id, variantName: v.name, variants: b.variants, autoAccent: true }; l = color(l, l.wall);
      if (b.id === 'mywindows') l = { ...l, ...s.own, on: '#14161a', ownAccent: true, autoAccent: false };
    }
    // the picture first: its colors count until an accent color is chosen
    if (tunes.wall) l = color(l, tunes.wall, (l.ownAccent || !l.autoAccent) && !('accent' in tunes));
    for (const [k, v] of Object.entries(tunes)) {
      if (k === 'accent') { if (v === 'own') l = { ...l, accent: s.own.accent, on: '#14161a', ownAccent: true, autoAccent: false }; else if (v !== 'auto') l = { ...l, accent: v, on: '#14161a', ownAccent: false, autoAccent: false }; }
      else if (k !== 'wall' && k !== 'on') l[k] = v === 'own' ? s.own[k] : v;
    }
    return l;
  };
  const pull = (parts, k) => parts.reduce((a, p) => a + (p[k] || 0), 0);
  const canMove = l => DATA.pc.engine && (l.wall === 'engine' || l.wall === 'own' && DATA.pc.engineOwn), moves = l => canMove(l) && l.moving;   // all other pictures stand still, and Wallpaper Engine stops for them
  const partsOf = look => { const P = DATA.parts, own = look.id === 'mywindows' && look.bar === 'taskbar' && look.dock === 'none'; return [!(look.bar === 'taskbar' && look.dock === 'none') && P.bars, !own && P.app, moves(look) && P.wallpaper, P.windows].filter(Boolean); };
  const sum = parts => ({ memory: pull(parts, 'memory'), cpu: +pull(parts, 'cpu').toFixed(2), card: +pull(parts, 'card').toFixed(1) });
  const word = (k, l) => k === 'accent' ? l.accent : k === 'wall' ? wallOf(l.wall).name : (DATA.words[k]?.[l[k]] ?? String(l[k]));
  /** only what this PC has: no Wallpaper Engine, no switch for it */
  const fits = t => t.key === 'moving' ? DATA.pc.engine : true;
  const App = window.App = {
    /** tells every listener to redraw; used by native.js when Windows answers */
    emit: say, wallOf, word, moves, canMove,
    state: s, get looks() { return [...DATA.looks.filter(l => l.id !== 'mywindows'), ...s.mine.map(m => build(m.id)), base('mywindows')]; }, get tunes() { return DATA.tunes.filter(fits); },
    on(f) { listeners.add(f); return () => listeners.delete(f); },
    /** the look you are preparing (selected + variant + tuning), ready for Desk */
    look: (id = s.selected) => build(id, s.variant[id], id === s.selected ? s.tunes : {}),
    /** the user's own Windows, before this app */
    own: () => build('mywindows', null, {}),
    /** the look the PC has right now */
    active: () => build(s.active.id, s.active.variant, s.active.tunes),
    isActive() { const a = App.active(), l = App.look(); return a.id === l.id && a.variant === l.variant && App.tunes.every(t => a[t.key] === l[t.key]); },
    select(id) { if (s.selected === id) return; s.selected = id; s.tunes = {}; say('select'); },
    step(d) { const all = App.looks, i = all.findIndex(l => l.id === s.selected) + d; if (all[i]) App.select(all[i].id); },
    setVariant(v) { s.variant[s.selected] = v; delete s.tunes.accent; delete s.tunes.wall; say('variant'); },
    tune(key, value) { if (key === 'wall') { const b = base(s.selected), v = b?.variants?.find(x => x.wall === value); if (v) return App.setVariant(v.id); if (s.tunes.accent === 'auto') delete s.tunes.accent; } s.tunes[key] = value; if (App.look()[key] === build(s.selected, s.variant[s.selected], {})[key]) delete s.tunes[key]; say(key === 'wall' ? 'variant' : 'tune'); },
    resetTunes() { s.tunes = {}; say('tune'); },
    /** Changes the PC. A box must ask "Keep this look?" while keepLeft runs from 15 to 0. At 0 everything goes back by itself. */
    apply() {
      if (App.isActive()) return;
      if (!s.before) s.before = s.active;
      s.active = { id: s.selected, variant: s.variant[s.selected], tunes: { ...s.tunes } }; s.keepLeft = 15; say('apply');
      clearInterval(timer); timer = setInterval(() => { s.keepLeft--; if (s.keepLeft <= 0) App.revert(); else say('tick'); }, 1000);
    },
    keep() { clearInterval(timer); s.keepLeft = 0; const l = App.active(); s.history.unshift({ time: Desk.time(), title: l.name + (l.variantName ? ', ' + l.variantName : ''), state: s.before }); s.before = null; say('keep'); },
    revert() { clearInterval(timer); s.keepLeft = 0; if (s.before) s.active = s.before; s.before = null; say('revert'); },
    undoLast() { const h = s.history.shift(); if (h) { s.active = h.state; say('undo'); } },
    /** everything that differs from "My Windows" now: [{key, name, icon, from, to}] */
    changes() {
      const now = App.active(), was = build('mywindows', null, {}), out = [];
      for (const t of App.tunes) if (now[t.key] !== was[t.key] && !(t.key === 'moving' && !canMove(now))) out.push({ key: t.key, name: t.key === 'wall' ? 'Wallpaper' : t.name, icon: t.icon, from: word(t.key, was), to: word(t.key, now), color: t.key === 'accent' });
      return out.sort((a, b) => (b.key === 'wall') - (a.key === 'wall'));
    },
    /** the value that brings one thing back to how it is in the user's own Windows */
    original: key => OWN.includes(key) ? 'own' : build('mywindows', null, {})[key],
    putBack(key) { s.history.unshift({ time: Desk.time(), title: 'Put back one change', state: s.active }); s.active = { ...s.active, tunes: { ...s.active.tunes, [key]: App.original(key) } }; if (!App.changes().length) s.active = { id: 'mywindows', tunes: {} }; say('undo'); },
    putAllBack() { if (s.active.id !== 'mywindows' || App.changes().length) s.history.unshift({ time: Desk.time(), title: 'Everything put back', state: s.active }); clearInterval(timer); s.keepLeft = 0; s.before = null; s.active = { id: 'mywindows', tunes: {} }; say('undo'); },
    /** the demo keeps saved looks only while the page is open */
    saveLook(name) { const mine = s.mine.find(m => m.id === s.selected), state = mine ? { ...mine.state, tunes: { ...mine.state.tunes, ...s.tunes } } : { id: s.selected, variant: s.variant[s.selected] ?? null, tunes: { ...s.tunes } }, id = 'look-' + Math.random().toString(16).slice(2, 10); s.mine = [...s.mine, { id, name, state }]; s.selected = id; s.tunes = {}; say('saved'); },
    deleteLook(id) { const gone = s.mine.find(m => m.id === id); if (!gone) return; if (s.active.id === id) s.active = { ...gone.state, tunes: { ...gone.state.tunes, ...s.active.tunes } }; s.mine = s.mine.filter(m => m.id !== id); if (s.selected === id) { s.selected = 'monolith'; s.tunes = {}; } say('facts'); },
    setSwitch(name, on) { s.app[name] = on; say('facts'); }, set(name, value) { s.app[name] = value; say('facts'); },
    /** the apps in the dock: { mine: [{ name, target, icon }], all: [... about], own, making }. The demo has a few made-up ones */
    askApps() { const all = ['Files', 'Browser', 'Maker', 'Shapes', 'Chat', 'Games', 'Notes', 'Calculator', 'Camera', 'Clock', 'Music', 'Paint', 'Photos', 'Terminal', 'Weather'].map(name => ({ name, target: name.toLowerCase(), about: 'App', icon: '' })); s.apps ??= { mine: all.slice(0, 4), all, own: false, making: false }; say('apps'); },
    setApps(targets) { const a = s.apps; s.apps = { ...a, own: true, mine: targets.map(t => a.all.find(x => x.target === t) ?? a.mine.find(x => x.target === t)) }; say('apps'); }, ownApps() { s.apps = null; App.askApps(); }, setReal(on) { s.app.real = on; s.practice = !on; say('facts'); }, setKey(name, keys) { s.app[name + 'Key'] = keys; if (name === 'fly') s.app.flyKeys = keys; say('facts'); },
    /** { parts, with, without, diff, verdict, line } for a look, compared with "My Windows" */
    cost(look = App.look()) {
      const parts = partsOf(look), a = sum(partsOf(build('mywindows', null, {}))), b = sum(parts), diff = { memory: b.memory - a.memory, cpu: +(b.cpu - a.cpu).toFixed(2), card: +(b.card - a.card).toFixed(1) };
      const share = Math.round(Math.abs(diff.memory) / DATA.pc.memoryGB / 10.24), same = !diff.memory && !diff.cpu && !diff.card;
      const verdict = same ? 'Same as today' : diff.memory < 0 ? 'Lighter than today' : diff.card < 0 ? 'Less work for the graphics card' : 'You will not notice it';
      const line = same ? 'The same as your own Windows.' : `${Math.abs(diff.memory)} MB ${diff.memory < 0 ? 'less' : 'more'} memory, ${share < 1 ? 'under 1' : 'about ' + share}% of your ${DATA.pc.memoryGB} GB.`;
      return { parts, with: b, without: a, diff, verdict, line };
    },
    /** plays a 4 second example measurement (the real one takes 10 seconds) */
    measure() { if (s.measuring) return; s.measuring = 1; say('measure'); const t = setInterval(() => { s.measuring += 1; if (s.measuring > 40) { clearInterval(t); s.measuring = 0; } say('measure'); }, 100); },
    signed: (n, unit = '') => (n > 0 ? '+' : n < 0 ? '−' : '±') + Math.abs(n) + unit
  };
})();
