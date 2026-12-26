// Direction 2, "Glass": find it by name. A list of pages and a search on the left, rows with one control each on the right.
// The window itself is made of the look you are preparing: its picture becomes the glass, its accent the color of everything that is on.
(() => {
  const W = 1180, H = 780, win = Shell.open({ width: W, height: H });
  const $ = (q, el = win) => el.querySelector(q), $$ = (q, el = win) => [...el.querySelectorAll(q)];
  const calm = matchMedia('(prefers-reduced-motion: reduce)'), OUT = 'cubic-bezier(.23, 1, .32, 1)';
  const words = DATA.words, own = DATA.looks.find(l => l.id === 'mywindows'), tuneOf = Object.fromEntries(DATA.tunes.map(t => [t.key, t]));
  const cap = s => s[0].toUpperCase() + s.slice(1), title = l => l.variantName ? `${l.name}, ${l.variantName}` : l.name;
  const PAGES = [
    { id: 'looks', icon: 'monitor', name: 'Looks', line: 'How your whole Windows looks. Try one, you can always go back.' }, null,
    { id: 'colors', icon: 'palette', name: 'Colors', line: 'The accent color and the glass.' },
    { id: 'bar', icon: 'bar', name: 'Bar', line: 'A strip at the top of your screen, or the normal Windows taskbar.' },
    { id: 'dock', icon: 'dock', name: 'Dock', line: 'Where your apps sit on the screen.' },
    { id: 'windows', icon: 'window', name: 'Windows', line: 'The shape of every window you open.' },
    { id: 'motion', icon: 'motion', name: 'Motion', line: 'How much moves on your screen.' },
    { id: 'wallpaper', icon: 'image', name: 'Wallpaper', line: 'The picture behind everything.' }, null,
    { id: 'performance', icon: 'gauge', name: 'Performance', line: 'What this look costs, compared with your own Windows.' },
    { id: 'back', icon: 'undo', name: 'Go back', line: 'Everything that is different from your own Windows.' }
  ];
  const KINDS = { memory: ['Memory', ' MB'], cpu: ['Processor', '%'], card: ['Graphics card', '%'] }, PART_ICON = { seelen: 'dock', app: 'sliders', wallpaper: 'image', windows: 'window' };
  // How dark the glass has to be over each picture, so that white text stays readable on its brightest spot.
  const VEIL = { forest: 45, city: 40, grey: 46, saturn: 60, workbench: 40, lean: 40 };
  let page = 'looks', kind = 'memory', still = false, drops = 0, asked = false, foldedAt = 0, note = '', measured = '', mini = null, desks = [], hits = [], hit = 0, shown = '', wasUsed = null;

  win.innerHTML = `
    <div class="g-shadow"></div>
    <div class="g-panel">
      <div class="g-glass" aria-hidden="true"><div class="g-pics"></div><div class="g-dark"></div></div>
      <header class="g-title"><span class="g-app">${icon('sliders', 18)}</span>Jarvis Desktop</header>
      <p class="g-say" role="status"></p>
      ${Shell.buttons()}
      <aside class="g-rail">
        <div id="g-mini" data-keep="g-mini" aria-hidden="true"></div>
        <div class="g-now"><p class="g-now-name"></p><p class="g-now-state"></p></div>
        <div class="g-search"><input type="text" role="combobox" aria-expanded="false" aria-controls="g-found" aria-autocomplete="list" aria-label="Search settings" placeholder="Search settings" autocomplete="off" spellcheck="false">${icon('search', 18)}<button data-do="clear" aria-label="Clear the search">${icon('close', 16)}</button></div>
        <nav class="g-nav" aria-label="Pages"><div class="g-mark"></div>${PAGES.map(p => p ? `<button data-page="${p.id}">${icon(p.icon)}<span>${p.name}</span><small></small></button>` : '<hr>').join('')}</nav>
        <ul class="g-found" id="g-found" role="listbox" aria-label="Found settings"></ul>
      </aside>
      <section class="g-page"><header class="g-head"></header><div class="g-body"></div><footer class="g-use"></footer></section>
      <div class="g-rim"></div><div class="g-outline"></div>
    </div>
    <section class="g-keep" role="alertdialog" aria-labelledby="g-keep-h" aria-describedby="g-keep-p" inert>
      <b class="g-left" aria-hidden="true">15</b>
      <div><h2 id="g-keep-h">Keep this look?</h2><p id="g-keep-p">Without an answer, your old look comes back.</p></div>
      <button class="g-btn" data-do="revert"><i class="g-fill"></i><span>Go back</span></button>
      <button class="g-btn g-main" data-do="keep">Keep it</button>
    </section>`;
  const panel = $('.g-panel'), pics = $('.g-pics'), body = $('.g-body'), use = $('.g-use'), keep = $('.g-keep'), field = $('.g-search input'), found = $('.g-found'), left = $('.g-left'), fill = $('.g-fill'), rim = $('.g-rim');
  for (const l of DATA.looks) for (const w of l.variants ?? [l]) if (!['workbench', 'lean'].includes(w.wall)) new Image().src = Desk.pic(w.wall + '.jpg');

  /* ---------- small helpers ---------- */
  const byKey = () => win.classList.contains('g-keys');
  // The shared isActive() does not look at the picture. After "Put back" on the wallpaper it would still say "in use".
  const inUse = () => App.isActive() && App.active().wall === App.look().wall;
  const word = (t, l) => t.key === 'accent' ? (App.state.tunes.accent && t.options.find(o => o[0] === l.accent)?.[1]) || 'From the picture' : words[t.key][l[t.key]];
  const price = l => { const c = App.cost(l), m = c.diff.memory, any = m || c.diff.cpu || c.diff.card; return { ...c, any, big: m ? `${Math.abs(m)} MB ${m > 0 ? 'more' : 'less'}` : 'No extra cost', small: any ? c.verdict : 'Nothing extra runs', line: any ? c.line : 'Nothing extra runs.' }; };
  const whatChanges = () => {
    const a = App.active(), l = App.look(), d = [];
    if (a.wall !== l.wall) d.push(['wallpaper', words.wall[l.wall]]);
    for (const t of DATA.tunes) if (a[t.key] !== l[t.key]) d.push([t.name.toLowerCase(), word(t, l)]);
    if (!d.length) return 'Nothing on the screen changes.';
    const names = d.map(x => x[0]);
    return d.length > 2 ? `Changes ${names.slice(0, -1).join(', ')} and ${names.at(-1)}.` : d.map(([n, w]) => `${cap(n)}: ${w}`).join('. ') + '.';
  };
  const badge = `<span class="g-badge">${icon('check', 14)}</span>`, useBtn = '<button class="g-btn g-main" data-do="use" data-f="use">Use this look</button>';
  const resetBtn = () => Object.keys(App.state.tunes).length ? '<button class="g-btn" data-do="reset" data-f="reset">Reset changes</button>' : '';
  const say = (t, ms = 5200) => { const p = $('.g-say'); p.textContent = t; p.getAnimations().forEach(a => a.cancel()); p.animate([{ opacity: 0 }, { opacity: 1, offset: .03 }, { opacity: 1, offset: .94 }, { opacity: 0 }], ms); };
  // Redraws something without losing the place of the keyboard.
  const holdFocus = (el, f) => { const at = document.activeElement, id = at?.dataset?.f, had = el.contains(at); f(); if (had) ((id && $(`[data-f="${id}"]`, el)) || $('button:not([tabindex="-1"])', el) || $('.g-nav [aria-current]')).focus({ preventScroll: true }); };

  /* ---------- the glass and the rail ---------- */
  const lineUp = () => { const r = win.getBoundingClientRect(), k = r.width / W; Object.assign(pics.style, { left: -r.left / k + 'px', top: -r.top / k + 'px', width: innerWidth / k + 'px', height: innerHeight / k + 'px' }); pics.style.setProperty('--u', innerWidth / 1920 / k + 'px'); };
  const picture = l => {
    if (l.wall === shown) return; shown = l.wall; win.style.setProperty('--veil', VEIL[l.wall] + '%');
    const el = document.createElement('div'), old = [...pics.children]; el.className = `wall w-${l.wall}`;
    if (!['workbench', 'lean'].includes(l.wall)) el.style.backgroundImage = `url("${Desk.pic(l.wall + '.jpg')}")`;
    pics.append(el);
    if (still || !old.length) old.forEach(x => x.remove()); else el.animate({ opacity: [0, 1] }, 240).finished.then(() => old.forEach(x => x.remove()), () => {});
  };
  const paint = () => {
    const l = App.look(), used = inUse(), n = App.changes().length, m = App.cost().diff.memory;
    for (const k of ['accent', 'on', 'ground', 'tint']) win.style.setProperty('--' + k, l[k]);
    win.classList.toggle('solid', !l.glass); picture(l);
    if (still || !mini) mini = Desk.mount($('#g-mini'), l); else mini.update(l);
    $('.g-now-name').innerHTML = `<b>${l.name}</b>${l.variantName ? ', ' + l.variantName : ''}`;
    $('.g-now-state').innerHTML = used ? icon('check', 16) + 'In use now' : Object.keys(App.state.tunes).length ? 'Changed by you, not in use yet' : 'Not in use yet';
    const now = { colors: '<i></i>', bar: words.bar[l.bar], dock: words.dock[l.dock], windows: words.corners[l.corners], motion: words.motion[l.motion], wallpaper: words.moving[l.moving], performance: m ? App.signed(m, ' MB') : 'Same', back: n ? `${n} change${n > 1 ? 's' : ''}` : '' };
    for (const b of $$('.g-nav button')) $('small', b).innerHTML = now[b.dataset.page] ?? '';
    holdFocus(use, () => {
      use.style.display = page === 'looks' ? 'none' : ''; use.className = `g-use${used ? ' quiet' : ''}`;
      use.innerHTML = used ? `${badge}<p><b>${title(l)}</b> is in use now.</p>` : `<div><h2>${title(l)}</h2><p>${whatChanges()}</p></div>${resetBtn()}${useBtn}`;
    });
    if (wasUsed && !used && !byKey() && !calm.matches) use.animate({ opacity: [0, 1], transform: ['translateY(8px)', 'none'] }, { duration: 220, easing: OUT });
    wasUsed = used;
  };
  const markNav = () => { for (const b of $$('.g-nav button')) { const on = b.dataset.page === page; b.tabIndex = on ? 0 : -1; if (on) { b.setAttribute('aria-current', 'page'); $('.g-mark').style.transform = `translateY(${b.offsetTop}px)`; } else b.removeAttribute('aria-current'); } };

  /* ---------- controls ---------- */
  const radios = (list, attr = 'value') => list.map(([v, t]) => `<button role="radio" data-${attr}="${v}" data-value="${v}" data-f="${attr}-${v}">${t}</button>`).join('');
  const seg = (list, label, attr, key) => `<div class="g-seg" role="radiogroup" aria-labelledby="${label}"${key ? ` data-key="${key}"` : ''}>${radios(list, attr)}<div class="g-seg-on" aria-hidden="true">${list.map(o => `<span>${o[1]}</span>`).join('')}</div></div>`;
  const dots = t => {
    const base = App.look(); const look = DATA.looks.find(l => l.id === base.id), auto = (look.variants?.find(v => v.id === base.variant) ?? look).accent;
    return `<div class="g-dots" role="radiogroup" aria-labelledby="n-accent" data-key="accent"><output></output>${t.options.filter(o => o[0] !== auto).map(([v, name]) => `<button role="radio" data-value="${v}" data-f="accent-${v}" style="--c:${v === 'auto' ? auto : v}" aria-label="${name}" title="${name}"></button>`).join('')}</div>`;
  };
  const control = t => t.type === 'switch' ? `<button class="g-switch" role="switch" aria-labelledby="n-${t.key}" data-key="${t.key}" data-f="${t.key}"><i>${icon('check', 14)}</i></button>` : t.type === 'color' ? dots(t) : seg(t.options, 'n-' + t.key, 'value', t.key);
  const pick = (group, value) => {
    const all = $$('[role=radio]', group), b = all.find(x => x.dataset.value === String(value)) ?? all[0], on = $('.g-seg-on', group);
    for (const x of all) { x.setAttribute('aria-checked', x === b); x.tabIndex = x === b ? 0 : -1; }
    if (on) on.style.clipPath = `inset(4px ${group.clientWidth - b.offsetLeft - b.offsetWidth}px 4px ${b.offsetLeft}px round 6px)`;
    return b;
  };

  /* ---------- pages ---------- */
  const row = (id, ico, name, line, right, cls = '') => `<div class="g-row ${cls}" data-row="${id}"><span class="g-row-ico">${icon(ico)}</span><div><h2 id="n-${id}">${name}<i title="Changed by you"></i></h2><p>${line}</p></div>${right}</div>`;
  const fact = (id, ico, name, line, value) => row(id, ico, name, line, `<strong>${value}</strong>`, 'g-fact');
  const facts = {
    bar: () => { const p = DATA.parts.seelen, on = App.cost().parts.includes(p); return fact('needs', 'memory', 'Memory it needs', on ? `${p.name} draws the bar, the dock and the launcher. ${cap(p.from)}.` : 'With the Windows taskbar and no dock, nothing extra runs.', on ? `${p.memory} MB` : '0 MB'); },
    dock: () => facts.bar(),
    wallpaper: () => { const p = DATA.parts.wallpaper, l = App.look(); return fact('picture', 'monitor', 'Picture', 'It comes with the look. Choose another one under Looks.', words.wall[l.wall]) + fact('needs', 'card', 'What it needs', l.moving ? `${p.name} plays it. ${cap(p.from)}.` : 'A still picture needs nothing extra.', l.moving ? `${p.memory} MB, ${p.card}% of the graphics card` : '0 MB'); }
  };
  // Where the big preview looks: how close, and at which point of the screen (0 to 1).
  const VIEW = {
    colors: () => [1, .5, .5], windows: () => [1.6, .66, .4], motion: () => [1.12, .5, .5], wallpaper: () => [1, .5, .5],
    bar: l => ({ island: [1.6, .5, 0], strip: [1, .5, 0], corners: [1, .5, 0], taskbar: [1.6, .5, 1] })[l.bar],
    dock: l => ({ float: [1.6, .5, 1], side: [1.25, 0, 0], none: [1, .5, 1] })[l.dock]
  };
  const tunePage = part => `${DATA.tunes.filter(t => t.part === part).map(t => row(t.key, t.icon, t.name, t.line, control(t))).join('')}<div class="g-facts" style="display:contents"></div>
    <div class="g-stage" role="img" aria-label="Preview: ${PAGES.find(p => p?.id === part).name}"><div class="g-cam"><div data-keep="g-full" data-desk="now" aria-hidden="true"${['bar', 'dock', 'wallpaper'].includes(part) ? ' data-empty' : ''}></div></div>${part === 'motion' ? `<button class="g-btn" data-do="play">${icon('play', 16)}Show the motion</button>` : ''}</div>`;

  const looksPage = () => {
    const l = App.look(), p = price(l), a = App.active();
    const middle = l.variants
      ? `<div class="g-vars" role="radiogroup" aria-label="Color">${l.variants.map(v => { const on = v.id === l.variant; return `<button class="g-var" role="radio" aria-checked="${on}" tabindex="${on ? 0 : -1}" data-variant="${v.id}" data-f="variant-${v.id}"><span style='background-image:url("${Desk.pic(v.wall + '.jpg')}")'>${on ? badge : ''}</span>${v.name}</button>`; }).join('')}</div>`
      : `<dl class="g-facts-list"><dt>Bar</dt><dd>${words.bar[l.bar]}</dd><dt>Dock</dt><dd>${words.dock[l.dock]}</dd><dt>Corners</dt><dd>${words.corners[l.corners]}</dd></dl>`;
    return `<article class="g-hero" data-row="${l.id}"><div data-keep="g-pic" data-desk="now" aria-hidden="true"></div>
        <div class="g-hero-text"><h2>${l.name}</h2><p class="g-hero-line">${l.line}</p>${middle}
        <div class="g-hero-do">${inUse() ? `${badge}In use now` : useBtn}${resetBtn()}</div><p class="g-hero-cost">${p.line}</p></div></article>
      <div class="g-looks">${App.looks.filter(x => x.id !== l.id).map(({ id }) => { const o = App.look(id), c = price(o); return `<button class="g-look" data-look="${id}" data-row="${id}" data-f="look-${id}"><span class="g-thumb" aria-hidden="true"><span data-keep="g-shrink" data-desk="${id}"></span></span>
        <span class="g-look-text"><b>${o.name}${a.id === id ? `<em>${icon('check', 14)}In use now</em>` : ''}</b><span>${o.line}</span></span><span class="g-look-cost"><b>${c.big}</b><span>${c.small}</span></span></button>`; }).join('')}</div>`;
  };

  const perfPage = () => {
    const c = price(App.look()), parts = [...Object.entries(DATA.parts).map(([id, p]) => [id, PART_ICON[id], p.name, p.does, p.from === 'goal' ? 'A goal, not measured yet' : cap(p.from)]), ['total', kind, 'Together', 'All parts above', '']];
    return row('kinds', 'info', c.any ? c.small : c.big, c.line, seg(Object.entries(KINDS).map(([k, [n, u]]) => [k, `${n}<em>${c.diff[k] ? App.signed(c.diff[k], u) : 'same'}</em>`]), 'n-kinds', 'kind')) +
      `<div class="g-parts"><div class="g-legend"><span><i class="g-was"></i>Your Windows</span><span><i class="g-will"></i>With this look</span><p role="status"></p></div>
      ${parts.map(([id, ico, name, does, from]) => `<div class="g-part" data-row="${id}"><span class="g-row-ico">${icon(ico)}</span><div><h2>${name}</h2><p>${does}</p></div><div class="g-bars"><span></span><i class="g-was"></i><span></span><i class="g-will"></i></div>${from ? `<p class="g-from">${from}</p>` : '<strong></strong>'}</div>`).join('')}</div>`;
  };
  const perf = () => {
    const c = App.cost(), mine = App.cost(own).parts, [, unit] = KINDS[kind], n = App.state.measuring, all = Object.entries(DATA.parts), max = Math.max(c.with[kind], c.without[kind]) || 1;
    pick($('.g-seg', body), kind);
    $$('.g-part', body).forEach((el, i) => {
      const p = all[i]?.[1], a = p ? (mine.includes(p) ? p[kind] : 0) : c.without[kind], b = p ? (c.parts.includes(p) ? p[kind] : 0) : c.with[kind], wait = n > 0 && n <= (i + 1) * 8, [ta, tb] = $$('.g-bars span', el), [ba, bb] = $$('.g-bars i', el);
      el.classList.toggle('wait', wait);
      ta.textContent = wait ? '' : a + unit; tb.textContent = wait ? '' : b + unit; ba.style.setProperty('--to', wait ? 0 : a / max); bb.style.setProperty('--to', wait ? 0 : b / max);
      if (!p) $('.g-row-ico', el).innerHTML = icon(kind);
      if (!p) $('strong', el).textContent = wait ? '' : c.diff[kind] ? App.signed(c.diff[kind], unit) : 'No change';
    });
    const b = $('[data-do=measure]'); if (b) { b.disabled = n > 0; b.textContent = n ? 'Measuring' : 'Measure again'; }
    $('.g-legend p', body).textContent = n ? 'Example. The real one takes 30 to 60 seconds.' : measured ? `Example, measured at ${measured}` : 'Measured on 25 December 2026';
  };

  const backPage = () => {
    const list = App.changes(), val = (v, c) => c.color ? `<i style="--c:${v}"></i><span class="sr">${v}</span>` : `<b>${v}</b>`;
    if (!list.length) return `<div class="g-empty">${row('all', 'check', 'Nothing to put back.', 'This is your own Windows.', '', 'g-fact')}<div class="g-stage" role="img" aria-label="Preview: your own Windows"><div class="g-cam"><div data-keep="g-full" data-desk="active" aria-hidden="true"></div></div></div></div>`;
    return `<div class="g-home" data-row="all"><div class="g-thumb" aria-hidden="true"><div data-keep="g-shrink" data-desk="mywindows"></div></div><div><h2>${own.name}</h2><p>${own.line}</p></div><button class="g-btn" data-do="all" data-f="all">Put everything back</button></div>
      <div class="g-list">${list.map(c => row(c.key, c.icon, c.name, `<span class="g-pair"><span>Now ${val(c.to, c)}</span><span>Before ${val(c.from, c)}</span>${c.with ? '<span>The bar goes away with it.</span>' : ''}</span>`, `<button class="g-btn" data-back="${c.key}" data-f="back-${c.key}" aria-label="Put back: ${c.name}">Put back</button>`)).join('')}</div>`;
  };

  /* ---------- drawing ---------- */
  const lookFor = w => w === 'now' ? App.look() : w === 'active' ? App.active() : w === 'mywindows' ? { ...own } : App.look(w);
  const isTune = () => page in VIEW;
  const sync = () => {
    const l = App.look(), mine = App.state.tunes;
    if (page === 'performance') return perf();
    if (!isTune()) return;
    const [z, x, y] = VIEW[page](l); $('.g-cam', body).style.transform = `translate(${-x * (z - 1) * 100}%, ${-y * (z - 1) * 100}%) scale(${z})`;
    $('.g-stage', body).classList.toggle('still', !l.moving);
    for (const el of $$('[data-key]', body)) {
      const key = el.dataset.key;
      if (tuneOf[key].type === 'switch') { el.setAttribute('aria-checked', l[key]); continue; }
      const b = pick(el, key === 'accent' ? mine.accent ?? 'auto' : l[key]);
      if (key === 'accent') { $('output', el).textContent = b.title; for (const x of $$('button', el)) x.innerHTML = x === b ? icon('check', 18) : x.dataset.value === 'auto' ? icon('image', 18) : ''; }
    }
    for (const r of $$('.g-row', body)) r.classList.toggle('changed', r.dataset.row in mine);
    $('.g-facts', body).innerHTML = facts[page]?.() ?? '';
  };
  const HEAD = {
    performance: () => '<div class="g-head-do"><button class="g-btn" data-do="measure" data-f="measure">Measure again</button></div>',
    back: () => { const h = App.state.history[0]; return h ? `<div class="g-head-do" data-row="undo"><p>${h.title}<br><span>Last change, at ${h.time}</span></p><button class="g-btn" data-do="undo" data-f="undo">Undo</button></div>` : ''; }
  };
  const draw = () => holdFocus($('.g-page'), () => {
    const p = PAGES.find(x => x?.id === page);
    $('.g-head').innerHTML = `<span class="g-head-ico">${icon(p.icon, 26)}</span><div><h1>${p.name}</h1><p>${p.line}</p></div>${HEAD[page]?.() ?? ''}`;
    body.className = `g-body g-p-${page}`;
    body.innerHTML = { looks: looksPage, performance: perfPage, back: backPage }[page]?.() ?? tunePage(page);
    desks = $$('[data-desk]', body).map(el => ({ which: el.dataset.desk, desk: Desk.mount(el, lookFor(el.dataset.desk), { windows: !('empty' in el.dataset) }) }));
    sync();
  });
  const go = id => {
    if (id === page) return;
    page = id; markNav(); paint(); draw();
    if (!byKey() && !calm.matches) body.animate({ clipPath: ['inset(-8px -8px 100%)', 'inset(-8px)'], opacity: [.2, 1] }, { duration: 150, easing: 'ease-out' });
  };
  // Shows the chosen motion with the two example windows: they close and open again.
  const play = () => {
    const t = { soft: 340, quick: 130, off: 0 }[App.look().motion], shut = t * .7, hold = 380, all = shut + hold + t, gone = calm.matches ? 'none' : 'translateY(3%) scale(.92)';
    $$('.g-stage .win', body).forEach((w, i) => { w.getAnimations().forEach(a => a.cancel()); w.animate([{ opacity: 1, transform: 'none', easing: 'ease-in' }, { opacity: 0, transform: gone, offset: shut / all, easing: 'steps(1, end)' }, { opacity: 0, transform: gone, offset: (shut + hold) / all, easing: OUT }, { opacity: 1, transform: 'none' }], { duration: all, delay: i * 90 }); });
  };

  /* ---------- the drop of water: only for a look or color chosen with the mouse ---------- */
  const drop = (e, change) => {
    if (!e?.detail || calm.matches || !document.startViewTransition) return change();
    const r = win.getBoundingClientRect(), k = r.width / W, x = (e.clientX - r.left) / k, y = (e.clientY - r.top) / k, far = Math.hypot(Math.max(x, W - x), Math.max(y, H - y)), mine = ++drops, how = { duration: 300, easing: 'ease-out' };
    Object.assign(rim.style, { left: x - far + 'px', top: y - far + 'px', width: far * 2 + 'px', height: far * 2 + 'px' });
    const t = document.startViewTransition(() => { still = true; win.classList.add('g-still'); change(); still = false; });
    t.ready.then(() => {
      document.documentElement.animate({ clipPath: [`circle(0 at ${x}px ${y}px)`, `circle(${far}px at ${x}px ${y}px)`] }, { ...how, pseudoElement: '::view-transition-new(win)' });
      rim.animate({ transform: ['scale(0)', 'scale(1)'], opacity: [1, 1, .4] }, how);
    }, () => {});
    t.finished.finally(() => { if (mine === drops) win.classList.remove('g-still'); });
  };

  /* ---------- "Keep this look?": the window closes around the box ---------- */
  const fold = on => {
    win.classList.toggle('folded', on); panel.inert = on; keep.inert = !on; fill.getAnimations().forEach(a => a.cancel());
    if (on) {
      foldedAt = performance.now(); left.textContent = App.state.keepLeft;
      if (!calm.matches) fill.animate({ transform: ['scaleX(0)', 'scaleX(1)'] }, { duration: App.state.keepLeft * 1000, fill: 'forwards' });
      $('[data-do=keep]').focus({ preventScroll: true });
    } else ($$('[data-do=use]', panel).find(b => b.offsetParent) ?? $('.g-nav [aria-current]')).focus({ preventScroll: true });
  };

  /* ---------- search ---------- */
  const INDEX = [
    ...DATA.tunes.map(t => ({ icon: t.icon, name: t.name, line: t.line, more: (t.options ?? []).map(o => o[1]).join(', '), page: t.part, row: t.key })),
    ...DATA.looks.map(l => ({ icon: 'monitor', name: l.name, line: l.line, more: (l.variants ?? []).map(v => v.name).join(', '), page: 'looks', row: l.id })),
    { icon: 'monitor', name: 'Picture', line: 'The wallpaper that comes with the look.', page: 'wallpaper', row: 'picture' },
    { icon: 'gauge', name: 'Performance', line: 'What this look costs.', more: 'Memory, Processor, Graphics card', page: 'performance', row: 'kinds' },
    ...Object.entries(DATA.parts).map(([id, p]) => ({ icon: PART_ICON[id], name: p.name, line: `${p.does}. What it costs.`, page: 'performance', row: id })),
    { icon: 'undo', name: 'Put everything back', line: 'Your desktop as it was before this app.', page: 'back', row: 'all' },
    { icon: 'clock', name: 'Undo the last change', line: 'One step back.', page: 'back', row: 'undo' }
  ];
  const find = text => {
    const ask = text.trim().toLowerCase().split(/\s+/).filter(Boolean), safe = s => s.replace(/[&<>"]/g, c => `&#${c.charCodeAt(0)};`);
    const rank = x => { const n = x.name.toLowerCase(), m = (x.more ?? '').toLowerCase(), l = x.line.toLowerCase(); if (!ask.every(w => `${n} ${m} ${l}`.includes(w))) return 9; const w = ask[0]; return n.startsWith(w) ? 0 : n.includes(' ' + w) ? 1 : n.includes(w) ? 2 : m.includes(w) ? 3 : 4; };
    const lit = s => { const at = ask.map(w => [s.toLowerCase().indexOf(w), w.length]).filter(a => a[0] >= 0).sort((a, b) => a[0] - b[0])[0]; return at ? `${s.slice(0, at[0])}<mark>${s.slice(at[0], at[0] + at[1])}</mark>${s.slice(at[0] + at[1])}` : s; };
    const cut = s => { const at = Math.min(...ask.map(w => s.toLowerCase().indexOf(w)).filter(i => i >= 0)); return at > 26 && at < Infinity ? '… ' + s.slice(s.lastIndexOf(' ', at - 10) + 1) : s; }; // keeps the found word in sight
    hits = ask.length ? INDEX.map(x => [rank(x), x]).filter(h => h[0] < 9).sort((a, b) => a[0] - b[0]).map(h => h[1]) : []; hit = 0;
    $('.g-rail').classList.toggle('searching', ask.length > 0); field.setAttribute('aria-expanded', ask.length > 0);
    found.innerHTML = hits.length ? hits.map((x, i) => `<li role="option" id="g-hit-${i}" data-hit="${i}">${icon(x.icon)}<div style="min-width:0"><b>${lit(x.name)}</b><span>${lit(cut(rank(x) === 3 ? x.more : x.line))}</span></div></li>`).join('') : `<p>Nothing found for “${safe(text.trim())}”. Try “bar” or “color”.</p>`;
    aimHit(0);
  };
  const aimHit = d => { if (!hits.length) return field.removeAttribute('aria-activedescendant'); hit = (hit + d + hits.length) % hits.length; $$('li', found).forEach((li, i) => li.setAttribute('aria-selected', i === hit)); field.setAttribute('aria-activedescendant', 'g-hit-' + hit); if (d) $(`#g-hit-${hit}`).scrollIntoView({ block: 'nearest' }); };
  const jump = x => {
    field.value = ''; find(''); go(x.page);
    const r = $(`.g-page [data-row="${x.row}"]`); if (!r) return $('.g-nav [aria-current]').focus({ preventScroll: true });
    r.scrollIntoView({ block: 'nearest' }); r.classList.remove('g-flash'); void r.offsetWidth; r.classList.add('g-flash');
    (r.matches('button') ? r : $('button:not([tabindex="-1"]):not(:disabled)', r) ?? $('.g-nav [aria-current]')).focus({ preventScroll: true, focusVisible: byKey() });
  };

  /* ---------- what the buttons do ---------- */
  const DO = {
    use() {
      if (inUse()) return;
      if (App.isActive()) { const s = App.state; s.before = s.active; s.active = { id: 'mywindows', tunes: {} }; } // only the picture differs: help the shared apply() see it
      App.apply();
    },
    keep: () => App.keep(), revert() { asked = true; App.revert(); }, reset: () => App.resetTunes(), play, measure: () => App.measure(),
    undo() { note = 'Undone.'; App.undoLast(); }, all() { note = 'Everything is back. This is your own Windows.'; App.putAllBack(); }, clear() { field.value = ''; find(''); field.focus(); }
  };
  win.addEventListener('click', e => {
    const b = e.target.closest('button, [data-hit]'); if (!b || b.disabled) return;
    const d = b.dataset;
    if (d.do === 'keep' || d.do === 'revert') { if (performance.now() - foldedAt < 400) return; return DO[d.do](); } // a double click on "Use this look" must not answer the question
    if (d.page) go(d.page);
    else if (d.hit) jump(hits[d.hit]);
    else if (d.look) { drop(e, () => App.select(d.look)); if (!e.detail) ($$('[data-do=use]', body)[0] ?? $('.g-look', body)).focus(); }
    else if (d.variant) drop(e, () => App.setVariant(d.variant));
    else if (d.kind) { kind = d.kind; perf(); }
    else if (d.back) { note = `${tuneOf[d.back]?.name ?? (d.back === 'wall' ? 'Wallpaper' : 'Windows taskbar')}: put back.`; App.putBack(d.back); }
    else if (d.value) { const key = b.parentElement.dataset.key; App.tune(key, tuneOf[key].options.find(o => String(o[0]) === d.value)[0]); }
    else if (d.key) App.tune(d.key, !App.look()[d.key]);
    else DO[d.do]?.(e);
  });
  field.addEventListener('input', () => find(field.value));

  /* ---------- keyboard ---------- */
  addEventListener('pointerdown', () => win.classList.remove('g-keys'), true);
  addEventListener('keydown', e => {
    if (!['Control', 'Shift', 'Alt', 'Meta'].includes(e.key)) win.classList.add('g-keys');
    if (e.repeat && ['Enter', ' '].includes(e.key) && e.target.matches?.('button')) return e.preventDefault(); // a held key presses only once
    const typing = e.target === field, step = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[e.key], upDown = ['ArrowDown', 'ArrowUp'].includes(e.key), ctrl = e.ctrlKey || e.metaKey, key = e.key.toLowerCase();
    if (win.classList.contains('folded')) { if (e.key === 'Escape') { e.preventDefault(); DO.revert(); } else if (e.key === 'Tab') { e.preventDefault(); const [a, b] = $$('button', keep); (document.activeElement === b ? a : b).focus(); } return; }
    if ((ctrl && key === 'f') || (key === '/' && !typing)) { e.preventDefault(); field.focus(); field.select(); return; }
    if (ctrl && key === 'z' && !typing && App.state.history.length) { e.preventDefault(); return DO.undo(); }
    if (typing) {
      if (e.key === 'Escape') { e.preventDefault(); field.value = ''; find(''); }
      else if (upDown && hits.length) { e.preventDefault(); aimHit(step); }
      else if (upDown) { e.preventDefault(); $('.g-nav [aria-current]').focus(); }
      else if (e.key === 'Enter' && hits.length) { e.preventDefault(); jump(hits[hit]); }
      return;
    }
    if (!step) return;
    const list = e.target.matches?.('[role=radio]') ? $$('[role=radio]', e.target.closest('[role=radiogroup]')) : upDown && e.target.matches?.('[data-page]') ? $$('.g-nav button') : upDown && e.target.matches?.('.g-look') ? $$('.g-look') : null;
    if (!list) return;
    e.preventDefault(); const next = list[(list.indexOf(e.target) + step + list.length) % list.length]; next.focus(); if (!next.matches('.g-look')) next.click();
  });

  /* ---------- when something happened ---------- */
  App.on(why => {
    if (why === 'tick') { left.textContent = App.state.keepLeft; return; }
    if (why === 'measure') { if (!App.state.measuring) measured = Desk.time(); if (page === 'performance') perf(); return; }
    paint();
    if (why === 'tune' && isTune()) { for (const d of desks) d.desk.update(lookFor(d.which)); sync(); if (page === 'motion') play(); } else draw();
    if (why === 'apply') fold(true);
    if (why === 'keep') { fold(false); say('Kept. You can still go back at any time.'); }
    if (why === 'revert') { fold(false); asked ? say('Your old look is back.') : say('Time was up. Your old look is back.', 60000); asked = false; }
    if (why === 'undo') { say(note); note = ''; }
  });
  addEventListener('resize', lineUp);
  still = true; lineUp(); paint(); markNav(); draw(); still = false;
})();
