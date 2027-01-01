// The window: a list of names on the left, one page on the right. "Your desk" and its parts share one map (stage.js) that is never rebuilt.
// The window is made of the look you are preparing: its picture becomes the glass, its accent the color of everything that is on.
// Nothing here writes to App.state or trusts that a call works at once: a click only asks, App.on(...) draws.
(() => {
  'use strict';
  const W = 1180, H = 780, win = Host.app ? document.body.appendChild(Object.assign(document.createElement('main'), { id: 'appwin', className: 'real' })) : Shell.open({ width: W, height: H });
  const $ = (q, el = win) => el.querySelector(q), $$ = (q, el = win) => [...el.querySelectorAll(q)];
  const calm = matchMedia('(prefers-reduced-motion: reduce)'), OUT = 'cubic-bezier(.23, 1, .32, 1)', { cap, autoName } = Stage;
  const words = DATA.words, own = DATA.looks.find(l => l.id === 'mywindows'), esc = s => String(s).replace(/[&<>"]/g, c => `&#${c.charCodeAt(0)};`);
  const title = l => esc(l.variantName ? `${l.name}, ${l.variantName}` : l.name), back = wall => `background-image:url('${Desk.src(wall)}')`;
  const PAGES = [
    { id: 'looks', icon: 'monitor', name: 'Looks', line: 'How your whole Windows looks. Try one, you can always go back.' }, null,
    { id: 'desk', icon: 'canvas', name: 'Your desk', line: 'Click a part to change it.' },
    { id: 'colors', icon: 'palette', name: 'Colors', line: 'The accent color and the glass.' },
    { id: 'bar', icon: 'bar', name: 'Bar', line: 'A strip on top, or the Windows taskbar.' },
    { id: 'dock', icon: 'dock', name: 'Dock', line: 'Where your apps sit on the screen.' },
    { id: 'windows', icon: 'window', name: 'Windows', line: 'The shape of every window you open.' },
    { id: 'motion', icon: 'motion', name: 'Motion', line: 'How much moves on your screen.' },
    { id: 'wallpaper', icon: 'image', name: 'Wallpaper', line: 'The picture behind everything.' }, null,
    { id: 'canvas', icon: 'launcher', name: 'Endless desktop', line: 'Your windows lie side by side on a ground without edges.' },
    { id: 'performance', icon: 'gauge', name: 'Performance', line: 'What this look costs, compared with your own Windows.' },
    { id: 'back', icon: 'undo', name: 'Go back', line: 'Everything that is different from your own Windows.' },
    { id: 'app', icon: 'gear', name: 'This app', line: 'Start with Windows, hotkeys, and how to say goodbye.' }
  ];
  const KINDS = { memory: ['Memory', ' MB'], cpu: ['Processor', '%'], card: ['Graphics card', '%'] }, PART_ICON = { bars: 'dock', app: 'sliders', wallpaper: 'image', windows: 'window' };
  const onMap = (id = page) => id === 'desk' || Stage.PARTS.includes(id);
  let page = 'looks', kind = 'memory', point = null, drops = 0, asked = false, foldedAt = 0, saidAt = 0, askedAt = 0, note = '', measured = '', waiting = '', shown = '', wasUsed = null, hits = [], hit = 0, practiced = false, details = false, recording = '', added = '';

  const chip = (l, kind) => `<label class="g-chip"><input class="sr" type="radio" name="g-${kind}" data-${kind}="${l.id}"><i><canvas width="96" height="60"></canvas></i><span class="g-tip">${esc(l.name)}</span></label>`;
  win.innerHTML = `
    <div class="g-shadow"></div>
    <div class="g-panel">
      <div class="g-glass" aria-hidden="true"><div class="g-pics"></div><div class="g-dark"></div></div>
      <div class="g-strip"></div>
      <header class="g-title"><span class="g-app">${icon('sliders', 18)}</span>Jarvis Desktop<p class="g-practice" hidden>Practice mode: Windows is not changed</p></header>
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
          <div class="g-chips"><div class="g-set g-set-v" role="radiogroup" aria-label="Color of Monolith">${DATA.looks[0].variants.map(v => chip(v, 'variant')).join('')}</div><div class="g-set g-set-l" role="radiogroup" aria-label="Look"></div></div>
          <div class="g-head-do"></div></header>
        <div class="g-body"></div>
        <section class="g-map" hidden></section>
        <footer class="g-use"></footer>
      </section>
      <div class="g-rim"></div><div class="g-outline"></div>
    </div>
    <div class="g-ask" role="dialog" aria-modal="true" aria-labelledby="g-ask-h" inert><form class="g-box"><h2 id="g-ask-h"></h2><p></p><div class="g-ask-in"></div><div class="g-ask-do"></div></form></div>
    <section class="g-keep" role="alertdialog" aria-labelledby="g-keep-h" aria-describedby="g-keep-p g-keep-q" inert>
      <b class="g-left" aria-hidden="true">15</b>
      <div><h2 id="g-keep-h">Keep this look?</h2><p id="g-keep-p">Without an answer, your old look comes back.</p><p id="g-keep-q" class="g-exercise" hidden>Practice mode: Windows itself is not changed.</p></div>
      <button class="g-btn" data-do="revert"><i class="g-fill"></i><span>Go back</span></button>
      <button class="g-btn g-main" data-do="keep">Keep it</button>
    </section>`;
  const panel = $('.g-panel'), pics = $('.g-pics'), pageEl = $('.g-page'), body = $('.g-body'), use = $('.g-use'), keep = $('.g-keep'), nav = $('.g-nav'), field = $('.g-search input'), found = $('.g-found'), left = $('.g-left'), fill = $('.g-fill'), rim = $('.g-rim'), chips = $('.g-chips'), headDo = $('.g-head-do'), box = $('.g-ask');
  const mini = Desk.mount($('#g-mini'), App.look());

  /* ---------- small helpers ---------- */
  const byKey = () => win.classList.contains('g-keys'), stage = Stage.mount($('.g-map'), { quick: byKey, moved: id => { if (onMap()) turn(id ?? 'desk'); } });
  const word = (t, l) => t.key === 'accent' ? (App.state.tunes.accent && t.options.find(o => o[0] === l.accent)?.[1]) || autoName(l) : App.word(t.key, l);
  const price = l => { const c = App.cost(l), m = c.diff.memory, any = m || c.diff.cpu || c.diff.card; return { ...c, any, big: m ? `${Math.abs(m)} MB ${m > 0 ? 'more' : 'less'}` : 'No extra cost', small: any ? c.verdict : 'Nothing extra runs', line: any ? c.line : 'Nothing extra runs.' }; };
  const whatChanges = () => {
    const a = App.active(), l = App.look(), d = [];
    for (const t of App.tunes) if (a[t.key] !== l[t.key] && !(t.key === 'moving' && !App.canMove(l))) d.push([t.key === 'wall' ? 'wallpaper' : t.name.toLowerCase(), esc(word(t, l))]);
    if (!d.length) return 'Nothing on the screen changes.';
    const names = d.map(x => x[0]);
    return d.length > 2 ? `Changes ${names.slice(0, -1).join(', ')} and ${names.at(-1)}.` : d.map(([n, w]) => `${cap(n)}: ${w}`).join('. ') + '.';
  };
  const badge = `<span class="g-badge">${icon('check', 14)}</span>`;
  const useBtn = () => `<button class="g-btn g-main" data-do="use" data-f="use" ${waiting ? 'disabled' : ''}>${waiting === 'use' ? 'One moment' : 'Use this look'}</button>`;
  const resetBtn = () => Object.keys(App.state.tunes).length ? '<button class="g-btn" data-do="reset" data-f="reset">Reset</button><button class="g-btn" data-do="save" data-f="save">Save as my look</button>' : App.look().mine ? '<button class="g-btn" data-do="drop" data-f="drop">Delete</button>' : '';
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
  const photo = wall => photos[wall] ??= /* wall = the address of the picture */ new Promise(done => { const i = new Image(); i.onload = () => done(i); i.src = wall; });
  const cover = (g, i, w, h) => { const k = Math.max(w / i.width, h / i.height), iw = i.width * k, ih = i.height * k; g.imageSmoothingQuality = 'high'; g.drawImage(i, (g.canvas.width - w) / 2 + (w - iw) * .5, (g.canvas.height - ih) / 2, iw, ih); };
  const glassOf = wall => { const at = Desk.src(wall), file = at.split('?')[0]; return glasses[at] ??= (() => {
    for (const k of Object.keys(glasses)) if (file !== at && k.split('?')[0] === file) { delete glasses[k]; delete photos[k]; } // an older picture of the same wallpaper
    const c = Object.assign(document.createElement('canvas'), { width: GW, height: GH }), g = c.getContext('2d'); g.filter = 'blur(5.6px) saturate(1.45)'; photo(at).then(i => cover(g, i, GW + 40, GH + 40)); return c;
  })(); };
  const lineUp = () => { // in the demo the glass lies exactly over the picture behind it; in the app it fills the window
    if (Host.app) {
      const max = innerWidth >= screen.availWidth && innerHeight >= screen.availHeight - 1, b = $('[data-win=maximize]'); if (max === win.classList.contains('max')) return;
      win.classList.toggle('max', max); b.innerHTML = icon(max ? 'restore' : 'maximize', 14); return void b.setAttribute('aria-label', max ? 'Restore' : 'Maximize');
    }
    const r = win.getBoundingClientRect(), k = r.width / W; Object.assign(pics.style, { inset: 'auto', left: -r.left / k + 'px', top: -r.top / k + 'px', width: innerWidth / k + 'px', height: innerHeight / k + 'px' });
  };
  const picture = (wall, veil, still) => {
    win.style.setProperty('--veil', (veil ?? 60) + '%'); const at = Desk.src(wall); if (at === shown) return; shown = at;
    const el = glassOf(wall), old = [...pics.children].filter(x => x !== el); el.getAnimations().forEach(a => a.cancel()); pics.append(el);
    if (still || !old.length) old.forEach(x => x.remove()); else el.animate({ opacity: [0, 1] }, 240).finished.then(() => { if (shown === at) old.forEach(x => x.remove()); }, () => {});
  };
  const paint = (still = false) => {
    const l = App.look(), used = App.isActive(), n = App.changes().length, m = App.cost().diff.memory, live = App.active();
    for (const k of ['accent', 'on', 'ground', 'tint']) win.style.setProperty('--' + k, l[k]);
    win.classList.toggle('solid', !l.glass); picture(l.wall, l.veil, still); mini.update(l, still);
    $('.g-now-name').innerHTML = `<b>${esc(l.name)}</b>${l.variantName ? ', ' + l.variantName : ''}`;
    $('.g-now-state').innerHTML = used ? icon('check', 16) + 'In use now' : Object.keys(App.state.tunes).length ? 'Changed by you, not in use yet' : 'Not in use yet';
    const now = { colors: '<i></i>', bar: words.bar[l.bar], dock: words.dock[l.dock], windows: words.corners[l.corners], motion: words.motion[l.motion], wallpaper: esc(App.word('wall', l)), performance: m ? App.signed(m, ' MB') : 'Same', back: n ? `${n} change${n > 1 ? 's' : ''}` : '' };
    for (const b of $$('button', nav)) $('small', b).innerHTML = now[b.dataset.page] ?? '';
    { const set = $('.g-set-l', chips), ids = App.looks.map(x => x.id + x.name).join('|'); if (set.dataset.ids !== ids) { set.dataset.ids = ids; set.innerHTML = App.looks.map(x => chip(x, 'look')).join(''); } }
    for (const r of $$('input', chips)) { // the looks as small pictures, with a hint of where each one puts its bar
      const { look, variant } = r.dataset, x = look ? App.look(look) : DATA.looks[0].variants.find(v => v.id === variant), at = Desk.src(x.wall), sign = r.nextElementSibling, on = look ? look === live.id : live.id === 'monolith' && variant === live.variant;
      r.checked = look ? look === l.id : variant === l.variant; sign.className = look ? 'has-' + x.bar : '';
      const c = sign.firstChild; if (c.dataset.wall !== at) { c.dataset.wall = at; c.width = 96; photo(at).then(i => { if (c.dataset.wall === at) cover(c.getContext('2d'), i, 96, 60); }); } // drawn small and smooth: a CSS background this small looks noisy
      r.parentNode.lastChild.innerHTML = esc(x.name) + (on ? '<span class="sr">, in use now</span>' : ''); $('b', r.parentNode)?.remove(); if (on && look) sign.insertAdjacentHTML('afterend', `<b>${icon('check', 11)}</b>`);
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
      : `<dl class="g-facts"><dt>Bar</dt><dd>${words.bar[l.bar]}</dd><dt>Dock</dt><dd>${words.dock[l.dock]}</dd><dt>Picture</dt><dd>${esc(App.word('wall', l))}</dd></dl>`;
    return `<article class="g-hero" data-row="${l.id}"><div data-keep="g-pic" data-desk="now" aria-hidden="true"></div>
        <div class="g-hero-text"><h2>${esc(l.name)}</h2><p class="g-hero-line">${l.line}</p>${middle}
        <div class="g-hero-do">${App.isActive() ? `${badge}In use now` : useBtn()}${resetBtn()}</div><p class="g-hero-cost">${p.line}</p></div></article>
      <div class="g-looks">${App.looks.filter(x => x.id !== l.id).map(({ id }) => { const o = App.look(id), c = price(o); return `<button class="g-look" data-look="${id}" data-row="${id}" data-f="look-${id}"><span class="g-thumb" aria-hidden="true"><span data-keep="g-shrink" data-desk="${id}"></span></span>
        <span class="g-look-text"><b>${esc(o.name)}${live.id === id ? `<em>${icon('check', 14)}In use now</em>` : ''}</b><span>${o.line}</span></span><span class="g-look-cost"><b>${c.big}</b><span>${c.small}</span></span></button>`; }).join('')}</div>`;
  };
  const PARTS = () => Object.entries(DATA.parts).filter(([id]) => id !== 'wallpaper' || DATA.pc.engine), FROM = 'Measured on the PC this app was made on. Measure again for yours.';
  const perfPage = () => {
    const c = price(App.look()), list = Object.entries(KINDS).map(([k, [n, u]]) => [k, `${n}<em>${c.diff[k] ? App.signed(c.diff[k], u) : 'same'}</em>`]);
    const seg = `<div class="g-seg" role="radiogroup" aria-labelledby="n-kinds">${list.map(([k, t]) => `<button role="radio" data-kind="${k}" data-f="kind-${k}">${t}</button>`).join('')}<div class="g-seg-on" aria-hidden="true">${list.map(o => `<span>${o[1]}</span>`).join('')}</div></div>`;
    const parts = [...PARTS().map(([id, p]) => [id, PART_ICON[id], p.name, p.does, p.from === 'goal' ? 'A goal, not measured yet' : cap(p.from)]), ['total', kind, 'Together', 'All parts above', '']];
    return row('kinds', 'info', c.any ? c.small : c.big, c.line, seg) + `<div class="g-parts"><div class="g-legend"><span><i class="g-was"></i>Your Windows</span><span><i class="g-will"></i>With this look</span><p role="status"></p></div>
      ${parts.map(([id, ico, name, does, from]) => `<div class="g-part" data-row="${id}"><span class="g-row-ico">${icon(ico)}</span><div><h2>${name}</h2><p>${does}</p></div><div class="g-bars"><span></span><i class="g-was"></i><span></span><i class="g-will"></i></div>${from ? `<p class="g-from">${from}</p>` : '<strong></strong>'}</div>`).join('')}</div>`;
  };
  const perf = () => {
    const c = App.cost(), mine = App.cost(App.own()).parts, [, unit] = KINDS[kind], n = App.state.measuring, all = PARTS(), max = Math.max(c.with[kind], c.without[kind]) || 1, group = $('.g-seg', body);
    for (const b of $$('[role=radio]', group)) { const on = b.dataset.kind === kind; b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1; if (on) $('.g-seg-on', group).style.clipPath = `inset(4px ${group.clientWidth - b.offsetLeft - b.offsetWidth}px 4px ${b.offsetLeft}px round 6px)`; }
    $$('.g-part', body).forEach((el, i) => {
      const p = all[i]?.[1], a = p ? (mine.includes(p) ? p[kind] : 0) : c.without[kind], b = p ? (c.parts.includes(p) ? p[kind] : 0) : c.with[kind], wait = n > 0 && n <= (i + 1) * 8, [ta, tb] = $$('.g-bars span', el), [ba, bb] = $$('.g-bars i', el);
      el.classList.toggle('wait', wait); ta.textContent = wait ? '' : a + unit; tb.textContent = wait ? '' : b + unit; ba.style.setProperty('--to', wait ? 0 : a / max); bb.style.setProperty('--to', wait ? 0 : b / max);
      if (!p) { $('.g-row-ico', el).innerHTML = icon(kind); $('strong', el).textContent = wait ? '' : c.diff[kind] ? App.signed(c.diff[kind], unit) : 'No change'; }
    });
    const b = $('[data-do=measure]'); if (b) { b.disabled = n > 0; b.textContent = n ? 'Measuring' : 'Measure again'; }
    $('.g-legend p', body).textContent = Host.app
      ? n ? 'Measuring. This takes 10 seconds.' : measured ? `Measured at ${measured}.${App.state.window ? ` This window needs ${App.state.window.memory} MB more, only while it is open.` : ''}` : FROM
      : n ? 'Example. The real one takes 10 seconds.' : measured ? `Example, measured at ${measured}` : FROM;
  };
  const backPage = () => {
    const list = App.changes(), val = (v, c) => c.color ? `<i style="--c:${v}"></i><span class="sr">${v}</span>` : `<b>${esc(v)}</b>`, off = waiting ? 'disabled' : '';
    if (!list.length && App.state.changes.length && !App.state.practice) return `${row('all', 'info', 'Not everything is back yet.', `Still changed: ${esc(App.state.changes.map(c => c.label).join(', '))}.`, `<button class="g-btn" data-do="all" data-f="all" ${off}>Try again</button>`)}${App.state.refused.length ? `<p class="g-refused">${icon('info', 18)}Windows did not accept: ${esc(App.state.refused.join(', '))}.</p>` : ''}`;
    if (!list.length) return `${row('all', 'check', 'Nothing to put back.', 'This is your own Windows.', '')}<div class="g-view" aria-hidden="true"><div data-keep="g-full" data-desk="active"></div></div>`;
    return `<div class="g-home" data-row="all"><div class="g-thumb" aria-hidden="true"><div data-keep="g-shrink" data-desk="mywindows"></div></div><div><h2>${own.name}</h2><p>${own.line}</p></div><button class="g-btn" data-do="all" data-f="all" ${off}>Put everything back</button></div>
      <div class="g-list">${App.state.refused.length ? `<p class="g-refused">${icon('info', 18)}Windows did not accept: ${esc(App.state.refused.join(', '))}.</p>` : ''}${list.map(c => row(c.key, c.icon, c.name, `<span class="g-pair"><span>Now ${val(c.to, c)}</span><span>Before ${val(c.from, c)}</span></span>`, `<button class="g-btn" data-back="${c.key}" data-f="back-${c.key}" aria-label="Put back: ${c.name}" ${off}>Put back</button>`)).join('')}${App.state.changes.length ? `<button class="g-more" data-do="details" data-f="details" aria-expanded="${details}">${icon(details ? 'up' : 'down', 16)}${details ? 'Hide the list' : `Show the ${App.state.changes.length} Windows settings this app has changed`}</button>${details ? `<table class="g-table"><tr><th>In Windows</th><th>Before</th><th>Now</th></tr>${App.state.changes.map(c => `<tr><td>${esc(c.label)}</td><td>${esc(c.was)}</td><td>${esc(c.now)}</td></tr>`).join('')}</table>` : ''}` : ''}</div>`;
  };

  const key = text => text ? text.split('+').map(n => `<kbd>${esc(n)}</kbd>`).join('') : '<span class="g-off">Off</span>', keyOf = name => App.state.app[name + 'Key'] ?? App.state.app.flyKeys, taken = name => App.state.app.taken.some(t => t === keyOf(name));
  const canvasPage = () => `<div class="g-list">
    ${row('endless', 'canvas', 'A desktop without edges', App.state.app.endless ? 'Drag the empty desktop to move around. Turn the wheel on it to look from further away. A click on a window brings you there.' : 'Off: the desktop is as large as your screen, as always.', sw('endless', App.state.app.endless))}
    ${row('beside', 'window', 'New windows lie next to the others', App.state.app.beside ? 'The others make room. Off: they open on top, as Windows does it.' : 'Off: new windows open on top of the others, as Windows does it.', sw('beside', App.state.app.beside))}
    ${row('open', 'canvas', 'Show all windows', 'Every screen shows all its windows at once. A double click on the empty desktop does the same. Esc brings you back.', `<div class="g-keys-end">${key(App.state.app.canvasKey)}<button class="g-btn" data-do="canvas" data-f="canvas" ${App.canvas ? '' : 'disabled'}>Show them</button></div>`)}
    ${row('fly', 'motion', 'Fly to the next window', 'Straight to the window that lies in this direction.', `<div class="g-keys-end">${key(App.state.app.flyKeys + (App.state.app.flyKeys ? '+an arrow' : ''))}</div>`)}</div>
    <div class="g-view g-space" aria-hidden="true"><div data-keep="g-full" data-desk="now"></div></div>`;
  /* ---------- this app ---------- */
  const sw = (name, on) => `<button class="m-switch g-switch" role="switch" data-app="${name}" data-f="sw-${name}" aria-checked="${on}" aria-labelledby="n-${name}"><span class="m-knob"><i>${icon('check', 14)}</i></span></button>`;
  const keyRow = (name, ico, title, line) => row('key-' + name, ico, title, taken(name) ? 'Another program uses these keys already. Choose others.' : line, `<div class="g-keys-end">${recording === name ? '<span class="g-press">Press the new keys</span>' : key(keyOf(name) + (name === 'fly' && keyOf(name) ? '+an arrow' : ''))}<button class="g-btn" data-key-for="${name}" data-f="key-${name}">${recording === name ? 'Cancel' : 'Change'}</button></div>`);
  const appPage = () => {
    const a = App.state.app; return `<div class="g-list">
      ${row('real', 'monitor', 'Change Windows for real', a.real ? 'Every old value is saved first. Off: Windows goes back, only bar, dock and launcher stay.' : 'Practice mode: only bar, dock and launcher are real. On: colors, wallpaper, taskbar and windows too.', sw('real', a.real))}
      ${row('autostart', 'power', 'Start with Windows', 'Bar and dock are there when you sign in.', sw('autostart', a.autostart))}
      ${row('space', 'bar', 'Its own place for the bar', 'Maximized windows end below the bar. Off: they cover it.', sw('space', a.space))}
      ${keyRow('launcher', 'search', 'Open the launcher', 'Find programs, settings, files and emoji.')}
      ${keyRow('canvas', 'canvas', 'Show all windows', 'Every open window as a live picture.')}
      ${keyRow('fly', 'motion', 'Fly to the next window', 'These keys together with an arrow.')}
      ${row('point', 'clock', 'Windows restore point', 'One more safety net, from Windows itself. It asks for an administrator.', `<button class="g-btn" data-do="point" data-f="point" ${App.restorePoint && waiting !== 'point' ? '' : 'disabled'}>${waiting === 'point' ? 'One moment' : 'Make one'}</button>`)}
      ${row('report', 'file', 'Something went wrong?', 'A report of what the app did and why it failed, to paste in the chat. No window titles, nothing you type.', `<div class="g-keys-end">${key(a.reportKey)}<button class="g-btn" data-do="report" data-f="report" ${App.report && waiting !== 'report' ? '' : 'disabled'}>${waiting === 'report' ? 'One moment' : 'Copy report'}</button></div>`)}
      ${row('bye', 'leave', 'Say goodbye', 'Your own Windows returns. Then you can delete the folder of the app.', `<div class="g-keys-end"><button class="g-btn" data-do="folder" data-f="folder" ${App.openFolder ? '' : 'disabled'}>Open folder</button><button class="g-btn" data-do="bye" data-f="bye">Put everything back</button></div>`)}
      <p class="g-foot">Jarvis Desktop ${esc(a.version ?? '')}. Everything stays on this PC. The app itself never goes online.</p></div>`;
  };
  /** the little desk, seen from far away: the same two windows, five times, each at its own place */
  const spread = desk => {
    const front = $('.front', desk), [a, b] = [$('.term', front), $('.model', front)]; if (!a || !b) return;
    [[b, -45, -6], [a, -31, 34], [b, 34, 30], [a, 41, -29], [a, 0, 0]].forEach(([w, x, y]) => { const c = w.cloneNode(true); c.style.transform = `translate(calc(var(--u) * ${x * 19.2 + (w === a ? 240 : -365)}), calc(var(--u) * ${y * 10.8 + (w === a ? 60 : -50)})) scale(.34)`; front.append(c); });
    a.remove(); b.remove();
  };

  /* ---------- drawing ---------- */
  const lookFor = w => w === 'now' ? App.look() : w === 'active' ? App.active() : w === 'mywindows' ? App.own() : App.look(w);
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
    body.className = `g-body g-p-${page}`; body.innerHTML = { looks: looksPage, canvas: canvasPage, performance: perfPage, back: backPage, app: appPage }[page]();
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
  const index = () => [
    ...App.looks.map(l => ({ icon: 'monitor', name: l.name, line: l.line, page: 'looks', row: l.id })),
    ...DATA.looks[0].variants.map(v => ({ icon: 'monitor', name: v.name, line: 'Look: Monolith', page: 'looks', row: 'monolith', f: 'variant-' + v.id })),
    ...PAGES.filter(p => p && p.id !== 'looks').map(p => ({ icon: p.icon, name: p.name, line: p.line, page: p.id, row: { canvas: 'endless', performance: 'kinds', back: 'all', app: 'real' }[p.id] })),
    ...App.tunes.filter(t => t.name !== Stage.NAMES[t.part]).map(t => ({ icon: t.icon, name: t.name, line: t.line, page: t.part, key: t.key })),
    ...App.tunes.flatMap(t => (t.options ?? []).filter(o => o[0] !== 'auto').map(([value, name]) => ({ icon: t.icon, name, line: t.name, page: t.part, key: t.key, value }))),
    { icon: 'play', name: 'Animated wallpaper', line: DATA.pc.engine ? 'From your Wallpaper Engine.' : 'With Wallpaper Engine, from Steam.', page: 'wallpaper', key: 'wall', value: 'engine' },
    ...Object.entries(DATA.walls).map(([value, w]) => ({ icon: 'image', name: w.name, line: 'Wallpaper', page: 'wallpaper', key: 'wall', value })),
    ...PARTS().map(([id, p]) => ({ icon: PART_ICON[id], name: p.name, line: `${p.does}. What it costs.`, page: 'performance', row: id })),
    { icon: 'power', name: 'Start with Windows', line: 'Autostart', page: 'app', row: 'autostart' }, { icon: 'monitor', name: 'Practice mode', line: 'Change Windows for real, or only practice.', page: 'app', row: 'real' }, { icon: 'bar', name: 'Its own place for the bar', line: 'Maximized windows end below it.', page: 'app', row: 'space' },
    { icon: 'search', name: 'Hotkey of the launcher', line: 'Search and start programs', page: 'app', row: 'key-launcher' }, { icon: 'canvas', name: 'All windows', line: 'Everything that is open, as live pictures.', page: 'canvas', row: 'open' }, { icon: 'window', name: 'New windows', line: 'Next to the others, or on top.', page: 'canvas', row: 'beside' }, { icon: 'canvas', name: 'Hotkey for all windows', line: 'The view of all windows', page: 'app', row: 'key-canvas' }, { icon: 'clock', name: 'Restore point', line: 'A safety net from Windows itself.', page: 'app', row: 'point' }, { icon: 'file', name: 'Copy a report', line: 'When something went wrong: error, problem, log.', page: 'app', row: 'report' }, { icon: 'leave', name: 'Remove this app', line: 'Say goodbye', page: 'app', row: 'bye' },
    { icon: 'undo', name: 'Put everything back', line: 'Your desktop as it was before this app.', page: 'back', row: 'all' },
    { icon: 'clock', name: 'Undo the last change', line: 'One step back.', page: 'back', row: 'undo' }
  ];
  const find = text => {
    const wanted = text.trim().toLowerCase().split(/\s+/).filter(Boolean), safe = esc;
    const rank = x => { const n = x.name.toLowerCase(), l = x.line.toLowerCase(), all = wanted.join(' '); if (!wanted.every(w => `${n} ${l}`.includes(w))) return 9; return n === all ? 0 : n.startsWith(all) ? 1 : n.includes(' ' + wanted[0]) || n.startsWith(wanted[0]) ? 2 : n.includes(wanted[0]) ? 3 : l.startsWith(wanted[0]) ? 4 : 5; };
    const lit = s => { const at = wanted.map(w => [s.toLowerCase().indexOf(w), w.length]).filter(a => a[0] >= 0).sort((a, b) => a[0] - b[0])[0]; return at ? `${esc(s.slice(0, at[0]))}<mark>${esc(s.slice(at[0], at[0] + at[1]))}</mark>${esc(s.slice(at[0] + at[1]))}` : esc(s); };
    const cut = s => { const at = Math.min(...wanted.map(w => s.toLowerCase().indexOf(w)).filter(i => i >= 0)); return at > 22 && at < Infinity ? '… ' + s.slice(s.lastIndexOf(' ', at - 8) + 1) : s; }; // keeps the found word in sight
    hits = wanted.length ? index().map(x => [rank(x), x]).filter(h => h[0] < 9).sort((a, b) => a[0] - b[0]).map(h => h[1]) : []; hit = 0;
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
  /** A question in the middle of the window. "buttons" = [[text, what to do, main?]]. Esc and a click beside it close it. */
  let asking = null, from = null;
  const question = (title, line, inside, buttons, field) => {
    asking = buttons; from = document.activeElement; $('h2', box).textContent = title; $('p', box).textContent = line; $('.g-ask-in', box).innerHTML = inside ?? '';
    $('.g-ask-do', box).innerHTML = buttons.map(([text, , main], i) => `<button type="${main ? 'submit' : 'button'}" class="g-btn${main ? ' g-main' : ''}" data-ask="${i}">${text}</button>`).join(''); box.inert = false; panel.inert = true; box.classList.add('open'); (field ? $('input', box) : $('.g-main', box) ?? $('button', box)).focus();
  };
  const answer = i => { if (!asking) return; const [, what] = asking[i] ?? [], text = $('input', box)?.value.trim() ?? ''; if (what && $('input', box) && !text && asking[i][2]) return $('input', box).focus(); asking = null; box.classList.remove('open'); box.inert = true; panel.inert = false; from?.focus?.({ preventScroll: true }); what?.(text); };
  box.addEventListener('submit', e => { e.preventDefault(); answer(asking.findIndex(b => b[2])); });
  box.addEventListener('pointerdown', e => { if (e.target === box) answer(-1); });
  const planned = () => { const el = $('.g-plan', box); if (el) el.innerHTML = App.state.plan ? App.state.plan.map(c => `<li><b>${esc(c.label)}</b><span>${esc(c.was)} → ${esc(c.now)}</span></li>`).join('') || '<li>Nothing in the settings of Windows.</li>' : '<li>One moment, the list is being made.</li>'; };
  const consent = () => {
    App.state.plan = null; App.plan(); const l = App.look(), bars = l.bar !== 'taskbar';
    question('Change Windows for real?', 'The old values are saved first. You can go back at any time, also without this app.', `<ul class="g-plan"></ul>${bars ? '<p>Bar, dock and launcher appear, and the app starts with Windows. You can switch that off on the page “This app”.</p>' : ''}`,
      [['Only practice', () => { practiced = true; ask('use', () => App.apply()); }], ['Change Windows', () => ask('use', () => App.apply(true)), true]]); planned();
  };
  const DO = {
    use() { if (App.isActive()) return; if (App.plan && !App.state.app.real && !practiced && App.look().id !== 'mywindows') return consent(); ask('use', () => App.apply()); },
    keep: () => ask('keep', () => App.keep()), revert() { asked = true; ask('revert', () => App.revert()); }, reset: () => App.resetTunes(), measure: () => App.measure(), canvas: () => App.canvas?.(),
    save: () => question('Save as my look', 'It appears in the list of looks. You can change or delete it later.', '<input type="text" maxlength="30" placeholder="A name, for example Evening" spellcheck="false" autocomplete="off" aria-label="Name">', [['Cancel'], ['Save', name => App.saveLook(name), true]], true),
    drop() { const l = App.look(); question(`Delete “${l.name}”?`, App.state.active.id === l.id ? 'Your desktop stays as it is. Only the entry in the list goes away.' : 'Only this entry in the list goes away.', '', [['Cancel'], ['Delete', () => { App.deleteLook(l.id); say(`“${l.name}” is deleted.`); }, true]]); },
    details() { details = !details; draw(); }, point() { waiting = 'point'; draw(); App.restorePoint(); }, report() { waiting = 'report'; draw(); App.report(); }, folder: () => App.openFolder?.(),
    bye: () => question('Put everything back?', 'Your own Windows returns now, and the app no longer starts with it. Your saved looks and pictures stay until you delete them.', '', [['Cancel'], ['Put everything back', () => { note = 'Everything is back. You can close the app and delete its folder.'; ask('undo', () => (App.goodbye ?? App.putAllBack)()); }, true]]),
    undo() { note = 'Undone.'; ask('undo', () => App.undoLast()); }, all() { note = 'Everything is back. This is your own Windows.'; ask('undo', () => App.putAllBack()); }, clear() { field.value = ''; find(''); field.focus(); }
  };
  const record = name => { recording = recording === name ? '' : name; App.sleepKeys?.(!!recording); draw(); if (recording) $(`[data-key-for=${recording}]`)?.focus(); };
  /** the keys the user presses for a new hotkey, in the words of the app: Ctrl+Alt+J */
  const heard = e => {
    if (e.key === 'Escape' && !e.ctrlKey && !e.altKey && !e.metaKey) return record(recording); const mods = [e.ctrlKey && 'Ctrl', e.altKey && 'Alt', e.shiftKey && 'Shift', e.metaKey && 'Win'].filter(Boolean), arrow = e.key.startsWith('Arrow');
    const k = /^Key[A-Z]$/.test(e.code) ? e.code[3] : /^Digit\d$/.test(e.code) ? e.code[5] : /^F\d{1,2}$/.test(e.key) ? e.key : { Space: 'Space', Tab: 'Tab', Home: 'Home', End: 'End', PageUp: 'PageUp', PageDown: 'PageDown', Insert: 'Insert', Delete: 'Delete', ArrowLeft: 'Left', ArrowRight: 'Right', ArrowUp: 'Up', ArrowDown: 'Down' }[e.code];
    if (!k || !mods.some(m => m !== 'Shift') || (recording === 'fly') !== arrow) return; const name = recording; recording = ''; App.setKey(name, [...mods, ...(arrow ? [] : [k])].join('+'));
  };
  win.addEventListener('click', e => {
    const b = e.target.closest('button, [data-hit]'); if (!b || b.disabled || b.closest('.g-map')) return;
    const d = b.dataset; if (b.closest('.g-ask')) { if (b.type !== 'submit') answer(+d.ask); return; }
    if (d.keyFor) return record(d.keyFor); if (d.app) { const on = b.getAttribute('aria-checked') !== 'true'; b.setAttribute('aria-checked', on); return d.app === 'real' ? App.setReal(on) : App.setSwitch(d.app, on); }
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
    if (recording) { e.preventDefault(); if (!['Control', 'Shift', 'Alt', 'Meta'].includes(e.key)) heard(e); return; }
    if (asking) { win.classList.add('g-keys'); if (e.key === 'Escape') { e.preventDefault(); answer(-1); } else if (e.key === 'Tab') { e.preventDefault(); const all = $$('input, button', box), n = all.indexOf(document.activeElement); all[(n + (e.shiftKey ? -1 : 1) + all.length) % all.length].focus(); } return; }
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
    if (why === 'measure') { if (App.state.measuring) { if (page === 'performance') perf(); return; } measured = Desk.time(); paint(true); if (page === 'performance') draw(); return; } // new numbers: everywhere where one stands
    if (why === 'plan') return planned(); if (why === 'picking') return say('Reading the colors of your picture.'); if (why === 'picked') return; if (why === 'engineOpen') return say('Wallpaper Engine opens. The first time can take a minute or two.'); if (why === 'enginePage') return say('Its page on Steam is open in your browser.'); if (why === 'engineFail') return say('Wallpaper Engine could not be opened.'); if (why === 'noPicture') return say('This picture could not be read.'); if (why === 'tooSmall') return say('This picture is too small for a desktop.'); if (why === 'restoring') return say('Windows is asking for an administrator.');
    waiting = ''; for (const b of $$('.g-btn', keep)) b.disabled = false;
    if (['select', 'variant'].includes(why) && point && !calm.matches && document.startViewTransition) drop(point, () => redraw(true)); else redraw();
    fold(App.state.keepLeft > 0);
    if (why === 'keep') say('Kept. You can still go back at any time.');
    if (why === 'revert') { say(asked ? 'Your old look is back.' : 'Time was up. Your old look is back.'); asked = false; }
    if (why === 'undo') { say(note || 'Done.'); note = ''; }
    if (why === 'changed' && App.state.refused.length) say('Windows did not accept: ' + App.state.refused.join(', ') + '.');
    if (why === 'saved') { say('Saved. It is in the list of looks now.'); go('looks'); } if (why === 'added') say('Your picture is here, with its own colors.'); if (why === 'badKey') say('These keys cannot be used. Take Ctrl, Alt or Win, and one more key.'); if (why === 'refused') say('That did not work. Nothing was changed.');
    if (why === 'reported') say('The report is copied. Paste it in the chat with Ctrl+V.'); if (why === 'reportFailed') say('The report could not be copied. It is in the folder "reports" of the app.');
    if (why === 'restored') say('The restore point is there.'); if (why === 'restoreNo') say('No restore point was made.'); if (why === 'restoreOff') say('Windows made none. Its system protection is probably off on this PC.');
  });
  addEventListener('resize', lineUp);
  new ResizeObserver(() => { win.classList.add('g-still'); markNav(); if (page === 'performance') perf(); requestAnimationFrame(() => { if (!document.activeViewTransition) win.classList.remove('g-still'); }); }).observe(panel);
  // the clocks on the little desktops: once a minute, and only while somebody can see them
  let minute = 0; const clock = () => { clearTimeout(minute); if (document.hidden) return; for (const el of document.querySelectorAll('.d-time, .taskbar .d-date i:first-child')) if (el.textContent !== Desk.time()) el.textContent = Desk.time(); minute = setTimeout(clock, 60050 - Date.now() % 60000); };
  document.addEventListener('visibilitychange', clock); clock();
  lineUp(); paint(true); markNav(); draw(); if (App.state.keepLeft > 0) fold(true);
  for (const w of Object.keys(DATA.walls)) glassOf(w);
})();
