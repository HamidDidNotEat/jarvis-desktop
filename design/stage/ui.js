// Stage: choose a look with your eyes.
// One number, pos, moves everything that belongs to a desktop: its place, its name, the color chips and the button.
// pos 2 means "the third desktop is in the middle", pos 2.5 is halfway to the fourth.
(() => {
  const W = 1240, H = 800, DW = 880, SIDE = .72, GAP = 24, RADIUS = 10;  // the window, the big desktop, the small ones
  const NEAR = DW / 2 + GAP + DW * SIDE / 2, FAR = DW * SIDE + GAP;       // from the middle to the neighbor, from neighbor to neighbor
  const BUTTON = 681, CHIPS = 116;                                       // height of the button's middle, half of the room the chips take
  const ORDER = ['mywindows', 'lean', 'monolith', 'saturn', 'workbench'], LAST = ORDER.length - 1;
  const SHORT = { accent: 'Color', glass: 'Glass', bar: 'Bar', dock: 'Dock', corners: 'Corners', titles: 'Title bars', motion: 'Motion', moving: 'Wallpaper' };
  const WIDTH = { accent: 132, glass: 64, bar: 120, dock: 84, corners: 88, titles: 88, motion: 72, moving: 92 };
  // fold: while "Keep this look?" is open, the window stays folded into the question, so that the new look can be seen. false: the whole window comes back at once.
  const Stage = window.Stage = { fold: true };
  const OUT = 'cubic-bezier(.23, 1, .32, 1)', MOVE = 'cubic-bezier(.77, 0, .175, 1)';
  const $ = (q, el = document) => el.querySelector(q), $$ = (q, el = document) => [...el.querySelectorAll(q)];
  const clamp = (n, a = 0, b = 1) => Math.min(b, Math.max(a, n));
  const calm = matchMedia('(prefers-reduced-motion: reduce)');

  // What was used last? Things done with the keyboard happen without movement.
  const root = document.documentElement, byKey = () => root.dataset.input === 'key';
  root.dataset.input = 'pointer';
  addEventListener('keydown', () => { root.dataset.input = 'key'; }, true);
  for (const type of ['pointerdown', 'wheel']) addEventListener(type, () => { root.dataset.input = 'pointer'; }, { capture: true, passive: true });

  /* ---------- the window ---------- */
  const monolith = DATA.looks.find(l => l.id === 'monolith'), win = Shell.open({ width: W, height: H });
  win.classList.add('stage');
  win.innerHTML = `
    <div class="st-flow" role="listbox" tabindex="0" aria-label="Looks" aria-describedby="st-how">
      ${ORDER.map(id => `<div class="st-item" role="option" id="st-${id}" aria-label="${App.look(id).name}"><div data-keep="st-desk"></div><div class="st-shade"><i></i></div><div class="st-ring"></div></div>`).join('')}
    </div>
    <div class="st-ui">
      <header class="st-top"><h1>Jarvis Desktop</h1>${Shell.buttons()}</header>
      <p class="sr" id="st-how">Drag, scroll, or press the left and right keys.</p>
      <div class="st-names" aria-hidden="true">${ORDER.map(id => `<span data-name="${id}"></span>`).join('')}</div>
      <section class="st-cap" aria-live="polite">${ORDER.map(id => `<div class="st-text" data-text="${id}"><h2>${App.look(id).name}${id === 'monolith' ? ' <span></span>' : ''}</h2><p>${App.look(id).line}</p></div>`).join('')}</section>
      <div class="st-row"><div class="st-act">
        <div class="st-chips" role="radiogroup" aria-label="Pictures of Monolith">${monolith.variants.map(v => `<button class="st-chip" role="radio" data-variant="${v.id}" aria-label="${v.name}" style='background-image:url("${Desk.pic(v.wall + '.jpg')}")'><span class="st-tip" aria-hidden="true">${v.name}</span></button>`).join('')}</div>
        <button class="st-btn st-main" data-do="use">Use this look</button>
        <p class="st-now" hidden>${icon('check', 22)}This is your desktop now</p>
      </div></div>
      <p class="st-note" role="status"></p>
      <footer class="st-tools">
        <button class="st-tool st-undo" data-tool="back" aria-haspopup="dialog" aria-expanded="false">${icon('undo', 20)}<span><b>Undo</b><small></small></span></button>
        <div class="st-tunes" role="group" aria-label="Tune this look">${DATA.tunes.map(t => `<button class="st-tool" data-tool="${t.key}" aria-haspopup="dialog" aria-expanded="false" style="width:${WIDTH[t.key]}px"><b>${SHORT[t.key]}</b><small></small></button>`).join('')}</div>
        <button class="st-tool st-cost" data-tool="cost" aria-haspopup="dialog" aria-expanded="false"><b></b><small></small></button>
      </footer>
    </div>`;
  document.body.insertAdjacentHTML('beforeend', `
    <section class="st-keep" role="alertdialog" aria-modal="true" aria-labelledby="st-q" aria-describedby="st-w" hidden>
      <div class="st-count"><b>15</b><span>seconds</span></div>
      <div class="st-ask"><h2 id="st-q">Keep this look?</h2><p id="st-w">If you do nothing, it goes back by itself.</p></div>
      <button class="st-btn st-main" data-do="keep">Keep it</button><button class="st-btn st-plain" data-do="revert">Go back</button>
    </section>`);
  const flow = $('.st-flow'), ui = $('.st-ui'), cap = $('.st-cap'), row = $('.st-row'), act = $('.st-act'), chips = $('.st-chips'), note = $('.st-note'), keep = $('.st-keep');
  const useBtn = $('[data-do=use]'), nowText = $('.st-now'), yes = $('[data-do=keep]'), no = $('[data-do=revert]'), tool = Object.fromEntries($$('.st-tool').map(b => [b.dataset.tool, b]));
  const items = ORDER.map((id, i) => {
    const el = $('#st-' + id), host = el.firstElementChild;
    return { id, i, el, host, shade: $('.st-shade', el), ring: $('.st-ring', el), text: $(`[data-text=${id}]`), name: $(`[data-name=${id}]`), desk: Desk.mount(host, App.look(id)) };
  });

  /* ---------- the row of desktops ---------- */
  let pos = ORDER.indexOf(App.state.selected), target = pos, speed = 0, raf = 0, last = 0, stiff = 0, damp = 0;

  function draw() {
    for (const it of items) {
      const d = it.i - pos, far = Math.abs(d), side = Math.min(1, far), size = 1 - (1 - SIDE) * side;
      const x = d * NEAR + Math.sign(d) * Math.max(0, far - 1) * (FAR - NEAR), near = clamp(1 - far * 2.4), beside = clamp(1 - Math.abs(far - 1) * 2.4);
      it.el.style.visibility = far > 1.3 ? 'hidden' : '';
      it.el.style.transform = `translate3d(${x}px, 0, 0) scale(${size})`;
      it.shade.style.opacity = side;
      it.ring.style.opacity = clamp(1 - far * 3);
      it.text.style.opacity = near; it.text.style.visibility = near ? '' : 'hidden';
      it.text.style.transform = `translate3d(${d * 200}px, 0, 0)`;
      it.name.style.opacity = beside;
      it.name.style.transform = d > 0 ? `translate3d(${W / 2 + x - DW * size / 2}px, 0, 0)` : `translate3d(calc(${W / 2 + x + DW * size / 2}px - 100%), 0, 0)`;
      if (it.id === 'monolith') { chips.style.opacity = near; chips.style.visibility = near ? '' : 'hidden'; act.style.transform = `translate3d(${CHIPS * near}px, 0, 0)`; }
    }
  }
  const halt = () => { cancelAnimationFrame(raf); raf = 0; };
  function frame(now) {
    const dt = clamp((now - last) / 1000, .001, .032) / 4; last = now;
    for (let n = 4; n--;) { speed += (stiff * (target - pos) - damp * speed) * dt; pos += speed * dt; }
    const there = Math.abs(target - pos) < .0004 && Math.abs(speed) < .004;
    if (there) { pos = target; speed = 0; }
    draw(); raf = there ? 0 : requestAnimationFrame(frame);
  }
  /** Brings desktop i to the middle. A flick hands over its speed and may swing a little, a click does not. */
  function go(i, { instant = false, flick = null } = {}) {
    target = clamp(i, 0, LAST);
    if (App.state.selected !== ORDER[target]) App.select(ORDER[target]);
    if (flick !== null) speed = flick;
    if (instant || calm.matches) {
      const jump = Math.abs(pos - target) > .02; halt(); pos = target; speed = 0; draw();
      if (!instant && jump) for (const el of [flow, cap]) el.animate({ opacity: [0, 1] }, { duration: 160, easing: 'ease-out' });
      return;
    }
    const swing = Math.abs(speed) > .45 && flick !== null, response = swing ? .42 : .36, ratio = swing ? .82 : 1;
    stiff = (2 * Math.PI / response) ** 2; damp = 4 * Math.PI * ratio / response;
    if (!raf) { last = performance.now(); raf = requestAnimationFrame(frame); }
  }
  function release(v, start) {
    let i = Math.round(pos + v * .35);
    if (i === start && Math.abs(v) > .45 && Math.sign(v) === Math.sign(pos - start)) i += Math.sign(v);  // a short, fast flick counts too
    go(i, { flick: v });
  }
  // Behind the first and the last desktop the row gives way less and less. tight() is what you see, loose() where the hand is.
  const give = n => .55 * n / (1 + .55 * n), ungive = n => n / (.55 * (1 - Math.min(n, .95)));
  const tight = p => p < 0 ? -give(-p) : p > LAST ? LAST + give(p - LAST) : p, loose = p => p < 0 ? -ungive(-p) : p > LAST ? LAST + ungive(p - LAST) : p;
  const scale = () => win.getBoundingClientRect().width / W;

  let drag = null, grow = null;
  flow.addEventListener('pointerdown', e => {
    if (e.button || grow || drag) return;
    const flying = raf && Math.abs(speed) > .04; halt(); speed = 0;
    drag = { id: e.pointerId, x: e.clientX, from: loose(pos), start: Math.round(pos), k: scale(), moved: flying, trail: [[e.timeStamp, e.clientX]] };
    try { flow.setPointerCapture(e.pointerId); } catch { /* a scripted pointer cannot be captured */ }
  });
  flow.addEventListener('pointermove', e => {
    if (!drag || e.pointerId !== drag.id) return;
    if (!drag.moved) { if (Math.abs(e.clientX - drag.x) < 5) return; drag.moved = true; drag.x = e.clientX; }
    flow.classList.add('st-dragging');
    pos = tight(drag.from - (e.clientX - drag.x) / drag.k / NEAR); draw();
    drag.trail.push([e.timeStamp, e.clientX]); while (drag.trail.length > 2 && e.timeStamp - drag.trail[0][0] > 90) drag.trail.shift();
  });
  function drop(e) {
    if (!drag || e.pointerId !== drag.id) return;
    const d = drag, [t0, x0] = d.trail[0], [t1, x1] = d.trail.at(-1); drag = null; flow.classList.remove('st-dragging');
    if (d.moved) return release(e.type !== 'pointerup' || t1 === t0 || e.timeStamp - t1 > 70 ? 0 : -(x1 - x0) / (t1 - t0) * 1000 / d.k / NEAR, d.start);
    const clicked = e.type === 'pointerup' && items.find(it => { const r = it.el.getBoundingClientRect(); return it.i !== target && Math.abs(it.i - pos) < 1.3 && e.clientX > r.left - 12 && e.clientX < r.right + 12 && e.clientY > r.top && e.clientY < r.bottom + 36; });
    go(clicked ? clicked.i : target);
  }
  for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) flow.addEventListener(type, drop);

  let notch = 0, rest = 0;
  win.addEventListener('wheel', e => {
    if (e.ctrlKey || grow || drag || e.target.closest?.('.st-panel')) return;
    e.preventDefault();
    const by = Math.abs(e.deltaX) > Math.abs(e.deltaY) ? e.deltaX : e.deltaY, now = performance.now();
    if (e.deltaMode || Math.abs(by) >= 60) { if (now > notch) { notch = now + 130; go(target + Math.sign(by)); } return; }  // one notch of a wheel is one look
    halt(); speed = 0; pos = tight(loose(pos) + by / NEAR); draw(); clearTimeout(rest); rest = setTimeout(() => release(0), 90);  // a touchpad moves it directly
  }, { passive: false });

  /* ---------- words and colors ---------- */
  let look = App.look(), message = '', picked = null, open = null;
  const tuneOf = key => DATA.tunes.find(t => t.key === key), tuned = key => key in App.state.tunes;
  // "From the picture" and a named color can be the same color. Then the one that was clicked is marked.
  const valueOf = key => key !== 'accent' ? look[key] : App.state.tunes.accent ?? (picked === look.accent ? picked : 'auto');
  const wordOf = t => t.type === 'switch' ? DATA.words[t.key][look[t.key]] : t.options.find(o => o[0] === valueOf(t.key))?.[1] ?? '';
  const small = s => s[0].toLowerCase() + s.slice(1), big = s => s[0].toUpperCase() + s.slice(1), dot = color => `<i class="st-dot" style="--dot:${color}"></i>`;

  function refresh() {
    look = App.look();
    const inUse = App.active().id, active = App.isActive(), cost = App.cost(), mb = cost.diff.memory, changed = App.changes().length;
    win.style.backgroundColor = look.ground;
    for (const el of [ui, keep]) { el.style.setProperty('--st-ground', look.ground); el.style.setProperty('--st-accent', look.accent); el.style.setProperty('--st-on', look.on); }
    for (const it of items) {
      const l = App.look(it.id); it.desk.update(l); it.ring.style.color = l.accent; it.shade.firstChild.style.backgroundColor = look.ground;
      it.el.setAttribute('aria-selected', it.id === look.id); it.name.textContent = l.name + (inUse === it.id ? ', in use' : '');
    }
    flow.setAttribute('aria-activedescendant', 'st-' + look.id);
    const variant = App.look('monolith').variant; $('[data-text=monolith] span').textContent = App.look('monolith').variantName;
    $$('.st-chip').forEach(c => { const on = c.dataset.variant === variant; c.setAttribute('aria-checked', on); c.tabIndex = on ? 0 : -1; });
    if (nowText.hidden === active) { useBtn.hidden = active; nowText.hidden = !active; if (!byKey()) (active ? nowText : useBtn).animate({ opacity: [0, 1] }, { duration: 160, easing: 'ease-out' }); }
    for (const t of DATA.tunes) { const b = tool[t.key]; b.lastElementChild.innerHTML = (t.type === 'color' ? dot(look.accent) : '') + wordOf(t); b.toggleAttribute('data-changed', tuned(t.key)); }
    $('small', tool.back).textContent = changed ? `${changed} thing${changed > 1 ? 's' : ''} changed` : 'Nothing changed';
    tool.cost.firstElementChild.textContent = mb ? `${Math.abs(mb)} MB ${mb > 0 ? 'more' : 'less'} memory,` : cost.verdict + ',';
    tool.cost.lastElementChild.textContent = mb ? small(cost.verdict) : 'no extra memory';
    const own = DATA.tunes.filter(t => tuned(t.key)).map(t => SHORT[t.key]);
    note.innerHTML = message || (own.length ? `Your changes: ${own.join(', ')}<button class="st-link" data-do="reset">Reset this look</button>` : '');
    sync();
  }

  /* ---------- panels ---------- */
  const control = {
    switch: t => `<p>${t.line}</p><button class="st-switch" role="switch" aria-label="${t.name}"><i></i></button>`,
    choice: t => `<p>${t.line}</p><div class="st-seg" role="radiogroup" aria-label="${t.name}" style="--n:${t.options.length};--w:${t.options.length > 3 ? 120 : 104}px"><span class="st-thumb"></span>${t.options.map(o => `<button class="st-opt" role="radio">${o[1]}</button>`).join('')}</div>`,
    color: t => `<p>${t.line}</p><div class="st-dots" role="radiogroup" aria-label="${t.name}">${t.options.map(o => `<button class="st-dot-opt" role="radio"><i style="--dot:${o[0] === 'auto' ? 'transparent' : o[0]}">${o[0] === 'auto' ? '<u></u>' : ''}</i>${o[1]}</button>`).join('')}</div>`
  };
  const amount = { memory: n => Math.round(n) + ' MB', cpu: n => +n.toFixed(2) + '%', card: n => +n.toFixed(1) + '%' }, KINDS = Object.keys(amount);
  const cells = (o, mark) => KINDS.map(k => `<td${mark ? ` data-${mark}="${k}"` : ''}>${amount[k](o[k] || 0)}</td>`).join('');
  function costBody() {
    const c = App.cost();
    return `<h3>${c.verdict}</h3><p>${c.line}</p>
      <table><thead><tr><th scope="col"><span class="sr">Part</span></th><th scope="col">Memory</th><th scope="col">Processor</th><th scope="col">Graphics card</th></tr></thead>
      ${c.parts.map(p => `<tbody data-row><tr><th scope="row">${p.name}</th>${cells(p, 'k')}</tr><tr><td class="st-from" colspan="4">${p.does}. ${p.from === 'goal' ? 'A goal, not measured yet' : big(p.from)}.</td></tr></tbody>`).join('')}
      <tfoot><tr><th scope="row">With this look</th>${cells(c.with, 'sum')}</tr><tr><th scope="row">Your Windows</th>${cells(c.without)}</tr></tfoot></table>
      <div class="st-foot"><button class="st-btn st-measure" data-do="measure"><i></i><span>Measure again</span></button><small>Measured on 25 December 2026</small></div>`;
  }
  function backBody() {
    const list = App.changes(), h = App.state.history[0];
    const was = c => c.color ? `${dot(c.to)} was ${dot(c.from)}` : `${c.to}, was ${['wall', 'bar'].includes(c.key) ? c.from : small(c.from)}`;
    const undo = h ? `<button class="st-btn" data-do="undo">Undo last change</button>` : '', lastOne = h ? `<p class="st-last">Last change: ${h.title}, at ${h.time}</p>` : '';
    if (!list.length) return `<h3>Nothing to put back.</h3><p>This is your own Windows.</p>${h ? `<div class="st-foot">${undo}</div>${lastOne}` : ''}`;
    return `<h3>Different from My Windows</h3><ul class="st-list">${list.map(c => `<li>${icon(c.icon, 20)}<div><b>${c.name}</b><small>${was(c)}</small></div><button class="st-btn" data-back="${c.key}" aria-label="Put back: ${c.name}">Put back</button></li>`).join('')}</ul>
      <div class="st-foot"><button class="st-btn" data-do="all">Put everything back</button>${undo}</div>${lastOne}`;
  }
  /** Brings the open panel up to date. Tune panels keep their elements, so that marks can glide. */
  function sync() {
    if (!open) return;
    const { key, el, t } = open;
    if (!t) {
      const held = $$('button', el).indexOf(document.activeElement); el.innerHTML = key === 'cost' ? costBody() : backBody();
      if (key === 'cost') measuring();
      if (held >= 0) { const all = $$('button', el); (all[Math.min(held, all.length - 1)] ?? el).focus(); }
      return;
    }
    if (t.type === 'switch') return $('.st-switch', el).setAttribute('aria-checked', look[key]);
    const at = t.options.findIndex(o => o[0] === valueOf(key));
    $$('[role=radio]', el).forEach((b, i) => { b.setAttribute('aria-checked', i === at); b.tabIndex = i === at ? 0 : -1; });
    el.style.setProperty('--i', at);
    if (t.type === 'color') {
      const base = DATA.looks.find(l => l.id === look.id), own = base.variants?.find(v => v.id === look.variant) ?? base, auto = $('i', el);
      auto.style.background = ['workbench', 'lean'].includes(own.wall) ? `rgb(${own.tint})` : `url("${Desk.pic(own.wall + '.jpg')}") center / cover`; auto.firstChild.style.setProperty('--own', own.accent);
    }
  }
  function show(key) {
    if (open?.key === key) return close(true);
    close(false, true);
    const btn = tool[key], t = tuneOf(key), el = document.createElement('div');
    el.className = `st-panel st-panel-${t ? t.type : key}`; el.tabIndex = -1; el.setAttribute('role', 'dialog'); el.setAttribute('aria-label', t ? t.name : key === 'cost' ? 'What this look costs' : 'Go back');
    if (t) el.innerHTML = control[t.type](t);
    btn.after(el); btn.setAttribute('aria-expanded', 'true'); open = { key, btn, el, t }; ui.dataset.open = t ? 'tune' : 'side'; sync();
    const middle = btn.offsetLeft + btn.offsetWidth / 2, left = clamp(middle - el.offsetWidth / 2, 16, W - 16 - el.offsetWidth);
    el.style.left = left + 'px'; el.style.transformOrigin = `${middle - left}px calc(100% + 8px)`;
    void el.offsetWidth; el.classList.add('in');
    if (byKey()) ($('[aria-checked=true]', el) ?? $('button', el) ?? el).focus();
  }
  function close(focusBack = false, next = false) {
    if (!open) return;
    const { btn, el } = open; open = null; btn.setAttribute('aria-expanded', 'false'); if (!next) delete ui.dataset.open;
    if (focusBack) btn.focus();
    el.inert = true; el.classList.remove('in'); byKey() ? el.remove() : setTimeout(() => el.remove(), 170);
  }
  document.addEventListener('pointerdown', e => { if (open && !e.target.closest('.st-panel, .st-row, .st-tool')) close(); }, true);
  ui.addEventListener('focusout', e => { const to = e.relatedTarget; if (open && to && !open.el.contains(to) && !open.btn.contains(to) && !row.contains(to)) close(); });

  /** Motion and the moving picture cannot be seen in a still preview, so the choice is acted out once. */
  function actOut(key, value) {
    const host = items[target].host; if (calm.matches) return;
    if (key === 'motion') {
      const w = $('.model', host), [time, wait] = { soft: [420, 60], quick: [150, 60], off: [1, 160] }[value];
      w?.getAnimations().forEach(a => a.cancel()); w?.animate({ opacity: [0, 1], transform: ['translateY(8%) scale(.86)', 'none'] }, { duration: time, delay: wait, easing: OUT, fill: 'backwards' });
    }
    if (key === 'moving' && value) $('.walls', host).animate({ transform: ['scale(1.06) translateX(1.6%)', 'none'] }, { duration: 1100, easing: OUT });
  }
  function choose(key, value) { if (key === 'accent') picked = value; App.tune(key, value); actOut(key, value); }

  function measuring() {
    if (open?.key !== 'cost') return;
    const m = App.state.measuring, parts = App.cost().parts, sum = { memory: 0, cpu: 0, card: 0 }, el = open.el, btn = $('.st-measure', el), says = $('.st-foot small', el);
    $$('[data-row]', el).forEach((r, i) => {
      const done = m ? clamp(m / 40 * parts.length - i) : 1, part = 1 - (1 - done) ** 3; r.toggleAttribute('data-wait', !done);
      for (const k of KINDS) { const n = (parts[i][k] || 0) * part; sum[k] += n; $(`[data-k=${k}]`, r).textContent = amount[k](done ? n : parts[i][k] || 0); }
    });
    for (const k of KINDS) $(`[data-sum=${k}]`, el).textContent = amount[k](sum[k]);
    btn.setAttribute('aria-disabled', !!m); btn.firstChild.style.transform = `scaleX(${m / 40})`; btn.lastChild.textContent = m ? 'Measuring' : 'Measure again';
    if (m) says.textContent = 'An example. The real one takes 30 to 60 seconds.';
  }

  /* ---------- use it, keep it, go back ---------- */
  let layer = null, asked = false;
  /** The signature move: the desktop in the middle grows until it is the screen. */
  function use() {
    if (grow || App.state.keepLeft || App.isActive()) return;
    close();
    if (byKey()) return App.apply();
    const from = items[target].host.getBoundingClientRect(), sx = from.width / innerWidth, sy = from.height / innerHeight;
    layer = document.createElement('div'); layer.dataset.keep = 'st-layer'; document.body.append(layer); Desk.mount(layer, App.look());
    const moves = [calm.matches ? layer.animate({ opacity: [0, 1] }, { duration: 160, fill: 'both' }) : layer.animate({
      transform: [`translate(${from.left}px, ${from.top}px) scale(${sx}, ${sy})`, 'translate(0px, 0px) scale(1, 1)'],
      clipPath: [`inset(0px round ${RADIUS * from.width / DW / sx}px)`, 'inset(0px round 0px)']
    }, { duration: 420, easing: MOVE, fill: 'both' })];
    for (const w of $$('.win', layer)) moves.push(w.animate({ opacity: [1, 0] }, { duration: 200, delay: calm.matches ? 0 : 180, easing: 'ease-out', fill: 'both' }));  // the example windows are not part of the look
    grow = { moves, back: false };
    moves[0].finished.then(() => {
      const { back } = grow; grow = null;
      if (back) { clear(); useBtn.focus({ preventScroll: true }); return; }
      App.apply(); const mine = layer; setTimeout(() => { if (layer === mine) clear(); }, 440);  // underneath, the real desktop fades to the same picture
    });
  }
  const clear = () => { layer?.remove(); layer = null; };
  const turnBack = () => { if (!grow.back) { grow.back = true; grow.moves.forEach(m => m.reverse()); } };
  function place() { const w = win.getBoundingClientRect(), k = w.width / W; keep.style.left = w.left + (w.width - keep.offsetWidth) / 2 + 'px'; keep.style.top = w.top + BUTTON * k - keep.offsetHeight / 2 + 'px'; }
  addEventListener('resize', () => { if (!keep.hidden) place(); });
  function countdown() { const n = App.state.keepLeft; $('b', keep).textContent = n; $('.st-count span', keep).textContent = n === 1 ? 'second' : 'seconds'; }
  function ask() {
    asked = false; clearTimeout(keep.timer); keep.hidden = false; countdown(); place();
    if (Stage.fold) win.classList.add('st-away'); else { win.inert = true; ui.dataset.open = 'side'; }
    void keep.offsetWidth; keep.classList.add('in'); yes.focus({ preventScroll: true });
  }
  /** The window comes back out of the question. */
  function answered() {
    const b = keep.getBoundingClientRect(), w = win.getBoundingClientRect(), k = w.width / W;
    clear(); keep.classList.remove('in'); keep.timer = setTimeout(() => { keep.hidden = true; }, byKey() ? 0 : 160); win.classList.remove('st-away'); win.inert = false; delete ui.dataset.open;
    if (Stage.fold && !byKey()) win.animate(calm.matches ? { opacity: [0, 1] } : { clipPath: [`inset(${(b.top - w.top) / k}px ${(w.right - b.right) / k}px ${(w.bottom - b.bottom) / k}px ${(b.left - w.left) / k}px round 12px)`, 'inset(-100px -100px -100px -100px round 60px)'] }, { duration: calm.matches ? 160 : 220, easing: OUT });
    (App.isActive() ? flow : useBtn).focus({ preventScroll: true });
  }
  const answer = good => { if (!App.state.keepLeft) return; asked = true; good ? App.keep() : App.revert(); };

  /* ---------- mouse and keyboard ---------- */
  const actions = { use, keep: () => answer(true), revert: () => answer(false), reset: () => { App.resetTunes(); (App.isActive() ? flow : useBtn).focus({ preventScroll: true }); }, measure: () => App.measure(), undo: () => App.undoLast(), all: () => App.putAllBack() };
  document.addEventListener('click', e => {
    const b = e.target.closest('button'); if (!b || grow || !(ui.contains(b) || keep.contains(b))) return;
    if (b.dataset.do) actions[b.dataset.do]();
    else if (b.dataset.tool) show(b.dataset.tool);
    else if (b.dataset.variant) { if (look.variant !== b.dataset.variant) App.setVariant(b.dataset.variant); }
    else if (b.dataset.back) App.putBack(b.dataset.back);
    else if (open?.t && b.getAttribute('role') === 'switch') choose(open.key, !look[open.key]);
    else if (open?.t && b.getAttribute('role') === 'radio') choose(open.key, open.t.options[$$('[role=radio]', open.el).indexOf(b)][0]);
  });
  addEventListener('keydown', e => {
    if (e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey) return;
    if (e.key === 'Escape') { if (grow) turnBack(); else if (App.state.keepLeft) answer(false); else if (open) close(true); else return; return e.preventDefault(); }
    if (grow) return;
    const by = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key];
    if (App.state.keepLeft) { if (by || e.key === 'Tab') { e.preventDefault(); (document.activeElement === yes ? no : yes).focus(); } return; }
    const group = e.target.closest?.('[role=radiogroup]');
    if (group && by) { const all = $$('[role=radio]', group), next = all[(all.indexOf(e.target) + by + all.length) % all.length]; e.preventDefault(); next.focus(); next.click(); return; }
    const to = { ArrowLeft: target - 1, ArrowRight: target + 1, Home: 0, End: LAST }[e.key];
    if (to !== undefined) { e.preventDefault(); go(to, { instant: true }); }
  });

  App.on((why, s) => {
    if (why === 'tick') return countdown();
    if (why === 'measure') return measuring();
    if (why === 'select' || why === 'variant') picked = null;
    message = why === 'keep' ? 'Kept. You can go back at any time.' : why !== 'revert' ? '' : asked ? 'Your desktop is back as it was.' : 'The time was up, so your desktop went back by itself.';
    refresh();
    if (why === 'select' && ORDER[target] !== s.selected) go(ORDER.indexOf(s.selected));
    if (why === 'apply') ask();
    if (why === 'keep' || why === 'revert') answered();
  });
  draw(); refresh();
  Object.assign(Stage, { go, tool: show, use });  // for trying it out from the console
})();
