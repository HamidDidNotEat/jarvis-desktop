// Connects the interface with the real app. Only active inside the app; in a browser the demo behaviour of app.js stays.
// The app decides and answers with its state; the page only asks and shows.
(() => {
  if (!window.chrome?.webview) return;
  // The app answers every request with one message, also when it refuses. So the page never waits for nothing.
  const send = m => chrome.webview.postMessage(m), S = App.state;
  if (window.Host) Host.window = action => send({ cmd: 'window', action });
  App.apply = () => { if (!App.isActive()) send({ cmd: 'apply', look: { id: S.selected, variant: S.variant[S.selected] ?? null, tunes: { ...S.tunes } } }); };
  App.keep = () => { const l = App.active(); send({ cmd: 'keep', title: l.name + (l.variantName ? ', ' + l.variantName : '') }); };
  App.revert = () => send({ cmd: 'revert' });
  App.undoLast = () => { if (S.history.length) send({ cmd: 'undoLast' }); };
  App.putAllBack = () => send({ cmd: 'putAllBack' });
  App.putBack = key => {
    if (App.changes().length <= 1) return App.putAllBack();
    const was = DATA.looks.find(l => l.id === 'mywindows'), values = { [key]: was[key] }; if (key === 'accent') values.on = was.on; send({ cmd: 'putBack', values });
  };
  App.measure = () => { if (!S.measuring) send({ cmd: 'measure' }); };
  App.canvas = () => send({ cmd: 'canvas' });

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
  chrome.webview.addEventListener('message', ({ data }) => { Object.assign(S, data.state); if (data.measured) take(data.measured); App.emit(data.why); });
  send({ cmd: 'ready' });
})();
