// Direction 3, "Map". Your desk is drawn as a map of both screens, and a camera flies to the thing you click.
// Three layers: the world (two Desk previews, moved and scaled by the camera), the lines, and everything with words.
// Words live in window coordinates and get their place from world coordinates in every frame, so they never scale.
(() => {
  'use strict';
  const $ = (s, root = document) => root.querySelector(s), $$ = (s, root = document) => [...root.querySelectorAll(s)];
  const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v)), mix = (a, b, t) => a + (b - a) * t;
  const calm = matchMedia('(prefers-reduced-motion: reduce)');
  const words = DATA.words, tuneOf = Object.fromEntries(DATA.tunes.map(t => [t.key, t])), own = DATA.looks.find(l => l.id === 'mywindows');

  // ---------- The world ----------
  const SW = 1120, SH = 630, EDGE = 8, RX = SW + 40, WW = RX + SW;   // one screen, its frame, where the right screen starts, both together
  const MW = 1260, MH = 668, ZMIN = Math.log(.45), ZMAX = Math.log(3); // the map in the window, the zoom limits
  const HOME = { x: WW / 2, y: 276, l: Math.log(.5) };                // the whole desk; l is the logarithm of the zoom
  const PARTS = ['wallpaper', 'colors', 'bar', 'motion', 'windows', 'dock']; // in reading order: above the screens, then below
  const NAMES = { wallpaper: 'Wallpaper', colors: 'Colors', bar: 'Bar', motion: 'Motion', windows: 'Windows', dock: 'Dock' };
  const KEYS = Object.fromEntries(PARTS.map(p => [p, DATA.tunes.filter(t => t.part === p).map(t => t.key)]));

  // ---------- The window ----------
  const picture = wall => ['workbench', 'lean'].includes(wall) ? '' : `background-image:url('${Desk.pic(wall + '.jpg')}')`;
  const chip = l => `<i class="m-chip w-${l.wall} has-${l.bar}" style="${picture(l.wall)}"></i>`;
  const variants = where => DATA.looks[0].variants.map(v => `<label class="m-var"><input class="sr" type="radio" name="m-variant-${where}" data-variant="${v.id}">${chip(v)}<span>${v.name}</span></label>`).join('');
  const head = (title, line = '') => `<header class="m-head"><h2>${title}</h2><p>${line}</p><button class="m-x" data-home aria-label="Back to the whole desk">${icon('close', 16)}</button></header>`;
  const pics = key => `<div class="m-opts" role="radiogroup" aria-label="${tuneOf[key].name}">${tuneOf[key].options.map(([, name], i) => `<label class="m-opt" data-opt="${key}:${i}"><input class="sr" type="radio" name="m-${key}" data-key="${key}" data-i="${i}"><span class="m-pic" aria-hidden="true" data-mini="${key}:${i}"></span><span class="m-name">${name}${icon('check', 14)}</span></label>`).join('')}</div>`;
  const group = (key, inside) => `<section class="m-group"><h3>${tuneOf[key].name}</h3><p>${tuneOf[key].line}</p>${inside}</section>`;
  const toggle = key => `<div class="m-group"><button class="m-switch" role="switch" data-switch="${key}"><span><b>${tuneOf[key].name}</b><span>${tuneOf[key].line}</span></span><span class="m-knob"><i>${icon('check', 12)}</i></span></button></div>`;
  const tones = `<div class="m-tones" role="radiogroup" aria-label="${tuneOf.accent.name}">${tuneOf.accent.options.map(([v, name], i) => `<label class="m-tone"><input class="sr" type="radio" name="m-accent" data-key="accent" data-i="${i}"><i style="background:${v}">${icon('check', 14)}</i><span>${name}</span></label>`).join('')}</div>`;
  const PANEL = {
    bar: [760, head('Bar', tuneOf.bar.line) + pics('bar') + '<p class="m-cost"></p>'],
    dock: [782, head('Dock', tuneOf.dock.line) + pics('dock') + '<p class="m-cost"></p>'],
    windows: [414, head('Windows') + group('corners', pics('corners')) + group('titles', pics('titles'))],
    colors: [372, head('Colors') + group('accent', tones) + toggle('glass')],
    motion: [524, head('Motion', tuneOf.motion.line) + pics('motion') + '<p class="m-cost"></p>'],
    wallpaper: [380, head('Wallpaper') + `<section class="m-group" data-pictures><h3>Picture</h3><p></p><div class="m-opts" role="radiogroup" aria-label="Picture">${DATA.looks[0].variants.map((v, i) => `<label class="m-opt"><input class="sr" type="radio" name="m-variant-b" data-variant="${v.id}"><span class="m-pic" aria-hidden="true" data-mini="variant:${i}"></span><span class="m-name">${v.name}</span></label>`).join('')}</div></section>` + toggle('moving') + '<p class="m-cost"></p>']
  };

  const win = Shell.open({ width: MW, height: 800 });
  win.innerHTML = `<div class="m-shade" aria-hidden="true"></div>
  <div class="m-app">
    <header class="m-top">
      <h1 class="m-brand">Jarvis Desktop</h1>
      <div class="m-looks" role="radiogroup" aria-label="Choose a look">${DATA.looks.map(l => `<label class="m-look"><input class="sr" type="radio" name="m-look" data-look="${l.id}">${chip(App.look(l.id))}<span class="m-used" hidden>${icon('check', 10)}<span class="sr">In use now:</span></span><span>${l.name}</span></label>`).join('')}</div>
      ${Shell.buttons()}
    </header>
    <section class="m-map" tabindex="0" aria-label="Map of your two screens. Arrow keys move it, plus and minus zoom, Escape shows the whole desk.">
      <div class="m-ground"><i class="m-dots coarse"></i><i class="m-dots fine"></i></div>
      <div class="m-world" aria-hidden="true"><div class="m-screen" style="left:0"><div class="m-desk" data-keep="m-desk"></div></div><div class="m-screen" style="left:${RX}px"><div class="m-desk" data-keep="m-desk"></div></div></div>
      <svg class="m-wires" width="${MW}" height="${MH}" aria-hidden="true">${PARTS.map(p => `<g data-p="${p}"><path class="shade"/><path class="wire"/><circle r="3.5"/></g>`).join('')}</svg>
      <div class="m-over">
        <i class="m-mark"></i><i class="m-mark"></i>
        <span class="m-place"><span>${DATA.pc.screens[0].name}</span></span><span class="m-place"><span>${DATA.pc.screens[1].name}, main screen</span></span>
        <div class="m-title"><div class="m-title-row"><h2></h2><div class="m-vars" role="radiogroup" aria-label="Pictures of Monolith">${variants('a')}</div></div><p><span class="m-line"></span><span class="m-mine" hidden><span></span><button class="m-link" data-original>Back to the original</button></span></p></div>
        ${PARTS.map(p => `<button class="m-label" data-go="${p}"><span></span></button>`).join('')}
        ${PARTS.map(p => `<section class="m-panel" data-panel="${p}" style="width:${PANEL[p][0]}px" aria-label="${NAMES[p]}" inert>${PANEL[p][1]}</section>`).join('')}
        <button class="m-whole" data-home inert><span class="m-tiny" aria-hidden="true"><i></i><i></i><span></span></span>Whole desk<kbd>Esc</kbd></button>
        <p class="m-hint">Click a part to change it. Drag to move, turn the wheel to zoom.</p>
      </div>
    </section>
    <footer class="m-foot">
      <div class="m-time"></div>
      <section class="m-pop m-diffs" aria-label="What is different from My Windows" inert></section>
      <button class="m-total" data-pop="costs" aria-expanded="false"><span></span>${icon('up', 16)}</button>
      <section class="m-pop m-costs" aria-label="What this look costs" inert></section>
      <div class="m-main"><button class="m-btn go" data-use>Use this look</button><p class="m-is" tabindex="-1" hidden>${icon('check', 18)}This is your desktop now</p></div>
    </footer>
    <section class="m-keep" role="alertdialog" aria-modal="true" aria-labelledby="m-keep-t" aria-describedby="m-keep-d" inert>
      <i class="m-left"></i><h2 id="m-keep-t">Keep this look?</h2><p id="m-keep-d">It goes back by itself in <b></b></p>
      <div><button class="m-btn go" data-yes>Keep it</button><button class="m-btn" data-no>Go back</button></div>
    </section>
    <p class="sr" aria-live="polite" data-say></p>
  </div>`;
  const app = $('.m-app', win), mapEl = $('.m-map', app), world = $('.m-world', app), foot = $('.m-foot', app), keepBox = $('.m-keep', app), title = $('.m-title', app), whole = $('.m-whole', app);
  const [coarse, fine] = $$('.m-dots', app), places = $$('.m-place', app), marks = $$('.m-mark', app), frame = $('.m-tiny span', app);
  const [left, right] = $$('.m-desk', app).map((el, i) => Desk.mount(el, App.look(), { second: !i }));
  const parts = Object.fromEntries(PARTS.map(id => {
    const g = $(`.m-wires [data-p="${id}"]`, app);
    return [id, { id, label: $(`[data-go="${id}"]`, app), panel: $(`[data-panel="${id}"]`, app), g, shade: g.children[0], wire: g.children[1], dot: g.children[2], a: { x: 0, y: 0, low: 0, shift: 0 }, to: { x: 0, y: 0, low: 0, shift: 0 }, tip: { x: 0, y: 0 }, off: { x: 0, y: 0 }, mode: 'pin', f: 0, view: null, boxes: [] }];
  })), all = PARTS.map(id => parts[id]);
  const say = text => { $('[data-say]', app).textContent = text; };

  // ---------- The camera ----------
  // Everything that moves is a critically damped spring. A new goal in the middle of a flight keeps the speed, so nothing jumps.
  const cam = { ...HOME }, W = 18, ROW = 56;  // W = 18 lands in about 300 ms; ROW = the height of the labels above the screens
  let goal = null, hold = null, coast = false; // a flight, a zoom that keeps one point under the pointer, gliding on after a flick
  let at = null, hot = null, drag = null, raf = 0, last = 0, byKey = false, asking = false, quiet = false, deaf = 0, settle = 0;
  function pull(o, k, to, dt, w = W, near = .002) {
    const v = 'v_' + k, d = o[k] - to, s = o[v] || 0;
    if (Math.abs(d) < near && Math.abs(s) < near * 25) { o[k] = to; o[v] = 0; return false; }
    const c = (s + w * d) * dt, e = Math.exp(-w * dt); o[k] = to + (d + c) * e; o[v] = (s - w * c) * e; return true;
  }
  const limits = z => [-.3 * MW / z, WW + .3 * MW / z, -.3 * MH / z, SH + .3 * MH / z]; // the middle of the view stays here, so the screens are never lost
  const soft = (v, lo, hi) => v < lo ? lo - (lo - v) * .35 : v > hi ? hi + (v - hi) * .35 : v;
  const seen = (p, z = Math.exp(cam.l)) => ({ x: (p.x - cam.x) * z + MW / 2, y: (p.y - cam.y) * z + MH / 2 });

  function moveCamera(dt) {
    if (drag?.moved) return true;
    if (goal) {
      // a long way at a high zoom: the camera rises a little on the way, like a real flight
      const far = Math.hypot(goal.x - cam.x, goal.y - cam.y) * Math.exp(cam.l) / MW, hop = Math.min(.9, Math.max(0, far - .35) * .9);
      const x = pull(cam, 'x', goal.x, dt, W, .15), y = pull(cam, 'y', goal.y, dt, W, .15), l = pull(cam, 'l', goal.l - hop, dt, W, .0006);
      if (!x && !y && !l) goal = null; return true;
    }
    if (hold) {
      const more = pull(cam, 'l', hold.l, dt, 26, .0006), z = Math.exp(cam.l), x = hold.wx - (hold.px - MW / 2) / z, y = hold.wy - (hold.py - MH / 2) / z;
      cam.v_x = (x - cam.x) / dt; cam.v_y = (y - cam.y) / dt; cam.x = x; cam.y = y;
      if (!more) { hold = null; coast = true; cam.v_x = cam.v_y = 0; } return true;
    }
    if (coast) {
      const z = Math.exp(cam.l), [x0, x1, y0, y1] = limits(z); let more = false;
      for (const [k, lo, hi] of [['x', x0, x1], ['y', y0, y1]]) {
        const v = 'v_' + k;
        if (cam[k] < lo || cam[k] > hi) more = pull(cam, k, cam[k] < lo ? lo : hi, dt, 14, .3) || more;
        else if (Math.abs(cam[v] || 0) * z > 14) { cam[k] += cam[v] * dt; cam[v] *= Math.exp(-dt / .19); more = true; } else cam[v] = 0;
      }
      if (!more) coast = false; return more;
    }
    return false;
  }
  function tick(now) {
    const dt = clamp((now - last) / 1000, .001, .034); last = now;
    let busy = moveCamera(dt);
    for (const p of all) {
      for (const k of ['x', 'y']) busy = pull(p.a, k, p.to[k], dt, W, .2) || busy;
      busy = pull(p.a, 'low', p.to.low, dt) || busy; busy = pull(p.a, 'shift', p.to.shift, dt, W, .2) || busy; busy = pull(p, 'f', at === p.id ? 1 : 0, dt) || busy;
      if (!p.view) continue;
      for (const k of ['x', 'y']) busy = pull(p.tip, k, p.view.hit[k], dt, W, .2) || busy;
      if (p.mode === 'pin') { for (const k of ['x', 'y']) busy = pull(p.off, k, 0, dt, W, .2) || busy; }
      else if (p.f > 0) { const q = seen(p.view.hit), from = p.mode === 'fly' ? p.view.land : p.ref; p.off.x = q.x - from.x; p.off.y = q.y - from.y; if (p.mode === 'fly' && !goal) p.mode = 'pin'; }
    }
    if (at && parts[at].mode === 'hand' && !goal) { const q = seen(parts[at].view.hit); if (q.x < -120 || q.x > MW + 120 || q.y < -120 || q.y > MH + 120) { at = null; show(); } }
    place(busy);
    if (busy) raf = requestAnimationFrame(tick); else { raf = 0; mapEl.classList.remove('m-moving'); }
  }
  function wake() {
    if (calm.matches && !drag) return land();
    if (!raf) { last = performance.now(); mapEl.classList.add('m-moving'); raf = requestAnimationFrame(tick); }
  }
  /** everything stands where it wants to be, without a movement (keyboard, reduced motion, first picture) */
  function land() {
    if (goal) Object.assign(cam, goal); else if (hold) { cam.l = hold.l; const z = Math.exp(cam.l); cam.x = hold.wx - (hold.px - MW / 2) / z; cam.y = hold.wy - (hold.py - MH / 2) / z; }
    if (coast || hold) { const [x0, x1, y0, y1] = limits(Math.exp(cam.l)); cam.x = clamp(cam.x, x0, x1); cam.y = clamp(cam.y, y0, y1); }
    goal = hold = null; coast = false; cam.v_x = cam.v_y = cam.v_l = 0;
    for (const p of all) {
      for (const k of ['x', 'y', 'low', 'shift']) { p.a[k] = p.to[k]; p.a['v_' + k] = 0; } p.f = at === p.id ? 1 : 0; p.v_f = 0;
      if (p.view) { Object.assign(p.tip, p.view.hit); p.tip.v_x = p.tip.v_y = 0; if (p.mode === 'hand' && at === p.id) { const q = seen(p.view.hit); p.off.x = q.x - p.ref.x; p.off.y = q.y - p.ref.y; } else { p.off.x = p.off.y = p.off.v_x = p.off.v_y = 0; p.mode = 'pin'; } }
    }
    cancelAnimationFrame(raf); raf = 0; mapEl.classList.remove('m-moving'); place(false);
  }
  // translate3d gives every moving thing its own layer, all the time. Switching will-change on and off made the browser lose strips of the window after a flight.
  const move = (el, x, y) => { el.style.transform = `translate3d(${x}px, ${y}px, 0)`; };
  function place(moving) {
    const z = Math.exp(cam.l), r = moving ? v => v : Math.round, tx = r(MW / 2 - cam.x * z), ty = r(MH / 2 - cam.y * z), X = v => tx + v * z, Y = v => ty + v * z;
    world.style.transform = `translate3d(${tx}px, ${ty}px, 0) scale(${z})`;
    // the dots keep about the same distance at every zoom: the fine ones fade away just before every second one is needed
    let s = 60 * z; while (s < 16) s *= 2; while (s >= 32) s /= 2;
    for (const [el, step] of [[fine, s], [coarse, s * 2]]) el.style.transform = `translate3d(${tx % step - step * 2}px, ${ty % step - step * 2}px, 0) scale(${s / 24})`;
    fine.style.opacity = (s - 16) / 16;
    const up = Y(0) - EDGE * z, down = Y(SH) + EDGE * z;
    move(title, r(X(0)), r(up - 172)); move(places[0], r(X(SW)), r(up - 24)); move(places[1], r(X(WW)), r(up - 24));
    for (const p of all) {
      const low = p.a.low, ax = X(p.a.x), ay = Y(p.a.y), lx = ax - p.a.shift, ly = mix(up - 28 - ROW, down + 28, low);
      move(p.label, r(lx), r(ly));
      let sx = ax, sy = low < .5 ? ly + p.h + 5 : ly - 5, ex = ax, ey = ay;
      if (p.view && p.f > 0) {
        const v = p.view, px = v.panel.x + p.off.x, py = v.panel.y + p.off.y; move(p.panel, r(px), r(py));
        sx = mix(sx, px + v.start.x, p.f); sy = mix(sy, py + v.start.y, p.f); ex = mix(ex, X(p.tip.x), p.f); ey = mix(ey, Y(p.tip.y), p.f);
      }
      const lost = at ? at !== p.id : lx > MW - 8 || lx + p.w < 8 || ly > MH - 8 || ly + p.h < 8 || ay < -4 || ay > MH + 4;
      if (p.lost !== lost) { p.lost = lost; p.g.classList.toggle('away', lost); }
      const gone = !!at || lost; if (p.gone !== gone) { p.gone = gone; p.label.classList.toggle('away', gone); p.label.inert = gone; }
      const h = v => Math.floor(v) + .5, d = `M${h(sx)} ${h(sy)}V${h(ey)}${Math.abs(ex - sx) > .5 ? 'H' + h(ex) : ''}`;
      p.shade.setAttribute('d', d); p.wire.setAttribute('d', d); p.dot.setAttribute('cx', h(ex)); p.dot.setAttribute('cy', h(ey));
    }
    marks.forEach((m, i) => { const b = hot && hot !== at && !drag ? parts[hot].boxes[i] : null; m.classList.toggle('on', !!b); if (b) { move(m, X(b.x) - 4, Y(b.y) - 4); m.style.width = b.w * z + 4 + 'px'; m.style.height = b.h * z + 4 + 'px'; m.style.borderRadius = Math.max(2, (b.r || 0) * z + 3) + 'px'; } });
    const t = 29 / SW, away = !!at || Math.abs(cam.l - HOME.l) > .04 || Math.hypot(cam.x - HOME.x, cam.y - HOME.y) * z > 24;
    move(frame, 6 + (cam.x - MW / 2 / z) * t, 7 + (cam.y - MH / 2 / z) * t); frame.style.width = MW / z * t + 'px'; frame.style.height = MH / z * t + 'px';
    const [wx, wy] = at ? parts[at].view.whole : [24, MH - 64]; move(whole, wx, wy);
    if (whole.inert === away) { whole.inert = !away; whole.classList.toggle('open', away); mapEl.classList.toggle('m-away', away); }
  }

  // ---------- Where the parts are ----------
  const boxOf = (el, desk, ox) => { let x = ox, y = 0; for (let n = el; n && n !== desk; n = n.offsetParent) { x += n.offsetLeft; y += n.offsetTop; } const w = el.offsetWidth, h = el.offsetHeight; return { x: el.matches('.island, .float') ? x - w / 2 : x, y, w, h }; };
  let geo = {};
  function survey(l) {
    const R = right.el, one = s => { const el = $(s, R); return el ? boxOf(el, R, RX) : null; }, mid = RX + SW / 2;
    const bars = $$('.bar', R).map(e => boxOf(e, R, RX)), dock = one('.dock'), term = one('.term'), model = one('.model'), logo = one('.logo'), slice = one('.model .side b'), second = boxOf($('.model', left.el), left.el, 0), low = l.bar === 'taskbar';
    geo = { bars, dock, term, model, logo, slice, second, low, mid };
    const set = (id, x, y, lower, boxes, none = false) => { parts[id].label.classList.toggle('up', !lower); Object.assign(parts[id].to, { x, y, low: lower ? 1 : 0 }); parts[id].boxes = boxes; parts[id].g.classList.toggle('none', none); };
    set('wallpaper', 280, 236, false, [{ x: 0, y: 0, w: SW, h: SH }, { x: RX, y: 0, w: SW, h: SH }]);
    set('colors', logo.x + logo.w - 8, logo.y, false, [logo]);
    set('bar', low ? RX + 795 : l.bar === 'corners' ? bars[0].x + 12 : mid, low ? bars[0].y : l.bar === 'corners' ? bars[0].y : 0, low, bars.map(b => ({ ...b, r: l.bar === 'corners' ? 12 : l.bar === 'island' ? 9 : 0 })));
    set('motion', second.x + 24, second.y + second.h, true, [{ ...second, r: l.corners * .58 }]);
    set('windows', term.x + 24, term.y + term.h, true, [{ ...term, r: l.corners * .58 }, { ...model, r: l.corners * .58 }]);
    if (l.dock === 'float') set('dock', mid, dock.y + dock.h, true, [{ ...dock, r: 12 }]);
    else if (l.dock === 'side') set('dock', dock.x + dock.w / 2, SH, true, [dock]);
    else set('dock', low ? RX + 40 : mid, low ? SH - 58 : SH - 28, true, [low ? { x: RX, y: 20, w: 35, h: SH - 48 } : { x: mid - 128, y: SH - 47, w: 256, h: 40, r: 12 }], true);
    // labels in one row never touch: the left one gives way, but stays above its own line
    for (const lower of [0, 1]) {
      let edge = MW - 24;
      for (const p of all.filter(p => p.to.low === lower).sort((a, b) => b.to.x - a.to.x)) { const x = (p.to.x - HOME.x) * .5 + MW / 2; p.to.shift = clamp(x + p.w - edge, 0, p.w - 8); edge = x - p.to.shift - 20; }
    }
  }
  /** where the camera flies for a part, where its panel stands then, and where the line runs */
  function viewOf(id) {
    const { bars, dock, term, slice, second, low, mid } = geo, el = parts[id].panel, w = el.offsetWidth, h = el.offsetHeight, bar = App.look().bar;
    let z, wx, wy, mx, my, px, py, hit, start, level = false; // the world point (wx, wy) comes to the map point (mx, my)
    if (id === 'bar') {
      px = (MW - w) / 2; py = 20; mx = MW / 2; my = py + h + 48; wx = mid; wy = 0; start = { x: w / 2, y: h };
      if (low) { z = 1.07; wy = bars[0].y; my += 24; hit = { x: RX + 795, y: bars[0].y }; start.x += 235 * z; }
      else if (bar === 'corners') { z = 1.07; hit = { x: bars[0].x + bars[0].w, y: bars[0].y + bars[0].h / 2 }; start = { x: 32, y: h }; }
      else { z = clamp(900 / bars[0].w, 1.07, 1.9); hit = { x: mid, y: 0 }; }
    } else if (id === 'dock') {
      px = (MW - w) / 2; py = MH - 20 - h; mx = MW / 2; wx = mid; start = { x: w / 2, y: 0 };
      if (App.look().dock === 'side') { z = 1.42; wx = dock.x + dock.w / 2; wy = dock.y + 118; mx = 470; my = py / 2 + 4; hit = { x: dock.x + dock.w, y: dock.y + 212 }; start.x = 310; }
      else { z = 2.1; wy = SH; my = py - 64; hit = { x: mid, y: dock ? dock.y + dock.h : SH - 28 }; }
    } else if (id === 'motion') {
      px = (MW - w) / 2; py = MH - 20 - h; z = 1.2; wx = second.x + second.w / 2; wy = second.y + second.h; mx = MW / 2; my = py - 40; hit = { x: wx, y: wy }; start = { x: w / 2, y: 0 };
    } else if (id === 'windows') {
      px = MW - 24 - w; py = Math.round((MH - h) / 2); z = 1.55; wx = term.x + term.w; wy = term.y + term.h / 2; mx = px - 56; my = MH / 2; hit = { x: term.x + term.w }; start = { x: 0, y: 40 }; level = true;
    } else if (id === 'colors') {
      px = MW - 24 - w; py = Math.round((MH - h) / 2); z = 1; wx = WW; wy = SH / 2; mx = px - 56; my = MH / 2; hit = { x: slice.x + slice.w, y: slice.y + slice.h / 2 }; start = { x: 0, y: clamp(hit.y - wy + my - py, 24, h - 24) };
    } else { px = 24; py = Math.round((MH - h) / 2); z = 1; wx = 0; wy = SH / 2; mx = px + w + 56; my = MH / 2; hit = { x: 116 }; start = { x: w, y: h / 2 }; level = true; }
    const to = { x: wx - (mx - MW / 2) / z, y: wy - (my - MH / 2) / z, l: Math.log(z) };
    if (level) hit.y = (py + start.y - MH / 2) / z + to.y;
    const ground = id === 'bar' ? [24, 20] : id === 'colors' || id === 'windows' ? [MW - 24 - whole.offsetWidth, MH - 64] : [24, MH - 64];
    return { goal: to, panel: { x: px, y: py }, whole: ground, start, hit, land: { x: (hit.x - to.x) * z + MW / 2, y: (hit.y - to.y) * z + MH / 2 } };
  }

  // ---------- Flying ----------
  const pinned = p => { if (p?.view) { const q = seen(p.view.hit); p.ref = { x: q.x - p.off.x, y: q.y - p.off.y }; p.mode = 'hand'; } }; // from now on the panel moves with the world
  function show() {
    mapEl.dataset.at = at ?? '';
    for (const p of all) { p.panel.classList.toggle('open', at === p.id); p.panel.inert = at !== p.id; }
  }
  function fly(to, jump) { goal = { ...to }; hold = null; coast = false; app.classList.toggle('m-quick', !!jump); jump ? land() : wake(); }
  function go(id, jump = false) {
    const p = parts[id], fresh = at !== id; if (at && fresh) pinned(parts[at]);
    fill(id); at = id; p.view = viewOf(id); if (p.f < .01) Object.assign(p.tip, p.view.hit); p.mode = 'fly'; setHot(null); show(); fly(p.view.goal, jump);
    if (jump) ($('input:checked', p.panel) ?? $('.m-switch', p.panel)).focus();
    if (id === 'motion' && !jump) setTimeout(() => at === 'motion' && playAll(), 420);
  }
  function home(jump = false) { const was = at; if (at) { pinned(parts[at]); at = null; } show(); fly(HOME, jump); return was; }
  function setHot(id) { if (hot === id) return; hot = id; for (const p of all) { p.label.classList.toggle('hot', p.id === id); p.g.classList.toggle('hot', p.id === id); } if (!raf) place(false); }

  // ---------- Drag, flick, wheel ----------
  const point = e => { const b = mapEl.getBoundingClientRect(), k = b.width / MW; return { x: (e.clientX - b.left) / k, y: (e.clientY - b.top) / k }; };
  const partAt = el => { const hit = el.closest?.('.m-world [data-part]'); if (!hit) return null; if (hit.dataset.part !== 'windows') return hit.dataset.part; return left.el.contains(hit) ? 'motion' : el.closest('.logo, .model .side b') ? 'colors' : 'windows'; };
  mapEl.addEventListener('pointerdown', e => {
    if (e.button || e.target.closest('.m-panel, .m-over button, .m-over label')) return;
    const p = point(e); drag = { x: p.x, y: p.y, cx: cam.x, cy: cam.y, part: partAt(e.target), moved: false, trail: [] };
    if (at && goal) pinned(parts[at]); goal = hold = null; coast = false; cam.v_x = cam.v_y = cam.v_l = 0; // a touch catches the camera in the middle of a flight
  });
  addEventListener('pointermove', e => {
    if (!drag) { if (e.target.closest?.('.m-map') && !e.target.closest('.m-over button')) setHot(partAt(e.target)); else if (!e.target.closest?.('.m-label')) setHot(null); return; }
    const p = point(e), now = performance.now();
    if (!drag.moved) { if (Math.hypot(p.x - drag.x, p.y - drag.y) < 5) return; drag.moved = true; drag.x = p.x; drag.y = p.y; if (at) pinned(parts[at]); mapEl.classList.add('m-dragging'); try { mapEl.setPointerCapture(e.pointerId); } catch {} }
    const z = Math.exp(cam.l), [x0, x1, y0, y1] = limits(z);
    cam.x = soft(drag.cx - (p.x - drag.x) / z, x0, x1); cam.y = soft(drag.cy - (p.y - drag.y) / z, y0, y1);
    drag.trail.push({ t: now, x: cam.x, y: cam.y }); while (drag.trail.length > 2 && drag.trail[0].t < now - 90) drag.trail.shift(); wake();
  });
  const letGo = e => {
    if (!drag) return; const d = drag; drag = null; mapEl.classList.remove('m-dragging');
    if (!d.moved) { if (e.type === 'pointerup') d.part ? go(d.part) : home(); return; }
    const a = d.trail[0], b = d.trail.at(-1), t = (b.t - a.t) / 1000, still = performance.now() - b.t > 60 || t < .008 || calm.matches;
    cam.v_x = still ? 0 : (b.x - a.x) / t; cam.v_y = still ? 0 : (b.y - a.y) / t; coast = true; wake();
  };
  addEventListener('pointerup', letGo); addEventListener('pointercancel', letGo);
  mapEl.addEventListener('wheel', e => {
    e.preventDefault(); const now = performance.now(), by = e.deltaY * (e.deltaMode ? 33 : 1); if (now < deaf || drag || !by) return; byKey = false;
    if (by > 0 && at) { deaf = now + 350; home(); return; }
    const p = point(e), z = Math.exp(cam.l), from = hold ? hold.l : cam.l; goal = null; coast = false; if (at && parts[at].mode !== 'hand') pinned(parts[at]);
    hold = { l: clamp(from - by * (e.ctrlKey ? .01 : .0022), ZMIN, ZMAX), px: p.x, py: p.y, wx: cam.x + (p.x - MW / 2) / z, wy: cam.y + (p.y - MH / 2) / z }; wake();
    clearTimeout(settle); settle = setTimeout(() => { if (!at && !goal && !drag && (hold ? hold.l : cam.l) < HOME.l + .06) home(); }, 180); // zoomed all the way out: the whole desk comes back to the middle
  }, { passive: false });
  function nudge(dx, dy, k) { const z = Math.exp(cam.l); if (at) pinned(parts[at]); cam.l = clamp(cam.l + Math.log(k), ZMIN, ZMAX); cam.x += dx / z; cam.y += dy / z; goal = hold = null; coast = true; land(); }

  // ---------- The panels ----------
  // Which piece of a small desktop shows the difference: size of the box, width of the desktop behind it, and how that is shifted
  const CUT = {
    bar: v => ({ w: 351, h: 60, d: 560, ends: v === 'corners', css: `left:-104px;${v === 'taskbar' ? 'bottom' : 'top'}:0`, look: { dock: 'none' } }),
    dock: v => v === 'side' ? { w: 236, h: 100, d: 590, css: 'left:0;top:0' } : { w: 236, h: 100, d: 590, css: 'left:-177px;bottom:0' },
    corners: () => ({ w: 113, h: 78, d: 1860, css: 'left:-288px;top:-173px', windows: true }),
    titles: () => ({ w: 113, h: 78, d: 1080, css: 'left:-166px;top:-98px', windows: true }),
    motion: () => ({ w: 150, h: 92, d: 300, css: 'left:-132px;top:-46px', windows: true, second: true }),
    variant: (v, i) => ({ w: 102, h: 57, d: 102, css: 'left:0;top:0', keep: 'm-plain', look: DATA.looks[0].variants[i] })
  };
  function fill(id) {
    const l = App.look(), el = parts[id].panel, c = App.cost(), P = DATA.parts, tuned = App.state.tunes.accent ?? 'auto';
    const pictures = $('[data-pictures]', el); if (pictures) { $('.m-opts', pictures).hidden = !l.variants; $('p', pictures).textContent = l.variants ? 'Each one brings its own colors.' : `${words.wall[l.wall]} comes with this look.`; }
    for (const pic of $$('[data-mini]', el)) {
      const [key, i] = pic.dataset.mini.split(':'); if (key === 'variant' && !l.variants) continue;
      const value = tuneOf[key]?.options[i][0], cut = CUT[key](value, +i), look = { ...l, ...cut.look, ...(key === 'variant' ? {} : { [key]: value }) };
      if (pic.desks) { for (const d of pic.desks) d.update(look); continue; }
      pic.style.cssText = `width:${cut.w}px;height:${cut.h}px`; const mini = css => `<span data-keep="m-mini ${cut.keep ?? ''}" style="width:${cut.d}px;${css}"></span>`;
      pic.innerHTML = cut.ends ? `<span class="m-end">${mini('left:0;top:0')}</span><span class="m-end">${mini('right:0;top:0')}</span>` : mini(cut.css);
      pic.desks = $$('[data-keep]', pic).map(d => Desk.mount(d, look, { windows: !!cut.windows, second: !!cut.second }));
    }
    for (const r of $$('[data-key]', el)) {
      const { key, i } = r.dataset, value = tuneOf[key].options[i][0]; r.checked = key === 'accent' ? value === tuned : value === l[key];
      if (key !== 'accent') continue; const base = accentOf(l); // the look's own color is there once, as the first choice
      if (value === 'auto') { r.nextElementSibling.style.background = base; r.parentNode.lastChild.textContent = l.id === 'mywindows' ? 'As in Windows' : 'From the picture'; } else r.parentNode.hidden = value === base;
    }
    for (const s of $$('[data-switch]', el)) s.setAttribute('aria-checked', !!l[s.dataset.switch]);
    const line = $(':scope > .m-cost', el), from = p => p.from[0].toUpperCase() + p.from.slice(1);
    if (id === 'bar' || id === 'dock') line.textContent = c.parts.includes(P.seelen) ? `${l.dock === 'none' ? 'Bar' : l.bar === 'taskbar' ? 'Dock' : 'Bar and dock'}: ${P.seelen.name}, ${P.seelen.memory} MB. ${from(P.seelen)}.` : 'The Windows taskbar needs no extra memory.';
    if (id === 'motion') line.textContent = calm.matches ? 'Animations are off in your Windows settings, so nothing plays here.' : 'Point at a choice to play it.';
    if (id === 'wallpaper') line.textContent = l.moving ? `${P.wallpaper.name}: ${P.wallpaper.memory} MB, ${P.wallpaper.card}% of the graphics card. ${from(P.wallpaper)}.` : 'A still picture needs no extra memory.';
  }
  const accentOf = l => { const base = DATA.looks.find(x => x.id === l.id); return base.variants?.find(v => v.id === l.variant)?.accent ?? base.accent; };
  // Motion is shown by doing it: the window closes and opens the way this choice does
  const MOVES = { soft: [240, 420], quick: [80, 130], off: [0, 0] };
  function play(el, kind) {
    if (!el || calm.matches) return; for (const a of el.getAnimations()) if (a.id === 'm-play') a.cancel();
    const [out, back] = MOVES[kind], rest = 260, time = out + rest + back, there = { opacity: 1, transform: 'none' }, gone = { opacity: 0, transform: 'translateY(8%) scale(.88)' };
    el.animate([{ ...there, offset: 0, easing: 'cubic-bezier(.77,0,.175,1)' }, { ...gone, offset: out / time }, { ...gone, offset: (out + rest) / time, easing: 'cubic-bezier(.23,1,.32,1)' }, { ...there, offset: 1 }], { duration: time, id: 'm-play' });
  }
  const playOption = opt => { const [key, i] = (opt?.dataset.opt ?? '').split(':'); if (key === 'motion') play($('.win', opt), tuneOf.motion.options[i][0]); };
  const playAll = () => $$('[data-opt^="motion"]', app).forEach(playOption);

  // ---------- The bottom line ----------
  let pop = null; const popEl = { costs: $('.m-costs', app), diffs: $('.m-diffs', app) };
  function closePop() { if (!pop) return null; const b = $(`[data-pop="${pop}"]`, app); popEl[pop].classList.remove('open'); popEl[pop].inert = true; b?.setAttribute('aria-expanded', 'false'); pop = null; return b; }
  function openPop(id, b) { const again = pop === id; closePop(); if (again) return; pop = id; app.classList.toggle('m-quick', byKey); popEl[id].inert = false; popEl[id].classList.add('open'); b.setAttribute('aria-expanded', 'true'); }
  const full = l => l.name + (l.variantName ? ', ' + l.variantName : '');
  function drawTime() {
    const list = App.state.history.slice(0, 7), diff = App.changes(), live = App.active(), el = $('.m-time', app);
    if (!list.length && !diff.length) el.innerHTML = '<p class="m-empty" tabindex="-1"><i></i>Nothing to put back. This is your own Windows.</p>';
    else el.innerHTML = `<button class="m-quiet solid" data-all ${diff.length ? '' : 'disabled'}>Put everything back</button><ol class="m-rail${list.length > 4 ? ' tight' : ''}" aria-label="Your changes, oldest first">${list.map((h, i) => ({ h, i })).reverse().map(({ h, i }) => `<li><button class="m-pt${i ? '' : ' now'}" ${i ? `data-back="${i}" aria-label="Go back to ${h.title}, ${h.time}"` : `aria-current="true" aria-label="Now: ${h.title}, ${h.time}"`}><i></i></button><span class="m-tip" aria-hidden="true">${h.title}<small>${h.time}</small></span></li>`).join('')}</ol><p class="m-now">Now: <b>${full(live)}</b></p>${list.length ? `<button class="m-quiet" data-undo aria-label="Undo the last change" title="Undo the last change (Ctrl+Z)">${icon('undo', 16)}Undo</button>` : ''}${diff.length ? `<button class="m-quiet" data-pop="diffs" aria-expanded="${pop === 'diffs'}">${diff.length} ${diff.length === 1 ? 'change' : 'changes'}${icon('up', 16)}</button>` : ''}`;
    const swatch = c => `<i class="m-swatch" style="background:${c}"></i>`;
    popEl.diffs.innerHTML = diff.length ? `<h2>Different from My Windows</h2><ul class="m-list">${diff.map(d => `<li>${icon(d.icon, 20)}<span><b>${d.name}</b><span>${d.color ? swatch(d.to) + ' was ' + swatch(d.from) : `${d.to}, was ${d.from}`}</span></span><button class="m-quiet solid" data-put="${d.key}" aria-label="Put back: ${d.name}">Put back</button></li>`).join('')}</ul>` : '<h2>Nothing to put back</h2><p>This is your own Windows.</p>';
  }
  function drawCosts() {
    const l = App.look(), c = App.cost(), before = App.cost(own).parts, P = Object.values(DATA.parts), cell = (p, list) => ['memory', 'cpu', 'card'].map(k => { const v = list.includes(p) ? p[k] : 0; return `<td class="${v ? '' : 'zero'}">${v}${k === 'memory' ? ' MB' : '%'}</td>`; }).join(''), sum = s => `<td>${s.memory} MB</td><td>${s.cpu}%</td><td>${s.card}%</td>`;
    $('.m-total span', app).innerHTML = `<b>${c.verdict}</b><span>${c.line}</span>`;
    const from = p => p.from === 'goal' ? 'A goal, not measured yet' : p.from[0].toUpperCase() + p.from.slice(1), cols = '<th scope="col">Memory</th><th scope="col">Processor</th><th scope="col">Graphics card</th>';
    popEl.costs.innerHTML = `<h2>What ${l.id === 'mywindows' ? 'your Windows' : l.name} costs</h2><p>${c.line} ${l.id === 'mywindows' && !c.diff.memory ? '' : c.verdict + '.'}</p>
      <div class="m-ram" role="img" aria-label="${c.with.memory} MB of ${DATA.pc.memoryGB} GB"><i style="transform:scaleX(${c.with.memory / 1024 / DATA.pc.memoryGB})"></i></div><p class="m-ramtext"><span>${c.with.memory} MB in use by these parts</span><span>${DATA.pc.memoryGB} GB in this PC</span></p>
      <table class="m-table"><thead><tr><td></td><th colspan="3" scope="colgroup">Without: My Windows</th><th colspan="3" scope="colgroup">With: ${full(l)}</th></tr><tr><td></td>${cols}${cols}</tr></thead>
      <tbody>${P.map(p => `<tr><th scope="row">${p.name}<small>${p.does}</small><small data-from="${from(p)}"></small></th>${cell(p, before)}${cell(p, c.parts)}</tr>`).join('')}</tbody>
      <tfoot><tr><th scope="row">Together</th>${sum(c.without)}${sum(c.with)}</tr></tfoot></table>
      <div class="m-measure"><button class="m-quiet solid" data-measure>${icon('refresh', 16)}<span></span></button><p>This plays a short example. The real one takes 30 to 60 seconds.</p></div>`;
    measuring();
  }
  /** the example measurement goes through the parts one after the other */
  function measuring() {
    const step = App.state.measuring, now = step ? Math.floor((step - 1) / 10) : -1, b = $('[data-measure]', app); if (!b) return;
    $$('tbody tr', popEl.costs).forEach((row, i) => { row.classList.toggle('busy', i === now); const from = $('[data-from]', row); from.textContent = i === now ? 'Measuring now' : from.dataset.from; });
    b.setAttribute('aria-disabled', now >= 0); b.lastChild.textContent = now >= 0 ? 'Measuring' : 'Measure again';
  }

  // ---------- Use it, keep it or go back ----------
  let askedAt = 0;
  function count(first) {
    const s = App.state.keepLeft, line = $('.m-left', app); $('#m-keep-d b').textContent = `${s} ${s === 1 ? 'second' : 'seconds'}.`;
    if (calm.matches) line.style.transform = `scaleX(${s / 15})`; else if (first) { line.getAnimations().forEach(a => a.cancel()); line.animate([{ transform: 'none' }, { transform: 'scaleX(0)' }], { duration: 15000, fill: 'forwards' }); }
  }
  function ask(on) {
    asking = on; closePop(); setHot(null); app.classList.toggle('m-quick', byKey); app.classList.toggle('ask', on); win.classList.toggle('m-asking', on);
    for (const el of [$('.m-top', app), mapEl, foot]) el.inert = on; keepBox.inert = !on; if (on) { askedAt = performance.now(); count(true); $('[data-yes]', app).focus(); }
  }

  // ---------- Drawing the state ----------
  function render(why) {
    const l = App.look(), live = App.active(), c = App.cost(), used = App.isActive(), mine = Object.keys(App.state.tunes).filter(k => k !== 'on');
    app.style.setProperty('--ground', l.ground); app.style.setProperty('--acc', l.accent); app.style.setProperty('--ona', l.on);
    left.update(l); right.update(l); mapEl.classList.toggle('m-plays', !!l.moving);
    for (const r of $$('[data-look]', app)) { const id = r.dataset.look, look = App.look(id), sign = r.nextElementSibling; r.checked = id === l.id; $('.m-used', r.parentNode).hidden = id !== live.id; sign.className = `m-chip w-${look.wall} has-${look.bar}`; sign.style.cssText = picture(look.wall); }
    for (const r of $$('[data-variant]', app)) r.checked = r.dataset.variant === l.variant;
    $('h2', title).textContent = l.name; $('.m-vars', title).hidden = !l.variants; $('.m-line', title).textContent = l.line; $('.m-mine', title).hidden = !mine.length; $('.m-mine span', title).textContent = `You changed ${mine.length} ${mine.length === 1 ? 'thing' : 'things'}.`;
    const P = DATA.parts, seelen = c.parts.includes(P.seelen), tone = App.state.tunes.accent, cost = s => s && `<span class="m-cost">${s}</span>`, plain = s => `<span>${s}</span>`;
    const lines = {
      wallpaper: plain(`${words.wall[l.wall]}, ${words.moving[l.moving].toLowerCase()}`) + cost(l.moving && `${P.wallpaper.memory} MB, ${P.wallpaper.card}% of the card`),
      colors: plain(tone ? tuneOf.accent.options.find(o => o[0] === tone)?.[1] ?? 'As in Windows' : l.id === 'mywindows' ? 'As in Windows' : 'From the picture') + plain(`Glass ${words.glass[l.glass].toLowerCase()}`),
      bar: plain(words.bar[l.bar]) + cost(seelen && l.bar !== 'taskbar' && (l.dock === 'none' ? `${P.seelen.memory} MB` : `Bar and dock, ${P.seelen.memory} MB`)),
      motion: plain(words.motion[l.motion]),
      windows: plain(`${words.corners[l.corners]} corners`) + plain(`${l.titles === 'none' ? 'No' : words.titles[l.titles]} title bars`),
      dock: plain(words.dock[l.dock]) + cost(seelen && l.bar === 'taskbar' && `${P.seelen.memory} MB`)
    };
    for (const p of all) { const changed = KEYS[p.id].some(k => mine.includes(k)); p.label.classList.toggle('mine', changed); p.label.firstChild.innerHTML = `<b>${NAMES[p.id]}</b>${lines[p.id].replaceAll('false', '')}${changed ? '<span class="sr">Changed by you</span>' : ''}`; p.w = p.label.offsetWidth; p.h = p.label.offsetHeight; }
    survey(l); drawTime(); drawCosts();
    $('[data-use]', app).hidden = used; $('.m-is', app).hidden = !used;
    if (at) { const p = parts[at], byHand = p.mode === 'hand'; fill(at); const v = viewOf(at), same = Math.hypot(v.goal.x - p.view.goal.x, v.goal.y - p.view.goal.y) < 1 && v.goal.l === p.view.goal.l; if (!byHand || !same) { p.view = v; if (p.mode !== 'fly' || !same) p.mode = 'pin'; goal = { ...v.goal }; hold = null; } }
    if (why === 'first' || byKey) land(); else wake();
  }
  /** after going back, the map shows the desktop the PC really has */
  function follow() { const a = App.state.active; quiet = true; App.select(a.id); if (a.variant) App.setVariant(a.variant); App.resetTunes(); for (const [k, v] of Object.entries(a.tunes)) if (k !== 'on') App.tune(k, v); quiet = false; }
  App.on(why => {
    if (quiet) return; if (why === 'tick') return count(); if (why === 'measure') return measuring(); if (why === 'apply') return ask(true);
    if (why === 'undo') follow(); if (asking) ask(false); render(why);
    if (why === 'keep') { say(`${full(App.active())} is your desktop now.`); $('.m-is', app).focus(); }
    if (why === 'revert') { say('Your desktop is back as it was.'); $('[data-use]', app).focus(); }
    if (why === 'undo') { say(`Your desktop is now ${full(App.active())}.`); if (!pop && document.activeElement === document.body) ($('.m-time button:not(:disabled)', app) ?? $('.m-empty', app))?.focus(); }
  });

  // ---------- Clicks and keys ----------
  app.addEventListener('pointerdown', e => { byKey = false; if (pop && !e.target.closest('.m-pop, [data-pop]')) { closePop(); if (e.target.closest('.m-map')) e.stopPropagation(); } }, true);
  app.addEventListener('change', e => { const d = e.target.dataset; if (d.look) App.select(d.look); else if (d.variant) App.setVariant(d.variant); else if (d.key) { App.tune(d.key, tuneOf[d.key].options[d.i][0]); if (d.key === 'motion') { play($('.win', left.el), App.look().motion); playOption(e.target.closest('.m-opt')); } } });
  app.addEventListener('click', e => {
    const b = e.target.closest('button'); if (!b) return; const d = b.dataset, key = e.detail === 0;
    if (d.go) go(d.go, key);
    else if ('home' in d) { const was = home(key); if (key && was) parts[was].label.focus(); }
    else if (d.switch) App.tune(d.switch, !App.look()[d.switch]);
    else if ('original' in d) App.resetTunes();
    else if (d.pop) openPop(d.pop, b);
    else if ('use' in d) { byKey ||= key; App.apply(); }
    else if ('yes' in d || 'no' in d) { if (!key && performance.now() - askedAt < 450) return; 'yes' in d ? App.keep() : App.revert(); } // a double click on "Use this look" must not answer the question
    else if (d.back) { quiet = true; for (let i = 1; i < +d.back; i++) App.undoLast(); quiet = false; App.undoLast(); }
    else if ('undo' in d) App.undoLast();
    else if ('all' in d) App.putAllBack();
    else if (d.put) { App.putBack(d.put); ($('.m-diffs [data-put]', app) ?? $('.m-time button:not(:disabled)', app))?.focus(); if (!App.changes().length) closePop(); }
    else if ('measure' in d) App.measure();
  });
  for (const p of all) { p.label.addEventListener('pointerenter', () => setHot(p.id)); p.label.addEventListener('focus', () => p.label.matches(':focus-visible') && setHot(p.id)); for (const t of ['pointerleave', 'blur']) p.label.addEventListener(t, () => hot === p.id && setHot(null)); }
  for (const o of $$('[data-opt^="motion"]', app)) o.addEventListener('pointerenter', () => playOption(o));
  document.addEventListener('keydown', e => {
    if (!['Shift', 'Control', 'Alt', 'Meta'].includes(e.key)) byKey = true;
    if (e.key === 'Escape') { e.preventDefault(); if (asking) return App.revert(); const b = closePop(); if (b) return b.focus(); const was = home(true); if (was) parts[was].label.focus(); return; }
    if (asking) { if (e.repeat) e.preventDefault(); return; } // Enter held down on "Use this look" must not answer the question either
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') { e.preventDefault(); return App.undoLast(); }
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key === '+' || e.key === '=') nudge(0, 0, 1.25); else if (e.key === '-') nudge(0, 0, .8); else if (e.key === '0') home(true);
    else if (e.target === mapEl && e.key.startsWith('Arrow')) { e.preventDefault(); nudge({ ArrowLeft: -90, ArrowRight: 90 }[e.key] ?? 0, { ArrowUp: -90, ArrowDown: 90 }[e.key] ?? 0, 1); }
  });
  render('first');
  document.fonts.ready.then(() => { if (!at && !raf) render('first'); }); // the labels are measured again with the real font
})();
