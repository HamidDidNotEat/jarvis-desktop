// The window: a list of names on the left, one page on the right. "Your desk" and its parts share one map (stage.js) that is never rebuilt.
// The window is made of the look you are preparing: its picture becomes the glass, its accent the color of everything that is on.
// Nothing here writes to App.state or trusts that a call works at once: a click only asks, App.on(...) draws.
(() => {
  'use strict';
  const W = 1180, H = 780, win = Host.app ? document.body.appendChild(Object.assign(document.createElement('main'), { id: 'appwin', className: 'real' })) : Shell.open({ width: W, height: H });
  const $ = (q, el = win) => el.querySelector(q), $$ = (q, el = win) => [...el.querySelectorAll(q)];
  const still = matchMedia('(prefers-reduced-motion: reduce)'), calm = { get matches() { return still.matches || DATA.pc.weak; } }, OUT = 'cubic-bezier(.23, 1, .32, 1)', { cap, autoName } = Stage;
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
    { id: 'screens', icon: 'monitor', name: 'Screens', line: 'Where bar and dock stand, and when they make room.' },
    { id: 'apps', icon: 'box', name: 'Apps in the dock', line: 'Which programs stand there, and in which order.' },
    { id: 'performance', icon: 'gauge', name: 'Performance', line: 'What this look costs, compared with your own Windows.' },
    { id: 'back', icon: 'undo', name: 'Go back', line: 'Everything that is different from your own Windows.' },
    { id: 'app', icon: 'gear', name: 'This app', line: 'Start with Windows, hotkeys, and how to say goodbye.' }
  ];
  const KINDS = { memory: ['Memory', ' MB'], cpu: ['Processor', '%'], card: ['Graphics card', '%'] }, PART_ICON = { bars: 'dock', app: 'sliders', wallpaper: 'image', windows: 'window' };
  const onMap = (id = page) => id === 'desk' || Stage.PARTS.includes(id);
  let page = 'looks', kind = 'memory', point = null, drops = 0, asked = false, foldedAt = 0, saidAt = 0, askedAt = 0, note = '', measured = '', waiting = '', shown = '', wasUsed = null, hits = [], hit = 0, practiced = false, details = false, recording = '', wantApp = '';

  const chip = (l, kind) => `<label class="g-chip"><input class="sr" type="radio" name="g-${kind}" data-${kind}="${l.id}"><i><canvas width="96" height="60"></canvas></i><span class="g-tip">${esc(l.name)}</span></label>`;
  win.innerHTML = `
    <div class="g-shadow"></div>
    <div class="g-panel">
      <div class="g-glass" aria-hidden="true"><div class="g-pics"></div><div class="g-dark"></div></div>
      <div class="g-strip"></div>
      <header class="g-title"><span class="g-app">${icon('sliders', 18)}</span>Jarvis Desktop<p class="g-practice" hidden>Practice mode: no setting of Windows is changed</p></header>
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
      <div><h2 id="g-keep-h">Keep this look?</h2><p id="g-keep-p">Without an answer, your old look comes back.</p><p id="g-keep-q" class="g-exercise" hidden>Practice mode: no setting of Windows is changed.</p></div>
      <button class="g-btn" data-do="revert"><i class="g-fill"></i><span>Go back</span></button>
      <button class="g-btn g-main" data-do="keep">Keep it</button>
    </section>`;
  const panel = $('.g-panel'), pics = $('.g-pics'), pageEl = $('.g-page'), body = $('.g-body'), use = $('.g-use'), keep = $('.g-keep'), nav = $('.g-nav'), field = $('.g-search input'), found = $('.g-found'), left = $('.g-left'), fill = $('.g-fill'), rim = $('.g-rim'), chips = $('.g-chips'), headDo = $('.g-head-do'), box = $('.g-ask');
  const mini = Desk.mount($('#g-mini'), App.look());

  /* ---------- small helpers ---------- */
  const byKey = () => win.classList.contains('g-keys'), stage = Stage.mount($('.g-map'), { quick: byKey, moved: id => { if (onMap()) turn(id ?? 'desk'); }, open: id => go(id) });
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
    if (Host.app) win.style.setProperty('--corner', (App.state.practice ? 8 : live.corners) + 'px');                 // the corners Windows gives this window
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
  /** a few choices side by side, one of them is on */
  const pick = (name, list, value) => `<div class="g-pick" role="radiogroup" aria-labelledby="n-${name}">${list.map(([v, text]) => `<button role="radio" aria-checked="${v === value}" tabindex="${v === value ? 0 : -1}" data-pick="${name}" data-value="${v}" data-f="pick-${name}-${v}">${text}</button>`).join('')}</div>`;
  const canvasPage = () => { const a = App.state.app, far = { 100: 'Only at full size. From further away a click brings you to the window.', 75: 'Click, scroll and type in a window down to three quarters of its size.', 50: 'Click, scroll and type in a window down to half its size.', 25: 'Click, scroll and type in a window down to a quarter of its size.' }; return `<div class="g-list">
    ${row('endless', 'canvas', 'A desktop without edges', a.endless ? 'Drag the empty desktop to move around. Turn the wheel on it to look from further away.' : 'Off: the desktop is as large as your screen, as always.', sw('endless', a.endless))}
    ${row('range', 'search', 'Interaction range', far[a.range] ?? `Click, scroll and type in a window down to ${a.range}% of its size.`, pick('range', [[100, 'Off'], [75, '75%'], [50, '50%'], [25, '25%']], a.range))}
    ${row('beside', 'window', 'New windows lie next to the others', a.beside ? 'The others make room.' : 'Off: new windows open on top of the others, as Windows does it.', sw('beside', a.beside))}
    ${row('dots', 'launcher', 'Dots on the ground', a.dots ? 'You see them while the ground moves.' : 'Off: only the windows and the wallpaper.', sw('dots', a.dots))}
    ${row('icons', 'folder', 'Desktop icons move along', !DATA.pc.layer ? 'This version of Windows cannot do that.' : a.icons ? 'Recycle bin, folders and files lie on the ground too.' : 'Off: they stay where they are on the screen.', DATA.pc.layer ? sw('icons', a.icons) : '')}
    ${row('open', 'canvas', 'Show all windows', 'All of them at once. A double click on the empty desktop does the same.', `<div class="g-keys-end">${key(a.canvasKey)}<button class="g-btn" data-do="canvas" data-f="canvas" ${App.canvas ? '' : 'disabled'}>Show them</button></div>`)}
    ${row('fly', 'motion', 'Fly to the next window', 'Straight to the window that lies in this direction.', `<div class="g-keys-end">${key(a.flyKeys + (a.flyKeys ? '+an arrow' : ''))}</div>`)}</div>`; };

  /* ---------- screens: who has a bar and a dock, and when they are there ---------- */
  const has = (what, i) => { const on = App.state.app[what + 'On'], s = DATA.pc.screens[i]; return on === 'all' || (on === 'main' ? !!s.main : on.split(',').includes(String(i + 1))); };
  const putOn = (what, i) => { const all = DATA.pc.screens, on = all.map((_, n) => has(what, n) !== (n === i)); App.set(what + 'On', on.every(Boolean) ? 'all' : on.every((v, n) => v === !!all[n].main) ? 'main' : all.map((_, n) => n + 1).filter(n => on[n - 1]).join(',') || 'none'); };
  const screensPage = () => {
    const a = App.state.app, all = DATA.pc.screens, l = App.active(), none = { bar: l.bar === 'taskbar', dock: l.dock === 'none' }, side = l.dock === 'side', show = [['always', 'Always'], ['room', 'Makes room'], ['edge', 'At the edge']];
    const text = { bar: { always: 'Maximized windows end below it.', room: 'It leaves when a window needs the place. Hold the mouse at the upper edge to call it.', edge: 'Hidden. Hold the mouse at the upper edge for a moment, and it comes.' }, dock: { always: 'Maximized windows end next to it.', room: `It leaves when a window needs the place. Hold the mouse at the ${side ? 'left' : 'lower'} edge to call it.`, edge: `Hidden. Hold the mouse at the ${side ? 'left' : 'lower'} edge for a moment, and it comes.` } };
    const tall = Math.max(...all.map(s => s.height || 1440)), box = (s, i) => `<div class="g-screen" style="--w:${(s.width || 2560) / tall};--h:${(s.height || 1440) / tall}">${!none.bar && has('bar', i) ? `<i class="is-${l.bar}"></i>` : ''}${!none.dock && has('dock', i) ? `<i class="is-dock-${l.dock}"></i>` : ''}<b>${esc(s.name)}</b><div>${['bar', 'dock'].map(w => `<button class="g-on" role="switch" aria-checked="${has(w, i)}" data-on="${w}" data-i="${i}" data-f="on-${w}-${i}" aria-label="${cap(w)}, ${esc(s.name)}">${icon('check', 14)}${cap(w)}</button>`).join('')}</div></div>`;
    return `<div class="g-list"><div class="g-screens" data-row="map">${all.map(box).join('')}</div>${none.bar || none.dock ? `<p class="g-foot">The look in use has no ${[none.bar && 'bar', none.dock && 'dock'].filter(Boolean).join(' and no ')} of its own. Your choice counts for the next one that has.</p>` : ''}
      ${all.length > 1 ? row('together', 'canvas', 'One desktop over all screens', a.together ? 'All screens show the same ground. Windows glide from one to the other.' : 'Off: every screen has a ground of its own and moves alone.', sw('together', a.together)) : ''}
      ${row('barShow', 'bar', 'The bar', text.bar[a.barShow], pick('barShow', show, a.barShow))}${row('dockShow', 'dock', 'The dock', text.dock[a.dockShow], pick('dockShow', show, a.dockShow))}</div>`;
  };

  /* ---------- the apps in the dock ---------- */
  const appIcon = (a, host) => `<span class="g-ico"><b>${esc((a.name[0] ?? '?').toUpperCase())}</b>${a.icon && Host.app ? `<canvas data-icon="https://${host}.jarvis-desktop.example/${a.icon}"></canvas>` : ''}</span>`, low = t => t.toLowerCase();
  const moreApps = () => { const x = App.state.apps, mine = new Set(x.mine.map(a => low(a.target))), names = new Set(x.mine.map(a => low(a.name))), list = x.all.filter(a => !mine.has(low(a.target)) && !names.has(low(a.name)) && (!wantApp || low(a.name + ' ' + a.about).includes(low(wantApp)))).slice(0, 80); return list.map(a => `<button class="g-app-row" data-take="${esc(a.target)}" data-f="take-${esc(a.target)}" aria-label="Add ${esc(a.name)}">${appIcon(a, 'programs')}<span>${esc(a.name)}</span>${icon('plus', 16)}</button>`).join('') || `<p class="g-foot">${x.making ? 'One moment, the list of programs is being made.' : 'Nothing found.'}</p>`; };
  const appsPage = () => {
    const x = App.state.apps; if (!x) return '<p class="g-foot">One moment, the list is coming.</p>'; const n = x.mine.length;
    return `<div class="g-two"><section data-row="mine"><h2>In the dock</h2><div class="g-list" data-top="mine">${x.mine.map((a, i) => `<div class="g-app-row">${appIcon(a, 'dock')}<span>${esc(a.name)}</span><button data-move="${i}:-1" data-f="up-${i}" ${i ? '' : 'disabled'} aria-label="${esc(a.name)}: further to the front">${icon('up', 16)}</button><button data-move="${i}:1" data-f="down-${i}" ${i < n - 1 ? '' : 'disabled'} aria-label="${esc(a.name)}: further to the back">${icon('down', 16)}</button><button data-out="${i}" data-f="out-${i}" aria-label="Take ${esc(a.name)} out of the dock">${icon('minus', 16)}</button></div>`).join('') || '<p class="g-foot">Nothing yet. Open programs still appear while they run.</p>'}</div></section>
      <section data-row="more"><h2>Add a program</h2><input type="text" class="g-want" placeholder="Search programs" aria-label="Search programs" autocomplete="off" spellcheck="false" value="${esc(wantApp)}"><div class="g-list g-more-apps" data-top="more">${moreApps()}</div></section></div>`;
  };
  const putApps = list => App.setApps(list.map(a => a.target));
  /** The icon files are the raw points as Windows gives them: width, height, then blue, green, red and alpha, already multiplied. */
  const icons = {}, paintIcons = () => { for (const c of $$('canvas[data-icon]', body)) { const src = c.dataset.icon; (icons[src] ??= fetch(src).then(r => r.ok ? r.arrayBuffer() : Promise.reject()).then(b => { const v = new DataView(b), w = v.getInt32(0, true), h = v.getInt32(4, true), p = new Uint8ClampedArray(b.slice(8)); for (let i = 0; i < p.length; i += 4) { const a = p[i + 3] || 1, [x, y, z] = [p[i], p[i + 1], p[i + 2]]; p[i] = z * 255 / a; p[i + 1] = y * 255 / a; p[i + 2] = x * 255 / a; } return new ImageData(p, w, h); }).catch(() => { delete icons[src]; })).then(d => { if (!d) return; c.width = d.width; c.height = d.height; c.getContext('2d').putImageData(d, 0, 0); c.previousSibling.textContent = ''; }); } };
  /* ---------- this app ---------- */
  const sw = (name, on) => `<button class="m-switch g-switch" role="switch" data-app="${name}" data-f="sw-${name}" aria-checked="${on}" aria-labelledby="n-${name}"><span class="m-knob"><i>${icon('check', 14)}</i></span></button>`;
  const keyRow = (name, ico, title, line) => row('key-' + name, ico, title, taken(name) ? 'Another program uses these keys already. Choose others.' : line, `<div class="g-keys-end">${recording === name ? '<span class="g-press">Press the new keys</span>' : key(keyOf(name) + (name === 'fly' && keyOf(name) ? '+an arrow' : ''))}<button class="g-btn" data-key-for="${name}" data-f="key-${name}">${recording === name ? 'Cancel' : 'Change'}</button></div>`);
  const appPage = () => {
    const a = App.state.app; return `<div class="g-list">
      ${row('real', 'monitor', 'Change Windows for real', a.real ? 'Every old value is saved first. Off: Windows goes back, only bar, dock, launcher and endless desktop stay.' : 'Practice mode: only bar, dock, launcher and endless desktop. On: colors, wallpaper, taskbar and windows too.', sw('real', a.real))}
      ${row('autostart', 'power', 'Start with Windows', 'Bar and dock are there when you sign in.', sw('autostart', a.autostart))}
      ${row('icon', 'plus', 'Icon on the desktop', 'And in the Start menu. So you can always open this app.', sw('icon', a.icon))}
      ${keyRow('home', 'undo', 'My own Windows, at once', 'Puts everything back when something goes wrong. Works everywhere.')}
      ${keyRow('open', 'sliders', 'Open this app', 'From everywhere, also without bar and dock.')}
      ${keyRow('launcher', 'search', 'Open the launcher', 'Find programs, settings, files and emoji.')}
      ${keyRow('canvas', 'canvas', 'Show all windows', 'Every open window as a live picture.')}
      ${keyRow('fly', 'motion', 'Fly to the next window', 'These keys together with an arrow.')}
      ${keyRow('snap', 'image', 'Picture of the screens', 'Any part of them, also across two screens. It goes to the clipboard.')}
      ${row('point', 'clock', 'Windows restore point', 'One more safety net, from Windows itself. It asks for an administrator.', `<button class="g-btn" data-do="point" data-f="point" ${App.restorePoint && waiting !== 'point' ? '' : 'disabled'}>${waiting === 'point' ? 'One moment' : 'Make one'}</button>`)}
      ${row('report', 'file', 'Something went wrong?', 'A report of what the app did and why it failed, to paste in the chat. No window titles, nothing you type.', `<div class="g-keys-end">${key(a.reportKey)}<button class="g-btn" data-do="report" data-f="report" ${App.report && waiting !== 'report' ? '' : 'disabled'}>${waiting === 'report' ? 'One moment' : 'Copy report'}</button></div>`)}
      ${row('bye', 'leave', 'Say goodbye', 'Your own Windows returns. Then you can delete the folder of the app.', `<div class="g-keys-end"><button class="g-btn" data-do="folder" data-f="folder" ${App.openFolder ? '' : 'disabled'}>Open folder</button><button class="g-btn" data-do="bye" data-f="bye">Put everything back</button></div>`)}
      <p class="g-foot">Jarvis Desktop ${esc(a.version ?? '')}. Everything stays on this PC. The app itself never goes online.</p></div>`;
  };
  /* ---------- drawing ---------- */
  const lookFor = w => w === 'now' ? App.look() : w === 'active' ? App.active() : w === 'mywindows' ? App.own() : App.look(w);
  const HEAD = {
    performance: () => '<button class="g-btn" data-do="measure" data-f="measure">Measure again</button>',
    apps: () => App.state.apps?.own ? '<button class="g-btn" data-do="ownapps" data-f="ownapps">As in the Windows taskbar</button>' : '',
    back: () => { const h = App.state.history[0]; return h ? `<p>${h.title}<br><span>Last change, at ${h.time}</span></p><button class="g-btn" data-do="undo" data-f="undo" ${waiting ? 'disabled' : ''}>Undo</button>` : ''; }
  };
  const drawHead = () => {
    const p = PAGES.find(x => x?.id === page); pageEl.dataset.page = page;
    $('.g-head-ico').innerHTML = icon(p.icon, 26); $('.g-head h1').textContent = p.name; $('.g-head-text p').textContent = p.line;
    chips.hidden = !onMap(); headDo.dataset.row = page === 'back' ? 'undo' : ''; headDo.hidden = !HEAD[page]; headDo.innerHTML = HEAD[page]?.() ?? '';
  };
  const draw = () => holdFocus(pageEl, () => {
    drawHead(); body.hidden = onMap(); if (onMap()) return void (body.innerHTML = '');
    const top = $('.g-looks, .g-list', body)?.scrollTop ?? 0, tops = $$('[data-top]', body).map(e => [e.dataset.top, e.scrollTop]); unsay();
    body.className = `g-body g-p-${page}`; body.innerHTML = { looks: looksPage, canvas: canvasPage, screens: screensPage, apps: appsPage, performance: perfPage, back: backPage, app: appPage }[page]();
    for (const el of $$('[data-desk]', body)) Desk.mount(el, lookFor(el.dataset.desk));
    for (const [name, at] of tops) { const e = $(`[data-top="${name}"]`, body); if (e) e.scrollTop = at; } if (page === 'apps') paintIcons();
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
    page = id; if (onMap(from)) stage.leave(); markNav(); paint(); draw(); if (id === 'apps') App.askApps();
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
    ...PAGES.filter(p => p && p.id !== 'looks').map(p => ({ icon: p.icon, name: p.name, line: p.line, page: p.id, row: { canvas: 'endless', screens: 'map', apps: 'mine', performance: 'kinds', back: 'all', app: 'real' }[p.id] })),
    ...App.tunes.filter(t => t.name !== Stage.NAMES[t.part]).map(t => ({ icon: t.icon, name: t.name, line: t.line, page: t.part, key: t.key })),
    ...App.tunes.flatMap(t => (t.options ?? []).filter(o => o[0] !== 'auto').map(([value, name]) => ({ icon: t.icon, name, line: t.name, page: t.part, key: t.key, value }))),
    { icon: 'play', name: 'Animated wallpaper', line: DATA.pc.engine ? 'From your Wallpaper Engine.' : 'With Wallpaper Engine, from Steam.', page: 'wallpaper', key: 'wall', value: 'engine' },
    ...Object.entries(DATA.walls).map(([value, w]) => ({ icon: 'image', name: w.name, line: 'Wallpaper', page: 'wallpaper', key: 'wall', value })),
    ...PARTS().map(([id, p]) => ({ icon: PART_ICON[id], name: p.name, line: `${p.does}. What it costs.`, page: 'performance', row: id })),
    { icon: 'power', name: 'Start with Windows', line: 'Autostart', page: 'app', row: 'autostart' }, { icon: 'monitor', name: 'Practice mode', line: 'Change Windows for real, or only practice.', page: 'app', row: 'real' }, { icon: 'plus', name: 'Icon on the desktop', line: 'A shortcut to open this app.', page: 'app', row: 'icon' }, { icon: 'undo', name: 'Key for my own Windows', line: 'The emergency key, when something goes wrong.', page: 'app', row: 'key-home' }, { icon: 'sliders', name: 'Key to open this app', line: 'Hotkey, shortcut.', page: 'app', row: 'key-open' }, { icon: 'image', name: 'Picture of the screens', line: 'Screenshot, also across two screens.', page: 'app', row: 'key-snap' },
    { icon: 'search', name: 'Interaction range', line: 'Click and type in small windows, zoom.', page: 'canvas', row: 'range' }, { icon: 'launcher', name: 'Dots on the ground', line: 'The grid behind the windows.', page: 'canvas', row: 'dots' }, { icon: 'folder', name: 'Desktop icons move along', line: 'Or stay on the screen.', page: 'canvas', row: 'icons' },
    { icon: 'bar', name: 'Hide the bar', line: 'Always there, makes room, or only at the edge.', page: 'screens', row: 'barShow' }, { icon: 'dock', name: 'Hide the dock', line: 'Always there, makes room, or only at the edge.', page: 'screens', row: 'dockShow' }, { icon: 'monitor', name: 'Bar and dock on every screen', line: 'Choose the screens, second monitor.', page: 'screens', row: 'map' }, ...(DATA.pc.screens.length > 1 ? [{ icon: 'canvas', name: 'One desktop over all screens', line: 'Or each screen on its own.', page: 'screens', row: 'together' }] : []),
    { icon: 'plus', name: 'Add a program to the dock', line: 'Pin, take out, change the order.', page: 'apps', row: 'more' },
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
    undo() { note = 'Undone.'; ask('undo', () => App.undoLast()); }, ownapps: () => App.ownApps(), all() { note = 'Everything is back. This is your own Windows.'; ask('undo', () => App.putAllBack()); }, clear() { field.value = ''; find(''); field.focus(); }
  };
  const record = name => { recording = recording === name ? '' : name; App.sleepKeys?.(!!recording); draw(); if (recording) $(`[data-key-for=${recording}]`)?.focus(); };
  /** the keys the user presses for a new hotkey, in the words of the app: Ctrl+Alt+J */
  const heard = e => {
    if (e.key === 'Escape' && !e.ctrlKey && !e.altKey && !e.metaKey) return record(recording); const mods = [e.ctrlKey && 'Ctrl', e.altKey && 'Alt', e.shiftKey && 'Shift', e.metaKey && 'Win'].filter(Boolean), arrow = e.key.startsWith('Arrow');
    const k = /^Key[A-Z]$/.test(e.code) ? e.code[3] : /^Digit\d$/.test(e.code) ? e.code[5] : /^F\d{1,2}$/.test(e.key) ? e.key : { Space: 'Space', Tab: 'Tab', Home: 'Home', End: 'End', PageUp: 'PageUp', PageDown: 'PageDown', Insert: 'Insert', Delete: 'Delete', PrintScreen: 'PrintScreen', ArrowLeft: 'Left', ArrowRight: 'Right', ArrowUp: 'Up', ArrowDown: 'Down' }[e.code];
    if (!k || !mods.some(m => m !== 'Shift') || (recording === 'fly') !== arrow) return; const name = recording; recording = ''; App.setKey(name, [...mods, ...(arrow ? [] : [k])].join('+'));
  };
  win.addEventListener('click', e => {
    const b = e.target.closest('button, [data-hit]'); if (!b || b.disabled || b.closest('.g-map')) return;
    const d = b.dataset; if (b.closest('.g-ask')) { if (b.type !== 'submit') answer(+d.ask); return; }
    if (d.keyFor) return record(d.keyFor); if (d.app) { const on = b.getAttribute('aria-checked') !== 'true'; b.setAttribute('aria-checked', on); return d.app === 'real' ? App.setReal(on) : App.setSwitch(d.app, on); }
    if (d.do === 'keep' || d.do === 'revert') { if (performance.now() - foldedAt < 400) return; return DO[d.do](); } // a double click on "Use this look" must not answer the question
    if (d.pick) { const v = d.pick === 'range' ? +d.value : d.value; for (const o of $$(`[data-pick="${d.pick}"]`, body)) o.setAttribute('aria-checked', o === b); return App.set(d.pick, v); } if (d.on) return putOn(d.on, +d.i);
    if (d.take) { const a = App.state.apps.all.find(x => x.target === d.take); return a && putApps([...App.state.apps.mine, a]); } if (d.out) return putApps(App.state.apps.mine.filter((_, i) => i !== +d.out));
    if (d.move) { const [i, by] = d.move.split(':').map(Number), list = [...App.state.apps.mine], [a] = list.splice(i, 1); list.splice(i + by, 0, a); b.dataset.f = b.dataset.f.replace(/\d+/, i + by); return putApps(list); }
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
  body.addEventListener('input', e => { if (!e.target.matches('.g-want')) return; wantApp = e.target.value.trim(); const list = $('.g-more-apps', body); list.innerHTML = moreApps(); list.scrollTop = 0; paintIcons(); });

  /* ---------- info boxes: the mouse rests on something, and it is explained ---------- */
  const info = win.appendChild(Object.assign(document.createElement('div'), { className: 'g-info', id: 'g-info', role: 'tooltip' })); let soon = 0, about = null, from1 = [0, 0], shownAt = 0;
  const tipFor = el => {
    for (let e = el; e && e !== win; e = e.parentElement) { const d = e.dataset ?? {}; const names = [d.opt && (() => { const [k, i] = d.opt.split(':'), o = DATA.tunes.find(t => t.key === k)?.options?.[i]; return o && `opt:${k}:${o[0]}`; })(), d.pick && `pick:${d.pick}:${d.value}`, d.switch && 'switch:' + d.switch, d.do && 'do:' + d.do, d.page && 'page:' + d.page, d.row && 'row:' + d.row]; for (const n of names) if (n && TIPS[n]) return [e, TIPS[n]]; } return null;
  };
  const unsay = () => { clearTimeout(soon); soon = 0; if (about) { about.removeAttribute('aria-describedby'); about = null; shownAt = performance.now(); } info.classList.remove('on'); };
  const explain = ([el, text], x, y) => {
    unsay(); about = el; el.setAttribute('aria-describedby', 'g-info'); info.textContent = text; const r = win.getBoundingClientRect(), k = r.width / win.offsetWidth, w = info.offsetWidth, h = info.offsetHeight, px = (x - r.left) / k, py = (y - r.top) / k;
    info.style.left = Math.max(12, Math.min(win.offsetWidth - w - 12, px + 14)) + 'px'; info.style.top = (py + 24 + h > win.offsetHeight - 12 ? Math.max(12, py - h - 14) : py + 24) + 'px'; info.classList.add('on');
  };
  win.addEventListener('pointermove', e => {
    if (e.pointerType === 'touch' || e.buttons || recording || asking || win.classList.contains('folded')) return unsay(); const t = tipFor(e.target); if (about && t?.[0] === about) return; if (!t) return unsay();
    if (soon && Math.hypot(e.clientX - from1[0], e.clientY - from1[1]) < 6) return; unsay(); from1 = [e.clientX, e.clientY]; soon = setTimeout(() => explain(t, ...from1), performance.now() - shownAt < 400 ? 200 : 650);          // the second one comes sooner: somebody is reading
  });
  win.addEventListener('pointerleave', unsay); for (const what of ['pointerdown', 'wheel', 'keydown']) addEventListener(what, unsay, { capture: true, passive: true });
  win.addEventListener('focusin', e => { if (!byKey()) return; const t = tipFor(e.target); if (t) { const r = e.target.getBoundingClientRect(); soon = setTimeout(() => explain(t, r.left, r.bottom - 14), 900); } });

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
    if (why === 'apps') { if (page === 'apps') { drawHead(); draw(); } return; } if (why.startsWith('page:')) { const to = why.slice(5); if (PAGES.some(p => p?.id === to)) go(to, true); return; }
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
  lineUp(); paint(true); markNav(); draw(); if (App.state.keepLeft > 0) fold(true); { const to = location.hash.slice(1); if (PAGES.some(p => p?.id === to)) go(to, true); }
  for (const w of Object.keys(DATA.walls)) glassOf(w);
})();
