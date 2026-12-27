// The window: a list of names on the left, one page on the right. "Your desk" and its parts share one map (stage.js) that is never rebuilt.
// The window is made of the look you are preparing: its picture becomes the glass, its accent the color of everything that is on.
// Nothing here writes to App.state or trusts that a call works at once: a click only asks, App.on(...) draws.
(() => {
  'use strict';
  const W = 1180, H = 780, win = Host.app ? document.body.appendChild(Object.assign(document.createElement('main'), { id: 'appwin', className: 'real' })) : Shell.open({ width: W, height: H });
  const $ = (q, el = win) => el.querySelector(q), $$ = (q, el = win) => [...el.querySelectorAll(q)];
  const calm = matchMedia('(prefers-reduced-motion: reduce)'), OUT = 'cubic-bezier(.23, 1, .32, 1)', { cap, autoName } = Stage;
  const words = DATA.words, own = DATA.looks.find(l => l.id === 'mywindows'), flat = ['workbench', 'lean']; // walls without a picture
  const title = l => l.variantName ? `${l.name}, ${l.variantName}` : l.name, back = wall => flat.includes(wall) ? '' : `background-image:url('${Desk.pic(wall + '.jpg')}')`;
  const PAGES = [
    { id: 'looks', icon: 'monitor', name: 'Looks', line: 'How your whole Windows looks. Try one, you can always go back.' }, null,
    { id: 'desk', icon: 'canvas', name: 'Your desk', line: 'Click a part to change it.' },
    { id: 'colors', icon: 'palette', name: 'Colors', line: 'The accent color and the glass.' },
    { id: 'bar', icon: 'bar', name: 'Bar', line: 'A strip on top, or the Windows taskbar.' },
    { id: 'dock', icon: 'dock', name: 'Dock', line: 'Where your apps sit on the screen.' },
    { id: 'windows', icon: 'window', name: 'Windows', line: 'The shape of every window you open.' },
    { id: 'motion', icon: 'motion', name: 'Motion', line: 'How much moves on your screen.' },
    { id: 'wallpaper', icon: 'image', name: 'Wallpaper', line: 'The picture behind everything.' }, null,
    { id: 'canvas', icon: 'launcher', name: 'All windows', line: 'Every open window as a live picture, on a space bigger than your screen.' },
    { id: 'performance', icon: 'gauge', name: 'Performance', line: 'What this look costs, compared with your own Windows.' },
    { id: 'back', icon: 'undo', name: 'Go back', line: 'Everything that is different from your own Windows.' }
  ];
  const KINDS = { memory: ['Memory', ' MB'], cpu: ['Processor', '%'], card: ['Graphics card', '%'] }, PART_ICON = { bars: 'dock', app: 'sliders', wallpaper: 'image', windows: 'window' };
  // How dark the glass has to be over each picture, so that white text stays readable on its brightest spot
  const VEIL = { forest: 45, city: 40, grey: 46, saturn: 60, workbench: 40, lean: 40 };
  const onMap = (id = page) => id === 'desk' || Stage.PARTS.includes(id);
  let page = 'looks', kind = 'memory', point = null, drops = 0, asked = false, foldedAt = 0, saidAt = 0, askedAt = 0, note = '', measured = '', waiting = '', shown = '', wasUsed = null, hits = [], hit = 0;

  const chip = (l, kind) => `<label class="g-chip"><input class="sr" type="radio" name="g-${kind}" data-${kind}="${l.id}"><i><canvas width="96" height="60"></canvas></i><span class="g-tip">${l.name}</span></label>`;
  win.innerHTML = `
    <div class="g-shadow"></div>
    <div class="g-panel">
      <div class="g-glass" aria-hidden="true"><div class="g-pics"></div><div class="g-dark"></div></div>
      <div class="g-strip"></div>
      <header class="g-title"><span class="g-app">${icon('sliders', 18)}</span>Jarvis Desktop<p class="g-practice" hidden>Practice mode: only the bar and the dock are real</p></header>
      <p class="g-say" role="status"></p>
      <div class="winbtns"><button tabindex="-1" data-win="minimize" aria-label="Minimize">${icon('minimize', 14)}</button><button tabindex="-1" data-win="maximize" aria-label="Maximize">${icon('maximize', 14)}</button><button tabindex="-1" data-win="close" aria-label="Close">${icon('close', 14)}</button></div>
      <aside class="g-rail">
        <div class="g-top"><div id="g-mini" data-keep="g-mini" aria-hidden="true"></div><div class="g-now"><p class="g-now-name"></p><p class="g-now-state"></p></div></div>
        <div class="g-search"><input type="text" role="combobox" aria-expanded="false" aria-controls="g-found" aria-autocomplete="list" aria-label="Search settings" placeholder="Search settings" autocomplete="off" spellcheck="false">${icon('search', 18)}<button data-do="clear" aria-label="Clear the search">${icon('close', 16)}</button></div>
        <nav class="g-nav" aria-label="Pages"><div class="g-mark"></div>${PAGES.map(p => p ? `<button data-page="${p.id}">${icon(p.icon)}<span>${p.name}</span><small></small></button>` : '<hr>').join('')}</nav>
        <ul class="g-found" id="g-found" role="listbox" aria-label="Found settings"></ul>
      </aside>
      <section class="g-page">
        <header class="g-head"><span class="g-head-ico"></span><div class="g-head-text"><h1></h1><p></p></div>
          <div class="g-chips"><div class="g-set g-set-v" role="radiogroup" aria-label="Color of Monolith">${DATA.looks[0].variants.map(v => chip(v, 'variant')).join('')}</div><div class="g-set" role="radiogroup" aria-label="Look">${DATA.looks.map(l => chip(l, 'look')).join('')}</div></div>
          <div class="g-head-do"></div></header>
        <div class="g-body"></div>
        <section class="g-map" hidden></section>
        <footer class="g-use"></footer>
      </section>
      <div class="g-rim"></div><div class="g-outline"></div>
    </div>
    <section class="g-keep" role="alertdialog" aria-labelledby="g-keep-h" aria-describedby="g-keep-p g-keep-q" inert>
      <b class="g-left" aria-hidden="true">15</b>
      <div><h2 id="g-keep-h">Keep this look?</h2><p id="g-keep-p">Without an answer, your old look comes back.</p><p id="g-keep-q" class="g-exercise" hidden>Practice mode: only the bar and the dock are real.</p></div>
      <button class="g-btn" data-do="revert"><i class="g-fill"></i><span>Go back</span></button>
      <button class="g-btn g-main" data-do="keep">Keep it</button>
    </section>`;
  const panel = $('.g-panel'), pics = $('.g-pics'), pageEl = $('.g-page'), body = $('.g-body'), use = $('.g-use'), keep = $('.g-keep'), nav = $('.g-nav'), field = $('.g-search input'), found = $('.g-found'), left = $('.g-left'), fill = $('.g-fill'), rim = $('.g-rim'), chips = $('.g-chips'), headDo = $('.g-head-do');
  const mini = Desk.mount($('#g-mini'), App.look());

  /* ---------- small helpers ---------- */
  const byKey = () => win.classList.contains('g-keys'), stage = Stage.mount($('.g-map'), { quick: byKey, moved: id => { if (onMap()) turn(id ?? 'desk'); } });
  const word = (t, l) => t.key === 'accent' ? (App.state.tunes.accent && t.options.find(o => o[0] === l.accent)?.[1]) || autoName(l) : words[t.key][l[t.key]];
  const price = l => { const c = App.cost(l), m = c.diff.memory, any = m || c.diff.cpu || c.diff.card; return { ...c, any, big: m ? `${Math.abs(m)} MB ${m > 0 ? 'more' : 'less'}` : 'No extra cost', small: any ? c.verdict : 'Nothing extra runs', line: any ? c.line : 'Nothing extra runs.' }; };
  const whatChanges = () => {
    const a = App.active(), l = App.look(), d = [];
    if (a.wall !== l.wall) d.push(['wallpaper', words.wall[l.wall]]);
    for (const t of DATA.tunes) if (a[t.key] !== l[t.key]) d.push([t.name.toLowerCase(), word(t, l)]);
    if (!d.length) return 'Nothing on the screen changes.';
    const names = d.map(x => x[0]);
    return d.length > 2 ? `Changes ${names.slice(0, -1).join(', ')} and ${names.at(-1)}.` : d.map(([n, w]) => `${cap(n)}: ${w}`).join('. ') + '.';
  };
  const badge = `<span class="g-badge">${icon('check', 14)}</span>`;
  const useBtn = () => `<button class="g-btn g-main" data-do="use" data-f="use" ${waiting ? 'disabled' : ''}>${waiting === 'use' ? 'One moment' : 'Use this look'}</button>`;
  const resetBtn = () => Object.keys(App.state.tunes).length ? '<button class="g-btn" data-do="reset" data-f="reset">Reset changes</button>' : '';
  /** a message in the title line; it stays until the next click or key, so it needs no timer and nobody misses it */
  const say = t => { const p = $('.g-say'); p.textContent = t; p.classList.add('on'); saidAt = performance.now(); };
  const hush = () => { if (performance.now() - saidAt > 500) $('.g-say').classList.remove('on'); };
  /** asks App for something that can take a while. Without an answer in the same moment, the buttons wait for it. */
  const ask = (name, call) => { waiting = name; askedAt = performance.now(); call(); if (waiting) { paint(); if (page === 'looks' || page === 'back') draw(); for (const b of $$('.g-btn', keep)) b.disabled = true; } };
  /** redraws something without losing the place of the keyboard */
  const holdFocus = (el, f) => { const a = document.activeElement, id = a?.dataset?.f, had = el.contains(a); f(); if (had && !el.contains(document.activeElement)) ((id && $(`[data-f="${id}"]`, el)) || $('button:not([tabindex="-1"]):not(:disabled)', el) || $('[aria-current]', nav)).focus({ preventScroll: true }); };

  /* ---------- the glass and the rail ---------- */
  // Every picture is blurred once into a small canvas. Stretching that costs nothing, a CSS blur would cost something in every frame of a flight.
  const GW = 640, GH = 360, glasses = {}, photos = {};
  const photo = wall => photos[wall] ??= new Promise(done => { const i = new Image(); i.onload = () => done(i); i.src = Desk.pic(wall + '.jpg'); });
  const cover = (g, i, w, h, wall) => { const k = Math.max(w / i.width, h / i.height), iw = i.width * k, ih = i.height * k; g.imageSmoothingQuality = 'high'; g.drawImage(i, (g.canvas.width - w) / 2 + (w - iw) * (wall === 'forest' ? .3 : .5), (g.canvas.height - ih) / 2, iw, ih); };
  const glassOf = wall => glasses[wall] ??= (() => {
    const c = Object.assign(document.createElement('canvas'), { width: GW, height: GH }), g = c.getContext('2d'); g.filter = 'blur(5.6px) saturate(1.45)';
    if (wall === 'workbench') { g.fillStyle = '#16353b'; g.fillRect(-20, -20, GW + 40, GH + 40); }
    else if (wall === 'lean') { const u = GW / 1920, disc = (r, f) => { g.fillStyle = f; g.beginPath(); g.arc(.78 * GW, 1.18 * GH, r * u, 0, 7); g.fill(); }; g.fillStyle = '#1b2529'; g.fillRect(-20, -20, GW + 40, GH + 40); disc(900, '#24434d'); disc(620, '#2c5562'); }
    else photo(wall).then(i => cover(g, i, GW + 40, GH + 40, wall));
    return c;
  })();
  const lineUp = () => { // in the demo the glass lies exactly over the picture behind it; in the app it fills the window
    if (Host.app) {
      const max = innerWidth >= screen.availWidth && innerHeight >= screen.availHeight - 1, b = $('[data-win=maximize]'); if (max === win.classList.contains('max')) return;
      win.classList.toggle('max', max); b.innerHTML = icon(max ? 'restore' : 'maximize', 14); return void b.setAttribute('aria-label', max ? 'Restore' : 'Maximize');
    }
    const r = win.getBoundingClientRect(), k = r.width / W; Object.assign(pics.style, { inset: 'auto', left: -r.left / k + 'px', top: -r.top / k + 'px', width: innerWidth / k + 'px', height: innerHeight / k + 'px' });
  };
  const picture = (wall, still) => {
    if (wall === shown) return; shown = wall; win.style.setProperty('--veil', (VEIL[wall] ?? 60) + '%');
    const el = glassOf(wall), old = [...pics.children].filter(x => x !== el); el.getAnimations().forEach(a => a.cancel()); pics.append(el);
    if (still || !old.length) old.forEach(x => x.remove()); else el.animate({ opacity: [0, 1] }, 240).finished.then(() => { if (shown === wall) old.forEach(x => x.remove()); }, () => {});
  };
  const paint = (still = false) => {
    const l = App.look(), used = App.isActive(), n = App.changes().length, m = App.cost().diff.memory, live = App.active();
    for (const k of ['accent', 'on', 'ground', 'tint']) win.style.setProperty('--' + k, l[k]);
    win.classList.toggle('solid', !l.glass); picture(l.wall, still); mini.update(l, still);
    $('.g-now-name').innerHTML = `<b>${l.name}</b>${l.variantName ? ', ' + l.variantName : ''}`;
    $('.g-now-state').innerHTML = used ? icon('check', 16) + 'In use now' : Object.keys(App.state.tunes).length ? 'Changed by you, not in use yet' : 'Not in use yet';
    const now = { colors: '<i></i>', bar: words.bar[l.bar], dock: words.dock[l.dock], windows: words.corners[l.corners], motion: words.motion[l.motion], wallpaper: words.moving[l.moving], performance: m ? App.signed(m, ' MB') : 'Same', back: n ? `${n} change${n > 1 ? 's' : ''}` : '' };
    for (const b of $$('button', nav)) $('small', b).innerHTML = now[b.dataset.page] ?? '';
    for (const r of $$('input', chips)) { // the looks as small pictures, with a hint of where each one puts its bar
      const { look, variant } = r.dataset, x = look ? App.look(look) : DATA.looks[0].variants.find(v => v.id === variant), sign = r.nextElementSibling, on = look ? look === live.id : live.id === 'monolith' && variant === live.variant;
      r.checked = look ? look === l.id : variant === l.variant; sign.className = `w-${x.wall}${look ? ' has-' + x.bar : ''}`;
      const c = sign.firstChild; if (c.dataset.wall !== x.wall) { c.dataset.wall = x.wall; c.width = 96; if (!flat.includes(x.wall)) photo(x.wall).then(i => { if (c.dataset.wall === x.wall) cover(c.getContext('2d'), i, 96, 60, x.wall); }); } // drawn small and smooth: a CSS background this small looks noisy
      r.parentNode.lastChild.innerHTML = x.name + (on ? '<span class="sr">, in use now</span>' : ''); $('b', r.parentNode)?.remove(); if (on && look) sign.insertAdjacentHTML('afterend', `<b>${icon('check', 11)}</b>`);
    }
    $('.g-set-v').hidden = !l.variants; for (const p of $$('.g-practice, .g-exercise')) p.hidden = !App.state.practice;
    holdFocus(use, () => {
      use.hidden = page === 'looks'; use.className = `g-use${used ? ' quiet' : ''}`;
      use.innerHTML = used ? `${badge}<p><b>${title(l)}</b> is in use now.</p>` : `<div><h2>${title(l)}</h2><p>${whatChanges()}</p></div>${resetBtn()}${useBtn()}`;
    });
    if (wasUsed && !used && !still && !byKey() && !calm.matches) use.animate({ opacity: [0, 1], transform: ['translateY(8px)', 'none'] }, { duration: 220, easing: OUT });
    wasUsed = used;
  };
  const markNav = () => { for (const b of $$('button', nav)) { const on = b.dataset.page === page; b.tabIndex = on ? 0 : -1; if (on) { b.setAttribute('aria-current', 'page'); $('.g-mark').style.transform = `translateY(${b.offsetTop}px)`; if (nav.contains(document.activeElement)) b.focus(); } else b.removeAttribute('aria-current'); } };

  /* ---------- pages ---------- */
  const row = (id, ico, name, line, right) => `<div class="g-row" data-row="${id}"><span class="g-row-ico">${icon(ico)}</span><div><h2 id="n-${id}">${name}</h2><p>${line}</p></div>${right}</div>`;
  const looksPage = () => {
    const l = App.look(), p = price(l), live = App.active();
    const middle = l.variants
      ? `<div class="g-vars" role="radiogroup" aria-label="Color">${l.variants.map(v => { const on = v.id === l.variant; return `<button class="g-var" role="radio" aria-checked="${on}" tabindex="${on ? 0 : -1}" data-variant="${v.id}" data-f="variant-${v.id}"><span style="${back(v.wall)}">${on ? badge : ''}</span>${v.name}</button>`; }).join('')}</div>`
      : `<dl class="g-facts"><dt>Bar</dt><dd>${words.bar[l.bar]}</dd><dt>Dock</dt><dd>${words.dock[l.dock]}</dd><dt>Corners</dt><dd>${words.corners[l.corners]}</dd></dl>`;
    return `<article class="g-hero" data-row="${l.id}"><div data-keep="g-pic" data-desk="now" aria-hidden="true"></div>
        <div class="g-hero-text"><h2>${l.name}</h2><p class="g-hero-line">${l.line}</p>${middle}
        <div class="g-hero-do">${App.isActive() ? `${badge}In use now` : useBtn()}${resetBtn()}</div><p class="g-hero-cost">${p.line}</p></div></article>
      <div class="g-looks">${App.looks.filter(x => x.id !== l.id).map(({ id }) => { const o = App.look(id), c = price(o); return `<button class="g-look" data-look="${id}" data-row="${id}" data-f="look-${id}"><span class="g-thumb" aria-hidden="true"><span data-keep="g-shrink" data-desk="${id}"></span></span>
        <span class="g-look-text"><b>${o.name}${live.id === id ? `<em>${icon('check', 14)}In use now</em>` : ''}</b><span>${o.line}</span></span><span class="g-look-cost"><b>${c.big}</b><span>${c.small}</span></span></button>`; }).join('')}</div>`;
  };
  const perfPage = () => {
    const c = price(App.look()), list = Object.entries(KINDS).map(([k, [n, u]]) => [k, `${n}<em>${c.diff[k] ? App.signed(c.diff[k], u) : 'same'}</em>`]);
    const seg = `<div class="g-seg" role="radiogroup" aria-labelledby="n-kinds">${list.map(([k, t]) => `<button role="radio" data-kind="${k}" data-f="kind-${k}">${t}</button>`).join('')}<div class="g-seg-on" aria-hidden="true">${list.map(o => `<span>${o[1]}</span>`).join('')}</div></div>`;
    const parts = [...Object.entries(DATA.parts).map(([id, p]) => [id, PART_ICON[id], p.name, p.does, p.from === 'goal' ? 'A goal, not measured yet' : cap(p.from)]), ['total', kind, 'Together', 'All parts above', '']];
    return row('kinds', 'info', c.any ? c.small : c.big, c.line, seg) + `<div class="g-parts"><div class="g-legend"><span><i class="g-was"></i>Your Windows</span><span><i class="g-will"></i>With this look</span><p role="status"></p></div>
      ${parts.map(([id, ico, name, does, from]) => `<div class="g-part" data-row="${id}"><span class="g-row-ico">${icon(ico)}</span><div><h2>${name}</h2><p>${does}</p></div><div class="g-bars"><span></span><i class="g-was"></i><span></span><i class="g-will"></i></div>${from ? `<p class="g-from">${from}</p>` : '<strong></strong>'}</div>`).join('')}</div>`;
  };
  const perf = () => {
    const c = App.cost(), mine = App.cost(own).parts, [, unit] = KINDS[kind], n = App.state.measuring, all = Object.entries(DATA.parts), max = Math.max(c.with[kind], c.without[kind]) || 1, group = $('.g-seg', body);
    for (const b of $$('[role=radio]', group)) { const on = b.dataset.kind === kind; b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1; if (on) $('.g-seg-on', group).style.clipPath = `inset(4px ${group.clientWidth - b.offsetLeft - b.offsetWidth}px 4px ${b.offsetLeft}px round 6px)`; }
    $$('.g-part', body).forEach((el, i) => {
      const p = all[i]?.[1], a = p ? (mine.includes(p) ? p[kind] : 0) : c.without[kind], b = p ? (c.parts.includes(p) ? p[kind] : 0) : c.with[kind], wait = n > 0 && n <= (i + 1) * 8, [ta, tb] = $$('.g-bars span', el), [ba, bb] = $$('.g-bars i', el);
      el.classList.toggle('wait', wait); ta.textContent = wait ? '' : a + unit; tb.textContent = wait ? '' : b + unit; ba.style.setProperty('--to', wait ? 0 : a / max); bb.style.setProperty('--to', wait ? 0 : b / max);
      if (!p) { $('.g-row-ico', el).innerHTML = icon(kind); $('strong', el).textContent = wait ? '' : c.diff[kind] ? App.signed(c.diff[kind], unit) : 'No change'; }
    });
    const b = $('[data-do=measure]'); if (b) { b.disabled = n > 0; b.textContent = n ? 'Measuring' : 'Measure again'; }
    $('.g-legend p', body).textContent = Host.app
      ? n ? 'Measuring. This takes 10 seconds.' : measured ? `Measured at ${measured}.${App.state.window ? ` This window needs ${App.state.window.memory} MB more, only while it is open.` : ''}` : 'Measured on 25 and 27 December 2026'
      : n ? 'Example. The real one takes 10 seconds.' : measured ? `Example, measured at ${measured}` : 'Measured on 25 and 27 December 2026';
  };
  const backPage = () => {
    const list = App.changes(), val = (v, c) => c.color ? `<i style="--c:${v}"></i><span class="sr">${v}</span>` : `<b>${v}</b>`, off = waiting ? 'disabled' : '';
    if (!list.length) return `${row('all', 'check', 'Nothing to put back.', 'This is your own Windows.', '')}<div class="g-view" aria-hidden="true"><div data-keep="g-full" data-desk="active"></div></div>`;
    return `<div class="g-home" data-row="all"><div class="g-thumb" aria-hidden="true"><div data-keep="g-shrink" data-desk="mywindows"></div></div><div><h2>${own.name}</h2><p>${own.line}</p></div><button class="g-btn" data-do="all" data-f="all" ${off}>Put everything back</button></div>
      <div class="g-list">${list.map(c => row(c.key, c.icon, c.name, `<span class="g-pair"><span>Now ${val(c.to, c)}</span><span>Before ${val(c.from, c)}</span></span>`, `<button class="g-btn" data-back="${c.key}" data-f="back-${c.key}" aria-label="Put back: ${c.name}" ${off}>Put back</button>`)).join('')}</div>`;
  };

  const key = (...names) => names.map(n => `<kbd>${n}</kbd>`).join('');
  const canvasPage = () => `
    ${row('open', 'canvas', 'Show all windows', 'Turn the wheel to zoom, drag to glide, click a window to go there. Esc brings you back.', `<div class="g-keys-end">${key('Ctrl', 'Alt', 'J')}<button class="g-btn" data-do="canvas" data-f="canvas" ${App.canvas ? '' : 'disabled'}>Show them</button></div>`)}
    ${row('fly', 'motion', 'Fly to the next window', 'Straight to the window that lies in this direction.', `<div class="g-keys-end">${key('Ctrl', 'Alt', 'Win', 'an arrow')}</div>`)}
    <div class="g-view g-space" aria-hidden="true"><div data-keep="g-full" data-desk="now"></div></div>`;
  /** the little desk, seen from far away: the same two windows, five times, each at its own place */
  const spread = desk => {
    const front = $('.front', desk), [a, b] = [$('.term', front), $('.model', front)]; if (!a || !b) return;
    [[b, -45, -6], [a, -31, 34], [b, 34, 30], [a, 41, -29], [a, 0, 0]].forEach(([w, x, y]) => { const c = w.cloneNode(true); c.style.transform = `translate(calc(var(--u) * ${x * 19.2 + (w === a ? 240 : -365)}), calc(var(--u) * ${y * 10.8 + (w === a ? 60 : -50)})) scale(.34)`; front.append(c); });
    a.remove(); b.remove();
  };

  /* ---------- drawing ---------- */
  const lookFor = w => w === 'now' ? App.look() : w === 'active' ? App.active() : w === 'mywindows' ? { ...own } : App.look(w);
  const HEAD = {
    performance: () => '<button class="g-btn" data-do="measure" data-f="measure">Measure again</button>',
    back: () => { const h = App.state.history[0]; return h ? `<p>${h.title}<br><span>Last change, at ${h.time}</span></p><button class="g-btn" data-do="undo" data-f="undo" ${waiting ? 'disabled' : ''}>Undo</button>` : ''; }
  };
  const drawHead = () => {
    const p = PAGES.find(x => x?.id === page); pageEl.dataset.page = page;
    $('.g-head-ico').innerHTML = icon(p.icon, 26); $('.g-head h1').textContent = p.name; $('.g-head-text p').textContent = p.line;
    chips.hidden = !onMap(); headDo.dataset.row = page === 'back' ? 'undo' : ''; headDo.hidden = !HEAD[page]; headDo.innerHTML = HEAD[page]?.() ?? '';
  };
  const draw = () => holdFocus(pageEl, () => {
    drawHead(); body.hidden = onMap(); if (onMap()) return void (body.innerHTML = '');
    const top = $('.g-looks, .g-list', body)?.scrollTop ?? 0;
    body.className = `g-body g-p-${page}`; body.innerHTML = { looks: looksPage, canvas: canvasPage, performance: perfPage, back: backPage }[page]();
    for (const el of $$('[data-desk]', body)) Desk.mount(el, lookFor(el.dataset.desk));
    if (page === 'canvas') spread(body);
    const list = $('.g-looks, .g-list', body); if (list) list.scrollTop = top; if (page === 'performance') perf();
  });
  /** the camera has a new target: the name on the left and the header follow it */
  const turn = id => { if (page === id) return; page = id; markNav(); drawHead(); paint(); };
  const go = (id, jump = byKey()) => {
    const from = page, fresh = onMap(id) !== onMap(from) || !onMap(id); if (id === from && !(id === 'desk' && stage.far)) return;
    if (onMap(id)) {
      if (!onMap(from)) { page = 'desk'; draw(); stage.enter(); markNav(); paint(); if (!jump && !calm.matches) $('.g-map').animate({ opacity: [.2, 1] }, 150); }
      return void (id === 'desk' ? stage.home(jump) : stage.go(id, jump));
    }
    page = id; if (onMap(from)) stage.leave(); markNav(); paint(); draw();
    if (fresh && !jump && !calm.matches) body.animate({ clipPath: ['inset(-8px -8px 100%)', 'inset(-8px)'], opacity: [.2, 1] }, { duration: 150, easing: 'ease-out' });
  };
  const redraw = (still = false) => { paint(still); onMap() ? (drawHead(), stage.render(still)) : draw(); };

  /* ---------- the drop of water: only for a look or color chosen with the mouse ---------- */
  const drop = ({ x: cx, y: cy }, change) => {
    const r = win.getBoundingClientRect(), k = r.width / win.offsetWidth, w = win.offsetWidth, h = win.offsetHeight, x = (cx - r.left) / k, y = (cy - r.top) / k, far = Math.hypot(Math.max(x, w - x), Math.max(y, h - y)), mine = ++drops, how = { duration: 300, easing: 'ease-out' };
    Object.assign(rim.style, { left: x - far + 'px', top: y - far + 'px', width: far * 2 + 'px', height: far * 2 + 'px' });
    const t = document.startViewTransition(() => { win.classList.add('g-still'); change(); });
    t.ready.then(() => {
      document.documentElement.animate({ clipPath: [`circle(0 at ${x}px ${y}px)`, `circle(${far}px at ${x}px ${y}px)`] }, { ...how, pseudoElement: '::view-transition-new(win)' });
      rim.animate({ transform: ['scale(0)', 'scale(1)'], opacity: [1, 1, .4] }, how);
    }, () => {});
    t.finished.finally(() => { if (mine === drops) win.classList.remove('g-still'); });
  };

  /* ---------- "Keep this look?": the window closes around the box ---------- */
  const fold = on => {
    if (on === win.classList.contains('folded')) return;
    win.classList.toggle('folded', on); panel.inert = on; keep.inert = !on; fill.getAnimations().forEach(a => a.cancel());
    if (on) {
      foldedAt = performance.now(); left.textContent = App.state.keepLeft;
      if (!calm.matches) fill.animate({ transform: ['scaleX(0)', 'scaleX(1)'] }, { duration: App.state.keepLeft * 1000, fill: 'forwards' });
      $('[data-do=keep]').focus({ preventScroll: true });
    } else ($$('[data-do=use]', panel).find(b => b.offsetParent) ?? $('[aria-current]', nav)).focus({ preventScroll: true });
  };

  /* ---------- search: looks, parts and every single choice ---------- */
  const INDEX = [
    ...DATA.looks.map(l => ({ icon: 'monitor', name: l.name, line: l.line, page: 'looks', row: l.id })),
    ...DATA.looks[0].variants.map(v => ({ icon: 'monitor', name: v.name, line: 'Look: Monolith', page: 'looks', row: 'monolith', f: 'variant-' + v.id })),
    ...PAGES.filter(p => p && p.id !== 'looks').map(p => ({ icon: p.icon, name: p.name, line: p.line, page: p.id, row: { canvas: 'open', performance: 'kinds', back: 'all' }[p.id] })),
    ...DATA.tunes.filter(t => t.name !== Stage.NAMES[t.part]).map(t => ({ icon: t.icon, name: t.name, line: t.line, page: t.part, key: t.key })),
    ...DATA.tunes.flatMap(t => (t.options ?? []).filter(o => o[0] !== 'auto').map(([value, name]) => ({ icon: t.icon, name, line: t.name, page: t.part, key: t.key, value }))),
    ...Object.entries(DATA.parts).map(([id, p]) => ({ icon: PART_ICON[id], name: p.name, line: `${p.does}. What it costs.`, page: 'performance', row: id })),
    { icon: 'undo', name: 'Put everything back', line: 'Your desktop as it was before this app.', page: 'back', row: 'all' },
    { icon: 'clock', name: 'Undo the last change', line: 'One step back.', page: 'back', row: 'undo' }
  ];
  const find = text => {
    const wanted = text.trim().toLowerCase().split(/\s+/).filter(Boolean), safe = s => s.replace(/[&<>"]/g, c => `&#${c.charCodeAt(0)};`);
    const rank = x => { const n = x.name.toLowerCase(), l = x.line.toLowerCase(), all = wanted.join(' '); if (!wanted.every(w => `${n} ${l}`.includes(w))) return 9; return n === all ? 0 : n.startsWith(all) ? 1 : n.includes(' ' + wanted[0]) || n.startsWith(wanted[0]) ? 2 : n.includes(wanted[0]) ? 3 : l.startsWith(wanted[0]) ? 4 : 5; };
    const lit = s => { const at = wanted.map(w => [s.toLowerCase().indexOf(w), w.length]).filter(a => a[0] >= 0).sort((a, b) => a[0] - b[0])[0]; return at ? `${s.slice(0, at[0])}<mark>${s.slice(at[0], at[0] + at[1])}</mark>${s.slice(at[0] + at[1])}` : s; };
    const cut = s => { const at = Math.min(...wanted.map(w => s.toLowerCase().indexOf(w)).filter(i => i >= 0)); return at > 22 && at < Infinity ? '… ' + s.slice(s.lastIndexOf(' ', at - 8) + 1) : s; }; // keeps the found word in sight
    hits = wanted.length ? INDEX.map(x => [rank(x), x]).filter(h => h[0] < 9).sort((a, b) => a[0] - b[0]).map(h => h[1]) : []; hit = 0;
    $('.g-rail').classList.toggle('searching', wanted.length > 0); field.setAttribute('aria-expanded', wanted.length > 0);
    found.innerHTML = hits.length ? hits.map((x, i) => `<li role="option" id="g-hit-${i}" data-hit="${i}">${icon(x.icon)}<div><b>${lit(x.name)}</b><span>${lit(cut(x.line))}</span></div></li>`).join('') : `<p>Nothing found for “${safe(text.trim())}”. Try “bar” or “color”.</p>`;
    found.scrollTop = 0; aimHit(0);
  };
  const aimHit = d => { if (!hits.length) return field.removeAttribute('aria-activedescendant'); hit = (hit + d + hits.length) % hits.length; $$('li', found).forEach((li, i) => li.setAttribute('aria-selected', i === hit)); field.setAttribute('aria-activedescendant', 'g-hit-' + hit); if (d) $(`#g-hit-${hit}`).scrollIntoView({ block: 'nearest' }); };
  const jump = x => {
    field.value = ''; find(''); go(x.page);
    const r = onMap(x.page) ? stage.find(x.key, x.value) : (x.f && $(`[data-f="${x.f}"]`, body)) || $(`[data-row="${x.row}"]`, pageEl), row = r?.closest('.m-opt, .m-tone') ?? r;
    if (!r) return $('[aria-current]', nav).focus({ preventScroll: true });
    r.scrollIntoView({ block: 'nearest' }); r.classList.remove('g-flash'); void r.offsetWidth; r.classList.add('g-flash'); // marks it once
    (row.matches('button') ? row : $('input:checked', row) ?? $('input, button:not([tabindex="-1"]):not(:disabled)', row) ?? $('[aria-current]', nav)).focus({ preventScroll: true, focusVisible: byKey() });
  };

  /* ---------- what the buttons do ---------- */
  const DO = {
    use() { if (!App.isActive()) ask('use', () => App.apply()); },
    keep: () => ask('keep', () => App.keep()), revert() { asked = true; ask('revert', () => App.revert()); }, reset: () => App.resetTunes(), measure: () => App.measure(), canvas: () => App.canvas?.(),
    undo() { note = 'Undone.'; ask('undo', () => App.undoLast()); }, all() { note = 'Everything is back. This is your own Windows.'; ask('undo', () => App.putAllBack()); }, clear() { field.value = ''; find(''); field.focus(); }
  };
  win.addEventListener('click', e => {
    const b = e.target.closest('button, [data-hit]'); if (!b || b.disabled || b.closest('.g-map')) return;
    const d = b.dataset;
    if (d.do === 'keep' || d.do === 'revert') { if (performance.now() - foldedAt < 400) return; return DO[d.do](); } // a double click on "Use this look" must not answer the question
    if (d.win) Host.window(d.win);
    else if (d.page) go(d.page);
    else if (d.hit) jump(hits[d.hit]);
    else if (d.look) { App.select(d.look); if (byKey()) ($('[data-do=use]', body) ?? $('.g-look', body))?.focus(); }
    else if (d.variant) App.setVariant(d.variant);
    else if (d.kind) { kind = d.kind; perf(); }
    else if (d.back) { note = `${App.changes().find(c => c.key === d.back)?.name ?? 'It'}: put back.`; ask('undo', () => App.putBack(d.back)); }
    else DO[d.do]?.(e);
  });
  chips.addEventListener('change', e => { const d = e.target.dataset; d.look ? App.select(d.look) : App.setVariant(d.variant); });
  field.addEventListener('input', () => find(field.value));

  /* ---------- keyboard ---------- */
  addEventListener('pointerdown', e => { win.classList.remove('g-keys'); point = { x: e.clientX, y: e.clientY }; hush(); }, true);
  addEventListener('keydown', e => {
    if (!['Control', 'Shift', 'Alt', 'Meta'].includes(e.key)) { win.classList.add('g-keys'); point = null; hush(); }
    if (e.repeat && ['Enter', ' '].includes(e.key) && e.target.matches?.('button')) return e.preventDefault(); // a held key presses only once
    const typing = e.target === field, step = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[e.key], upDown = ['ArrowDown', 'ArrowUp'].includes(e.key), ctrl = e.ctrlKey || e.metaKey, key = e.key.toLowerCase();
    if (win.classList.contains('folded')) { if (e.key === 'Escape') { e.preventDefault(); DO.revert(); } else if (e.key === 'Tab') { e.preventDefault(); const [a, b] = $$('button', keep); (document.activeElement === b ? a : b).focus(); } return; }
    if ((ctrl && key === 'f') || (key === '/' && !typing)) { e.preventDefault(); field.focus(); field.select(); return; }
    if (ctrl && key === 'z' && !typing && App.state.history.length) { e.preventDefault(); return DO.undo(); }
    if (typing) {
      if (e.key === 'Escape') { e.preventDefault(); field.value = ''; find(''); }
      else if (upDown && hits.length) { e.preventDefault(); aimHit(step); }
      else if (upDown) { e.preventDefault(); $('[aria-current]', nav).focus(); }
      else if (e.key === 'Enter' && hits.length) { e.preventDefault(); jump(hits[hit]); }
      return;
    }
    if (onMap() && !ctrl && !e.altKey) {
      if (e.key === 'Escape' && (stage.at || stage.far)) { e.preventDefault(); const within = $('.g-map').contains(document.activeElement), was = stage.home(true); if (was && within) stage.label(was).focus(); return; }
      const zoom = { '+': 1.25, '=': 1.25, '-': .8 }[e.key]; if (zoom) return stage.nudge(0, 0, zoom); if (e.key === '0') return void stage.home(true);
      if (step && e.target.matches?.('.g-map')) { e.preventDefault(); return stage.nudge(upDown ? 0 : step * 90, upDown ? step * 90 : 0, 1); }
    }
    if (!step) return;
    const list = e.target.matches?.('[role=radio]') ? $$('[role=radio]', e.target.closest('[role=radiogroup]')) : upDown && e.target.matches?.('[data-page]') ? $$('button', nav) : upDown && e.target.matches?.('.g-look') ? $$('.g-look') : null;
    if (!list) return;
    e.preventDefault(); const next = list[(list.indexOf(e.target) + step + list.length) % list.length]; next.focus(); if (!next.matches('.g-look')) next.click();
  });

  /* ---------- when something happened ---------- */
  App.on(why => {
    if (why === 'tick') { left.textContent = App.state.keepLeft; if (waiting && performance.now() - askedAt > 1500) { waiting = ''; for (const b of $$('.g-btn', keep)) b.disabled = false; } return; } // no answer: ask again
    if (why === 'measure') { if (!App.state.measuring) measured = Desk.time(); if (page === 'performance') perf(); return; }
    waiting = ''; for (const b of $$('.g-btn', keep)) b.disabled = false;
    if (['select', 'variant'].includes(why) && point && !calm.matches && document.startViewTransition) drop(point, () => redraw(true)); else redraw();
    fold(App.state.keepLeft > 0);
    if (why === 'keep') say('Kept. You can still go back at any time.');
    if (why === 'revert') { say(asked ? 'Your old look is back.' : 'Time was up. Your old look is back.'); asked = false; }
    if (why === 'undo') { say(note || 'Done.'); note = ''; }
  });
  addEventListener('resize', lineUp);
  new ResizeObserver(() => { win.classList.add('g-still'); markNav(); if (page === 'performance') perf(); requestAnimationFrame(() => { if (!document.activeViewTransition) win.classList.remove('g-still'); }); }).observe(panel);
  // the clocks on the little desktops: once a minute, and only while somebody can see them
  let minute = 0; const clock = () => { clearTimeout(minute); if (document.hidden) return; for (const el of document.querySelectorAll('.d-time, .taskbar .d-date i:first-child')) if (el.textContent !== Desk.time()) el.textContent = Desk.time(); minute = setTimeout(clock, 60050 - Date.now() % 60000); };
  document.addEventListener('visibilitychange', clock); clock();
  lineUp(); paint(true); markNav(); draw(); if (App.state.keepLeft > 0) fold(true);
  for (const l of DATA.looks) for (const v of l.variants ?? [l]) glassOf(v.wall);
})();
