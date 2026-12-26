// The behaviour behind every design: which look is chosen, what is tuned, what it costs, and how to go back.
// Designs only call these functions and redraw on App.on(...). They never keep their own copy of the state.
(() => {
  const listeners = new Set(), byId = Object.fromEntries(DATA.looks.map(l => [l.id, l]));
  const s = { selected: 'monolith', variant: { monolith: 'forest' }, tunes: {}, active: { id: 'mywindows', tunes: {} }, before: null, keepLeft: 0, history: [], measuring: 0, practice: /[?&]practice=1\b/.test(location.search) };
  let timer = 0;
  const say = why => listeners.forEach(f => f(why, s));
  const build = (id, variant, tunes) => {
    const l = byId[id], v = l.variants?.find(x => x.id === variant) ?? l.variants?.[0] ?? {}, t = { ...tunes };
    if (t.accent === 'auto') delete t.accent;
    const look = { ...l, ...v, id, name: l.name, line: l.line, variant: v.id, variantName: v.name, variants: l.variants, ...t };
    if (t.accent) look.on = '#14161a';
    return look;
  };
  const pull = (parts, k) => parts.reduce((a, p) => a + (p[k] || 0), 0);
  const partsOf = look => { const P = DATA.parts, own = look.id === 'mywindows' && look.bar === 'taskbar' && look.dock === 'none'; return [!(look.bar === 'taskbar' && look.dock === 'none') && P.seelen, !own && P.app, look.moving && P.wallpaper, P.windows].filter(Boolean); };
  const sum = parts => ({ memory: pull(parts, 'memory'), cpu: +pull(parts, 'cpu').toFixed(2), card: +pull(parts, 'card').toFixed(1) });
  const App = window.App = {
    /** tells every listener to redraw; used by native.js when Windows answers */
    emit: say,
    state: s, looks: DATA.looks,
    on(f) { listeners.add(f); return () => listeners.delete(f); },
    /** the look you are preparing (selected + variant + tuning), ready for Desk */
    look: (id = s.selected) => build(id, s.variant[id], id === s.selected ? s.tunes : {}),
    /** the look the PC has right now */
    active: () => build(s.active.id, s.active.variant, s.active.tunes),
    isActive() { const a = App.active(), l = App.look(); return a.id === l.id && a.variant === l.variant && a.wall === l.wall && DATA.tunes.every(t => a[t.key] === l[t.key]); },
    select(id) { if (s.selected === id) return; s.selected = id; s.tunes = {}; say('select'); },
    step(d) { const i = DATA.looks.findIndex(l => l.id === s.selected) + d; if (DATA.looks[i]) App.select(DATA.looks[i].id); },
    setVariant(v) { s.variant[s.selected] = v; delete s.tunes.accent; say('variant'); },
    tune(key, value) { s.tunes[key] = value; if (App.look(s.selected)[key] === build(s.selected, s.variant[s.selected], {})[key]) delete s.tunes[key]; say('tune'); },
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
      const now = App.active(), was = build('mywindows', null, {}), w = DATA.words, out = [];
      const word = (k, l) => k === 'accent' ? l.accent : (w[k]?.[l[k]] ?? String(l[k]));
      if (now.wall !== was.wall) out.push({ key: 'wall', name: 'Wallpaper', icon: 'image', from: w.wall[was.wall], to: w.wall[now.wall] });
      for (const t of DATA.tunes) if (now[t.key] !== was[t.key]) out.push({ key: t.key, name: t.name, icon: t.icon, from: word(t.key, was), to: word(t.key, now), color: t.key === 'accent' });
      return out;
    },
    putBack(key) { const was = build('mywindows', null, {}); s.history.unshift({ time: Desk.time(), title: 'Put back one change', state: s.active }); s.active = { ...s.active, tunes: { ...s.active.tunes, [key]: was[key] } }; if (key === 'accent') s.active.tunes.on = was.on; if (!App.changes().length) s.active = { id: 'mywindows', tunes: {} }; say('undo'); },
    putAllBack() { if (s.active.id !== 'mywindows' || App.changes().length) s.history.unshift({ time: Desk.time(), title: 'Everything put back', state: s.active }); clearInterval(timer); s.keepLeft = 0; s.before = null; s.active = { id: 'mywindows', tunes: {} }; say('undo'); },
    /** { parts, with, without, diff, verdict, line } for a look, compared with "My Windows" */
    cost(look = App.look()) {
      const parts = partsOf(look), a = sum(partsOf(build('mywindows', null, {}))), b = sum(parts), diff = { memory: b.memory - a.memory, cpu: +(b.cpu - a.cpu).toFixed(2), card: +(b.card - a.card).toFixed(1) };
      const share = Math.round(Math.abs(diff.memory) / DATA.pc.memoryGB / 10.24), same = !diff.memory && !diff.cpu && !diff.card;
      const verdict = same ? 'Same as today' : diff.memory < 0 ? 'Lighter than today' : diff.card < 0 ? 'Less work for the graphics card' : 'You will not notice it';
      const line = same ? 'The same as your own Windows.' : `${Math.abs(diff.memory)} MB ${diff.memory < 0 ? 'less' : 'more'} memory, ${share < 1 ? 'under 1' : 'about ' + share}% of your ${DATA.pc.memoryGB} GB.`;
      return { parts, with: b, without: a, diff, verdict, line };
    },
    /** plays a 4 second example measurement (the real one takes 30 to 60 seconds) */
    measure() { if (s.measuring) return; s.measuring = 1; say('measure'); const t = setInterval(() => { s.measuring += 1; if (s.measuring > 40) { clearInterval(t); s.measuring = 0; } say('measure'); }, 100); },
    signed: (n, unit = '') => (n > 0 ? '+' : n < 0 ? '−' : '±') + Math.abs(n) + unit
  };
})();
