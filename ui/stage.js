// "Your desk": both screens drawn as a map, and a camera that flies to the part you want to change.
// Three layers: the world (two Desk previews, moved and scaled by the camera), the lines, and everything with words.
// Words live in stage coordinates and get their place from the world in every frame, so they never scale.
//   const stage = Stage.mount(element, { quick: () => true for "without a movement", moved: part => { the camera has a new target } });
(() => {
  'use strict';
  const clamp = (v, lo, hi) => Math.min(Math.max(lo, hi), Math.max(lo, v)), mix = (a, b, t) => a + (b - a) * t;
  const calm = matchMedia('(prefers-reduced-motion: reduce)');
  const words = DATA.words, COST = DATA.parts, tuneOf = Object.fromEntries(DATA.tunes.map(t => [t.key, t]));

  // ---------- The world ----------
  const SW = 1120, SH = 630, EDGE = 8, RX = SW + 40, WW = RX + SW;   // one screen, its frame, where the right screen starts, both together
  const ROW = 56, GAP = 16, ZMAX = Math.log(3);                      // height of a row of labels, distance of a panel to the edge, closest zoom
  const PARTS = ['wallpaper', 'colors', 'bar', 'motion', 'windows', 'dock']; // in reading order: above the screens, then below
  const NAMES = { wallpaper: 'Wallpaper', colors: 'Colors', bar: 'Bar', motion: 'Motion', windows: 'Windows', dock: 'Dock' };
  const KEYS = Object.fromEntries(PARTS.map(p => [p, DATA.tunes.filter(t => t.part === p).map(t => t.key)]));

  // ---------- The choices ----------
  const pics = (key, cls = '') => `<div class="m-opts ${cls}" role="radiogroup" aria-label="${tuneOf[key].name}">${tuneOf[key].options.map(([, name], i) => `<label class="m-opt" data-opt="${key}:${i}"><input class="sr" type="radio" name="m-${key}" data-key="${key}" data-i="${i}"><span class="m-pic" aria-hidden="true" data-mini="${key}:${i}"></span><span class="m-name">${name}${icon('check', 14)}</span></label>`).join('')}</div>`;
  const group = (key, inside) => `<section class="m-group"><h3>${tuneOf[key].name}</h3><p>${tuneOf[key].line}</p>${inside}</section>`;
  const toggle = key => `<div class="m-group"><button class="m-switch" role="switch" data-switch="${key}"><span><b>${tuneOf[key].name}</b><span>${tuneOf[key].line}</span></span><span class="m-knob"><i>${icon('check', 14)}</i></span></button></div>`;
  const tones = `<div class="m-tones" role="radiogroup" aria-label="${tuneOf.accent.name}">${tuneOf.accent.options.map(([v, name], i) => `<label class="m-tone" data-opt="accent:${i}"><input class="sr" type="radio" name="m-accent" data-key="accent" data-i="${i}"><i style="background:${v}">${icon('check', 14)}</i><span>${name}</span></label>`).join('')}</div>`;
  const more = (...links) => `<div class="m-more">${links.map(([page, text]) => `<button class="g-btn" data-page-to="${page}">${text}</button>`).join('')}</div>`;
  const PANEL = {
    bar: pics('bar', 'two') + '<p class="m-fact"></p>' + more(['screens', 'When and where it is there']),
    dock: pics('dock') + '<p class="m-fact"></p>' + more(['apps', 'Choose the apps'], ['screens', 'When and where']),
    windows: group('corners', pics('corners')) + group('titles', pics('titles')),
    colors: group('accent', tones) + toggle('glass') + toggle('dark'),
    motion: group('motion', pics('motion')) + '<p class="m-fact"></p>',
    wallpaper: `<section class="m-group"><h3>${tuneOf.wall.name}</h3><p>${tuneOf.wall.line}</p><div class="m-opts m-walls" role="radiogroup" aria-label="Picture"></div></section>` + toggle('moving') + '<p class="m-fact"></p><button class="g-btn m-engine" data-engine>Open Wallpaper Engine</button>'
  };
  // Which piece of a small desktop shows the difference: size of the box, width of the desktop behind it, and how that is shifted
  const CUT = {
    bar: (v, t) => { const w = t ? 286 : 351; return { w, h: t ? 52 : 60, d: 560, ends: v === 'corners' || v === 'strip', css: `left:${(w - 560) / 2}px;${v === 'taskbar' ? 'bottom' : 'top'}:0`, look: { dock: 'none' } }; },
    dock: (v, t) => { const w = t ? 192 : 236; return { w, h: t ? 84 : 100, d: 590, css: v === 'side' ? 'left:0;top:0' : `left:${(w - 590) / 2}px;bottom:0` }; },
    corners: (v, t) => ({ w: t ? 98 : 118, h: t ? 60 : 74, d: 2600, css: 'left:-418px;top:-256px', windows: true }),
    titles: (v, t) => ({ w: t ? 98 : 118, h: t ? 60 : 74, d: 700, css: 'left:-350px;top:-68px', windows: true }),
    motion: (v, t) => ({ w: t ? 132 : 158, h: t ? 78 : 92, d: 270, css: `left:-${t ? 104 : 88}px;top:-${t ? 42 : 36}px`, windows: true, second: true }),
    wall: (v, t) => ({ w: t ? 92 : 106, h: t ? 52 : 60, d: t ? 93 : 107, css: 'left:0;top:0', keep: 'm-plain', look: App.wallOf(v) })
  };
  const accentOf = l => l.wall === 'own' && l.id === 'mywindows' ? App.state.own.accent : App.wallOf(l.wall).accent;
  /** the pictures to choose from: the user's own first, then those of the app, then those the user has added */
  const wallsNow = () => ['own', 'engine', ...Object.keys(DATA.walls)];
  const cap = s => s[0].toUpperCase() + s.slice(1), autoName = l => l.ownAccent ? 'As in Windows' : 'From the picture';

  function mount(map, { quick, moved, open }) {
    map.classList.add('m-map'); map.tabIndex = 0; map.dataset.at = '';
    map.setAttribute('aria-label', 'Map of your two screens. Arrow keys move it, plus and minus zoom, Escape shows the whole desk.');
    map.innerHTML = `<div class="m-dots"></div>
      <div class="m-world" aria-hidden="true"><div class="m-screen" style="left:0"><div data-keep="m-desk"></div></div><div class="m-screen" style="left:${RX}px"><div data-keep="m-desk"></div></div></div>
      <svg class="m-wires" aria-hidden="true">${PARTS.map(p => `<g data-p="${p}"><path class="shade"/><path class="wire"/><circle r="3.5"/></g>`).join('')}</svg>
      <div class="m-over">
        <i class="m-frame"></i><i class="m-frame"></i>
        <span class="m-place"><span></span></span><span class="m-place"><span></span></span>
        <p class="m-hint">Drag to move, turn the wheel to zoom.</p>
        ${PARTS.map(p => `<button class="m-label" data-go="${p}"><span></span></button>`).join('')}
        ${PARTS.map(p => `<section class="m-panel" data-panel="${p}" aria-label="${NAMES[p]}" inert>${PANEL[p]}</section>`).join('')}
        <button class="m-whole" data-home inert><span class="m-tiny" aria-hidden="true"><i></i><i></i><span></span></span>Whole desk<kbd>Esc</kbd></button>
      </div>`;
    const $ = (s, root = map) => root.querySelector(s), $$ = (s, root = map) => [...root.querySelectorAll(s)];
    const world = $('.m-world'), dots = $('.m-dots'), whole = $('.m-whole'), places = $$('.m-place'), frames = $$('.m-frame'), tiny = $('.m-tiny span');
    const [left, right] = $$('.m-screen > div').map((el, i) => Desk.mount(el, App.look(), { second: !i }));
    const parts = Object.fromEntries(PARTS.map(id => {
      const g = $(`.m-wires [data-p="${id}"]`), zero = () => ({ x: 0, y: 0, low: 0, shift: 0 });
      return [id, { id, label: $(`[data-go="${id}"]`), panel: $(`[data-panel="${id}"]`), g, shade: g.children[0], wire: g.children[1], dot: g.children[2], a: zero(), to: zero(), tip: { x: 0, y: 0 }, off: { x: 0, y: 0 }, mode: 'pin', f: 0, view: null, boxes: [], w: 0, h: 0 }];
    })), all = PARTS.map(id => parts[id]);

    // ---------- The camera ----------
    // Everything that moves is a critically damped spring. A new goal in the middle of a flight keeps the speed, so nothing jumps.
    let MW = 0, MH = 0, HOME = { x: WW / 2, y: SH / 2, l: Math.log(.36) }, line = 28, tight = false; // the stage, the whole desk in it (l = logarithm of the zoom), length of the lines
    const cam = { ...HOME }, W = 18;                // W = 18 lands in about 300 ms
    let goal = null, hold = null, coast = false;    // a flight, a zoom that keeps one point under the pointer, gliding on after a flick
    let at = null, hot = null, drag = null, raf = 0, last = 0, deaf = 0, settle = 0, geo = {};
    function pull(o, k, to, dt, w = W, near = .002) {
      const v = 'v_' + k, d = o[k] - to, s = o[v] || 0;
      if (Math.abs(d) < near && Math.abs(s) < near * 25) { o[k] = to; o[v] = 0; return false; }
      const c = (s + w * d) * dt, e = Math.exp(-w * dt); o[k] = to + (d + c) * e; o[v] = (s - w * c) * e; return true;
    }
    const limits = z => [-.3 * MW / z, WW + .3 * MW / z, -.3 * MH / z, SH + .3 * MH / z]; // the middle of the view stays here, so the screens are never lost
    const soft = (v, lo, hi) => v < lo ? lo - (lo - v) * .35 : v > hi ? hi + (v - hi) * .35 : v;
    const seen = (p, z = Math.exp(cam.l)) => ({ x: (p.x - cam.x) * z + MW / 2, y: (p.y - cam.y) * z + MH / 2 });
    const farthest = () => HOME.l + Math.log(.85);

    /** the stage has a new size: fits both screens and both rows of labels into it */
    function measure() {
      const w = map.clientWidth, h = map.clientHeight; if (!w || !h || (w === MW && h === MH)) return false;
      const side = clamp(w * .028, 16, 56), z = Math.min((w - 2 * side) / (WW + 2 * EDGE), (h - 2 * ROW - 2 * 28 - 40) / (SH + 2 * EDGE), 1.2);
      MW = w; MH = h; tight = w < 820; HOME = { x: WW / 2, y: SH / 2, l: Math.log(z) }; line = Math.round(clamp((h - (SH + 2 * EDGE) * z - 2 * ROW) / 6, 28, 48));
      return true;
    }
    function moveCamera(dt) {
      if (drag?.moved) return true;
      if (goal) {
        // a long way at a high zoom: the camera rises a little on the way, like a real flight
        const far = Math.hypot(goal.x - cam.x, goal.y - cam.y) * Math.exp(cam.l) / MW, hop = Math.min(.9, Math.max(0, far - .35) * .9);
        const x = pull(cam, 'x', goal.x, dt, W, .15), y = pull(cam, 'y', goal.y, dt, W, .15), l = pull(cam, 'l', goal.l - hop, dt, W, .0006);
        if (!x && !y && !l) { goal = null; if (at === 'motion') playAll(); } return true;
      }
      if (hold) {
        const more = pull(cam, 'l', hold.l, dt, 26, .0006), z = Math.exp(cam.l), x = hold.wx - (hold.px - MW / 2) / z, y = hold.wy - (hold.py - MH / 2) / z;
        cam.x = x; cam.y = y; if (!more) { hold = null; coast = true; cam.v_x = cam.v_y = 0; } return true;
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
      if (at && parts[at].mode === 'hand' && !goal) { const q = seen(parts[at].view.hit); if (q.x < -120 || q.x > MW + 120 || q.y < -120 || q.y > MH + 120) turn(null); } // dragged far away: the part is no longer chosen
      place(busy); raf = busy ? requestAnimationFrame(tick) : 0;
    }
    function wake() {
      if (calm.matches && !drag) { land(); return void map.animate({ opacity: [.5, 1] }, 120); }
      if (!raf) { last = performance.now(); raf = requestAnimationFrame(tick); }
    }
    /** everything stands where it wants to be, without a movement (keyboard, reduced motion, new size) */
    function land() {
      if (goal) Object.assign(cam, goal); else if (hold) { cam.l = hold.l; const z = Math.exp(cam.l); cam.x = hold.wx - (hold.px - MW / 2) / z; cam.y = hold.wy - (hold.py - MH / 2) / z; }
      if (coast || hold) { const [x0, x1, y0, y1] = limits(Math.exp(cam.l)); cam.x = clamp(cam.x, x0, x1); cam.y = clamp(cam.y, y0, y1); }
      goal = hold = null; coast = false; cam.v_x = cam.v_y = cam.v_l = 0;
      for (const p of all) {
        for (const k of ['x', 'y', 'low', 'shift']) { p.a[k] = p.to[k]; p.a['v_' + k] = 0; } p.f = at === p.id ? 1 : 0; p.v_f = 0;
        if (p.view) { Object.assign(p.tip, p.view.hit); p.tip.v_x = p.tip.v_y = 0; if (p.mode === 'hand' && at === p.id) { const q = seen(p.view.hit); p.off.x = q.x - p.ref.x; p.off.y = q.y - p.ref.y; } else { p.off.x = p.off.y = p.off.v_x = p.off.v_y = 0; p.mode = 'pin'; } }
      }
      cancelAnimationFrame(raf); raf = 0; place(false);
    }
    // translate3d gives every moving thing its own layer, all the time. Switching will-change on and off made the browser lose strips of the window after a flight.
    const move = (el, x, y) => { el.style.transform = `translate3d(${x}px, ${y}px, 0)`; };
    function place(moving) {
      if (!MW) return;
      const z = Math.exp(cam.l), r = moving ? v => v : Math.round, tx = r(MW / 2 - cam.x * z), ty = r(MH / 2 - cam.y * z), X = v => tx + v * z, Y = v => ty + v * z;
      world.style.transform = `translate3d(${tx}px, ${ty}px, 0) scale(${z})`;
      // the dots keep about the same distance at every zoom
      let s = 60 * z; while (s < 16) s *= 2; while (s >= 32) s /= 2;
      dots.style.cssText = `--f:${((s - 16) / 16).toFixed(3)};background-size:${s}px ${s}px,${s * 2}px ${s * 2}px;background-position:${tx - s / 2}px ${ty - s / 2}px,${tx - s}px ${ty - s}px`;
      const up = Y(0) - EDGE * z, down = Y(SH) + EDGE * z;
      move(places[0], r(X(SW)), r(up - 23)); move(places[1], r(X(WW)), r(up - 23));
      for (const p of all) {
        const low = p.a.low, ax = X(p.a.x), ay = Y(p.a.y), lx = ax - p.a.shift, ly = mix(up - line - ROW, down + line, low);
        move(p.label, r(lx), r(ly));
        let sx = ax, sy = low < .5 ? ly + p.h + 5 : ly - 5, ex = ax, ey = ay;
        if (p.view && p.f > 0) {
          const v = p.view, px = v.panel.x + p.off.x, py = v.panel.y + p.off.y; move(p.panel, r(px), r(py));
          sx = mix(sx, px + v.start.x, p.f); sy = mix(sy, py + v.start.y, p.f); ex = mix(ex, X(p.tip.x), p.f); ey = mix(ey, Y(p.tip.y), p.f);
        }
        const lost = at ? at !== p.id : lx > MW - 8 || lx + p.w < 8 || ly > MH - 8 || ly + p.h < 8 || ay < -4 || ay > MH + 4;
        if (p.lost !== lost) { p.lost = lost; p.g.classList.toggle('away', lost); }
        const gone = !!at || lost; if (p.gone !== gone) { p.gone = gone; p.label.classList.toggle('away', gone); p.label.inert = gone; }
        if (Math.abs(ey - sy) < 2) ey = sy; const h = v => Math.floor(v) + .5, d = `M${h(sx)} ${h(sy)}V${h(ey)}${Math.abs(ex - sx) > .5 ? 'H' + h(ex) : ''}`; // a line that is nearly level is level
        p.shade.setAttribute('d', d); p.wire.setAttribute('d', d); p.dot.setAttribute('cx', h(ex)); p.dot.setAttribute('cy', h(ey));
      }
      frames.forEach((m, i) => { const b = hot && hot !== at && !drag ? parts[hot].boxes[i] : null; m.classList.toggle('on', !!b); if (b) { move(m, X(b.x) - 4, Y(b.y) - 4); m.style.width = b.w * z + 8 + 'px'; m.style.height = b.h * z + 8 + 'px'; m.style.borderRadius = Math.max(2, (b.r || 0) * z + 4) + 'px'; } });
      const t = 29 / SW, far = !!at || Math.abs(cam.l - HOME.l) > .04 || Math.hypot(cam.x - HOME.x, cam.y - HOME.y) * z > 24;
      move(tiny, 6 + (cam.x - MW / 2 / z) * t, 7 + (cam.y - MH / 2 / z) * t); tiny.style.width = MW / z * t + 'px'; tiny.style.height = MH / z * t + 'px';
      if (at) move(whole, ...parts[at].view.foot); else if (whole.inert) move(whole, GAP, MH - GAP - 40);
      if (whole.inert === far) { whole.inert = !far; whole.classList.toggle('open', far); map.classList.toggle('m-far', far); }
    }

    // ---------- Where the parts are ----------
    const boxOf = (el, desk, ox) => { let x = ox, y = 0; for (let n = el; n && n !== desk; n = n.offsetParent) { x += n.offsetLeft; y += n.offsetTop; } const w = el.offsetWidth, h = el.offsetHeight; return { x: el.matches('.island, .float') ? x - w / 2 : x, y, w, h }; };
    function survey(l) {
      const R = right.el, one = s => { const el = $(s, R); return el ? boxOf(el, R, RX) : null; }, mid = RX + SW / 2;
      const bars = $$('.bar', R).map(e => boxOf(e, R, RX)), dock = one('.dock'), term = one('.term'), model = one('.model'), logo = one('.logo'), slice = one('.model .side b'), second = boxOf($('.model', left.el), left.el, 0), low = l.bar === 'taskbar', round = l.corners * .58;
      geo = { bars, dock, term, model, logo, slice, second, low, mid };
      const set = (id, x, y, lower, boxes, none = false) => { Object.assign(parts[id].to, { x, y, low: lower ? 1 : 0 }); parts[id].boxes = boxes; parts[id].g.classList.toggle('none', none); };
      set('wallpaper', 280, 250, false, [{ x: 0, y: 0, w: SW, h: SH }, { x: RX, y: 0, w: SW, h: SH }]);
      set('colors', logo.x + logo.w - 8, logo.y, false, [logo]);
      set('bar', low ? RX + 795 : l.bar === 'corners' ? bars[0].x + 12 : mid, low ? bars[0].y : l.bar === 'corners' ? bars[0].y : 0, low, bars.map(b => ({ ...b, r: l.bar === 'corners' ? 12 : l.bar === 'island' ? 9 : 0 })));
      set('motion', second.x + 24, second.y + second.h, true, [{ ...second, r: round }]);
      set('windows', term.x + 24, term.y + term.h, true, [{ ...term, r: round }, { ...model, r: round }]);
      if (l.dock === 'float') set('dock', mid, dock.y + dock.h, true, [{ ...dock, r: 12 }]);
      else if (l.dock === 'side') set('dock', dock.x + dock.w / 2, dock.y + dock.h, true, [dock]);
      else set('dock', low ? RX + 40 : mid, low ? SH - 58 : SH - 28, true, [low ? { x: RX, y: 20, w: 35, h: SH - 48 } : { x: mid - 128, y: SH - 47, w: 256, h: 40, r: 12 }], true);
      // labels in one row never touch: the left one gives way, but stays above its own line
      const z = Math.exp(HOME.l);
      for (const lower of [0, 1]) {
        let edge = MW - 16;
        for (const p of all.filter(p => p.to.low === lower).sort((a, b) => b.to.x - a.to.x)) { const x = (p.to.x - HOME.x) * z + MW / 2; p.to.shift = clamp(x + p.w - edge, 0, p.w - 8); edge = x - p.to.shift - 18; }
      }
    }
    /** where the camera flies for a part, where its choices stand then, and where the line runs */
    function viewOf(id) {
      const { bars, dock, term, model, slice, second, low, mid } = geo, el = parts[id].panel, w = el.offsetWidth, h = el.offsetHeight, l = App.look();
      const cx = Math.round((MW - w) / 2), cy = Math.round((MH - h) / 2), rx = MW - GAP - w, by = MH - GAP - h, home = { tl: [GAP, GAP], bl: [GAP, MH - GAP - 40], br: [MW - GAP - whole.offsetWidth, MH - GAP - 40] };
      let z, from, to, panel, hit, start, foot = home.bl; // the world point "from" comes to the stage point "to"
      const sx = x => (x - from.x) * z + to.x - panel.x, sy = y => (y - from.y) * z + to.y - panel.y;
      if (id === 'bar') { // choices on top, the bar right below them
        panel = { x: cx, y: GAP }; const top = GAP + h + 44;
        z = l.bar === 'island' ? clamp(.72 * MW / bars[0].w, 1.2, 2.6) : clamp((MW - 40) / (SW + 2 * EDGE), .55, 1.7);
        if (low) { from = { x: mid, y: SH }; to = { x: MW / 2, y: Math.max(MH - 72, top + 40) }; hit = { x: mid + Math.min(235, (w / 2 - 24) / z), y: bars[0].y }; }
        else { from = { x: mid, y: 0 }; to = { x: MW / 2, y: top }; hit = l.bar === 'corners' ? { x: bars[0].x + bars[0].w / 2, y: bars[0].y } : { x: mid, y: 0 }; }
        start = { x: sx(hit.x), y: h };
        if (start.x < 24) { // the left corner is not in the middle below the choices: straight down to its edge, or around to its side
          const x = bars[0].x + bars[0].w, near = sx(x) - 10 >= 16; start.x = near ? 16 : 24; hit = near ? { x: (16 + panel.x - to.x) / z + from.x, y: bars[0].y } : { x, y: bars[0].y + bars[0].h / 2 };
        }
      } else if (id === 'dock') { // choices at the bottom, the dock above them
        panel = { x: cx, y: by }; foot = home.tl;
        if (l.dock === 'side') { z = clamp((by - 48) / (dock.y + 240), .7, 2.2); from = { x: RX, y: 0 }; to = { x: Math.round(MW * .37), y: 24 }; hit = { x: dock.x + dock.w, y: dock.y + 164 }; start = { x: clamp(sx(hit.x) + 56, 24, w - 24), y: 0 }; }
        else { z = clamp(.6 * MW / 257, 1.3, 2.8); from = { x: mid, y: SH }; to = { x: MW / 2, y: by - 52 }; hit = { x: mid, y: dock ? dock.y + dock.h : SH - 28 }; start = { x: w / 2, y: 0 }; }
      } else if (id === 'motion') { // a window that shows how things move, above the choices
        panel = { x: cx, y: by }; foot = home.tl; z = clamp((by - 32 - 24) / (second.h + 12), .4, 2.2);
        from = { x: second.x + second.w / 2 - 60, y: second.y + second.h }; to = { x: MW / 2, y: by - 32 }; hit = { x: second.x + second.w / 2, y: from.y }; start = { x: sx(hit.x), y: 0 };
      } else if (id === 'windows') { // both windows, or at least where they meet: there the corners and both title bars are close together
        const free = rx - GAP, all = { x: term.x, y: term.y, w: model.x + model.w - term.x, h: model.y + model.h - term.y }, fit = Math.min((free - 64) / all.w, (MH - 72) / all.h, 2);
        hit = { x: term.x + term.w, y: (term.y + model.y) / 2 };
        if (fit > .9) { z = fit; from = { x: all.x + all.w / 2, y: all.y + all.h / 2 }; to = { x: GAP / 2 + free / 2, y: MH / 2 }; } else { z = 1.2; from = hit; to = { x: free * .6, y: MH * .32 }; }
        panel = { x: rx, y: 0 }; panel.y = Math.round(clamp(cy, Math.max(GAP, sy(hit.y) - h + 16), Math.min(by, sy(hit.y) - 16))); start = { x: 0, y: clamp(sy(hit.y), 16, h - 16) };
      } else if (id === 'colors') { // the window with the accent color, and the dock for the glass
        const free = rx - GAP; z = clamp(Math.min((free - 56) / model.w, (MH - 56) / 470), .7, 2);
        from = { x: model.x + model.w, y: (model.y + SH + 20) / 2 }; to = { x: rx - 44, y: MH / 2 }; hit = { x: slice.x + slice.w, y: slice.y + slice.h / 2 };
        panel = { x: rx, y: cy }; start = { x: 0, y: clamp(sy(hit.y), 16, h - 16) }; hit.y = (start.y + panel.y - to.y) / z + from.y;
      } else { // wallpaper: the left screen, where no bar is in the way
        const side = GAP + w, free = MW - side, full = (free - 96) / (SW + 2 * EDGE); z = clamp((MH - 80) / (SH + 2 * EDGE), .45, 1.6); if (full >= .8) z = Math.min(z, full);
        from = { x: full >= .8 ? SW / 2 : 0, y: SH / 2 }; to = { x: full >= .8 ? side + free / 2 : side + 48, y: MH / 2 }; panel = { x: GAP, y: cy }; foot = home.br; hit = { x: 90, y: SH / 2 }; start = { x: w, y: h / 2 };
      }
      const g = { x: from.x - (to.x - MW / 2) / z, y: from.y - (to.y - MH / 2) / z, l: Math.log(z) };
      return { goal: g, panel, foot, start, hit, land: { x: (hit.x - g.x) * z + MW / 2, y: (hit.y - g.y) * z + MH / 2 } };
    }

    // ---------- Flying ----------
    const pinned = p => { if (p?.view) { const q = seen(p.view.hit); p.ref = { x: q.x - p.off.x, y: q.y - p.off.y }; p.mode = 'hand'; } }; // from now on the choices move with the world
    /** the camera has a new target: the open panel, the moving picture and the list on the left follow */
    function turn(id) {
      if (at === id) return; at = id; map.dataset.at = id ?? ''; setHot(null); drift();
      for (const p of all) { p.panel.classList.toggle('open', id === p.id); p.panel.inert = id !== p.id; }
      moved(id);
    }
    function fly(to, jump) { goal = { ...to }; hold = null; coast = false; map.classList.toggle('m-quick', !!jump); jump ? land() : wake(); }
    function go(id, jump = false) {
      const p = parts[id]; if (at && at !== id) pinned(parts[at]);
      fill(id); p.view = viewOf(id); if (p.f < .01) Object.assign(p.tip, p.view.hit); p.mode = 'fly'; turn(id); fly(p.view.goal, jump);
    }
    function home(jump = false) { const was = at; if (at) pinned(parts[at]); turn(null); fly(HOME, jump); return was; }
    function setHot(id) { if (hot === id) return; hot = id; for (const p of all) { p.label.classList.toggle('hot', p.id === id); p.g.classList.toggle('hot', p.id === id); } if (!raf) place(false); }
    function drift() { map.classList.remove('m-drift'); if (at === 'wallpaper' && App.moves(App.look())) { void map.offsetWidth; map.classList.add('m-drift'); } }

    // ---------- Drag, flick, wheel ----------
    const point = e => { const b = map.getBoundingClientRect(), k = b.width / MW; return { x: (e.clientX - b.left) / k, y: (e.clientY - b.top) / k }; };
    const partAt = el => { const hit = el.closest?.('.m-world [data-part]'); if (!hit) return null; if (hit.dataset.part !== 'windows') return hit.dataset.part; return left.el.contains(hit) ? 'motion' : el.closest('.logo, .model .side b') ? 'colors' : 'windows'; };
    map.addEventListener('pointerdown', e => {
      map.classList.remove('m-quick'); if (e.button || e.target.closest('.m-panel, .m-over button, .m-over label')) return;
      const p = point(e); drag = { x: p.x, y: p.y, cx: cam.x, cy: cam.y, part: partAt(e.target), moved: false, trail: [] };
      if (at && goal) pinned(parts[at]); goal = hold = null; coast = false; cam.v_x = cam.v_y = cam.v_l = 0; // a touch catches the camera in the middle of a flight
    });
    addEventListener('pointermove', e => {
      if (!MW || map.hidden) return;
      if (!drag) { if (map.contains(e.target) && !e.target.closest('.m-over button')) setHot(partAt(e.target)); else if (!e.target.closest?.('.m-label')) setHot(null); return; }
      const p = point(e), now = performance.now();
      if (!drag.moved) { if (Math.hypot(p.x - drag.x, p.y - drag.y) < 5) return; drag.moved = true; drag.x = p.x; drag.y = p.y; if (at) pinned(parts[at]); map.classList.add('m-dragging'); try { map.setPointerCapture(e.pointerId); } catch {} }
      const z = Math.exp(cam.l), [x0, x1, y0, y1] = limits(z);
      cam.x = soft(drag.cx - (p.x - drag.x) / z, x0, x1); cam.y = soft(drag.cy - (p.y - drag.y) / z, y0, y1);
      drag.trail.push({ t: now, x: cam.x, y: cam.y }); while (drag.trail.length > 2 && drag.trail[0].t < now - 90) drag.trail.shift(); wake();
    });
    const letGo = e => {
      if (!drag) return; const d = drag; drag = null; map.classList.remove('m-dragging');
      if (!d.moved) { if (e.type === 'pointerup') d.part ? go(d.part) : home(); return; }
      const a = d.trail[0], b = d.trail.at(-1), t = (b.t - a.t) / 1000, still = performance.now() - b.t > 60 || t < .008 || calm.matches;
      cam.v_x = still ? 0 : (b.x - a.x) / t; cam.v_y = still ? 0 : (b.y - a.y) / t; coast = true; wake();
    };
    addEventListener('pointerup', letGo); addEventListener('pointercancel', letGo);
    map.addEventListener('wheel', e => {
      const box = e.target.closest('.m-panel'); if (box && box.scrollHeight > box.clientHeight + 1) return; // a panel that is too long scrolls
      e.preventDefault(); const now = performance.now(), by = e.deltaY * (e.deltaMode ? 33 : 1); if (now < deaf || drag || !by) return; map.classList.remove('m-quick');
      if (by > 0 && at) { deaf = now + 350; return void home(); }
      const p = point(e), z = Math.exp(cam.l), from = hold ? hold.l : cam.l; goal = null; coast = false; if (at && parts[at].mode !== 'hand') pinned(parts[at]);
      hold = { l: clamp(from - by * (e.ctrlKey ? .01 : .0022), farthest(), ZMAX), px: p.x, py: p.y, wx: cam.x + (p.x - MW / 2) / z, wy: cam.y + (p.y - MH / 2) / z }; wake();
      clearTimeout(settle); settle = setTimeout(() => { if (!at && !goal && !drag && (hold ? hold.l : cam.l) < HOME.l + .06) home(); }, 180); // zoomed all the way out: the whole desk comes back to the middle
    }, { passive: false });
    function nudge(dx, dy, k) { const z = Math.exp(cam.l); if (at) pinned(parts[at]); map.classList.add('m-quick'); cam.l = clamp(cam.l + Math.log(k), farthest(), ZMAX); cam.x += dx / z; cam.y += dy / z; goal = hold = null; coast = true; land(); }

    // ---------- The panels ----------
    function fill(id) {
      const l = App.look(), el = parts[id].panel, uses = App.cost().parts, tuned = App.state.tunes.accent ?? 'auto';
      if (id === 'wallpaper') { // built again when the user has added or removed a picture
        const list = $('.m-walls', el), all = wallsNow(), key = all.map(w => w + App.wallOf(w).name).join('|') + DATA.pc.engine;
        if (list.dataset.all !== key) { list.dataset.all = key; list.innerHTML = all.map(w => w === 'engine' && !DATA.pc.engine ? `<button class="m-add" data-engine><span>${icon('play', 22)}</span><b>Animated</b></button>` : `<label class="m-opt" data-opt="wall:${w}"><input class="sr" type="radio" name="m-wall" data-wall="${w}"><span class="m-pic" aria-hidden="true" data-mini="wall:${w}"></span><span class="m-name"><span></span>${icon('check', 14)}</span>${w === 'engine' ? `<i class="m-live">${icon('play', 11)}</i>` : ''}${App.wallOf(w).mine ? `<button class="m-drop" data-drop="${w}" aria-label="Remove this picture">${icon('close', 12)}</button>` : ''}</label>`).join('') + `<button class="m-add" data-add ${App.pick ? '' : 'disabled'}><span>${icon('plus', 22)}</span><b>Add yours</b></button>`; for (const n of $$('.m-name > span', list)) n.textContent = App.wallOf(n.closest('.m-opt').dataset.opt.slice(5)).name; }
        for (const r of $$('[data-wall]', list)) r.checked = r.dataset.wall === l.wall;
      }
      for (const pic of $$('[data-mini]', el)) {
        const [key, i] = pic.dataset.mini.split(':');
        const value = key === 'wall' ? i : tuneOf[key].options[i][0], cut = CUT[key](value, tight), look = { ...l, ...cut.look, [key]: value };
        if (pic.desks && pic.tight === tight) { for (const d of pic.desks) d.update(look); continue; }
        pic.tight = tight; pic.style.cssText = `width:${cut.w}px;height:${cut.h}px`; const mini = css => `<span data-keep="${cut.keep ?? ''}" style="width:${cut.d}px;${css}"></span>`;
        pic.innerHTML = cut.ends ? `<span class="m-end">${mini('left:0;top:0')}</span><span class="m-end">${mini('right:0;top:0')}</span>` : mini(cut.css);
        pic.desks = $$('[data-keep]', pic).map(d => Desk.mount(d, look, { windows: !!cut.windows, second: !!cut.second }));
      }
      for (const r of $$('[data-key]', el)) {
        const { key, i } = r.dataset, value = tuneOf[key].options[i][0]; r.checked = key === 'accent' ? value === tuned : value === l[key];
        if (key !== 'accent') continue; const base = accentOf(l); // the look's own color is there once, as the first choice
        if (value === 'auto') { r.nextElementSibling.style.background = base; r.parentNode.lastChild.textContent = autoName(l); } else r.parentNode.hidden = value === base;
      }
      for (const s of $$('[data-switch]', el)) { const k = s.dataset.switch; s.setAttribute('aria-checked', !!l[k]); s.parentNode.hidden = !App.tunes.some(t => t.key === k) || (k === 'moving' && !App.canMove(l)); }
      const fact = $('.m-fact', el);
      if (id === 'bar' || id === 'dock') fact.textContent = uses.includes(COST.bars) ? `Bar and dock together: ${COST.bars.memory} MB, ${COST.bars.from}. This app draws them itself.` : 'The Windows taskbar needs nothing extra.';
      if (id === 'motion') fact.textContent = calm.matches ? 'Animations are off in your Windows settings, so nothing plays here.' : 'Point at a choice to see how a window flies on the canvas.';
      if (id === 'wallpaper') fact.textContent = App.moves(l) ? `${COST.wallpaper.memory} MB and ${COST.wallpaper.card}% of the graphics card, ${COST.wallpaper.from}.` : DATA.pc.engine && DATA.pc.engineOwn && !App.canMove(l) ? 'A still picture. Wallpaper Engine rests while it is there.' : l.wall === 'engine' ? 'It stands still now.' : DATA.pc.engine ? 'A still picture needs nothing extra.' : 'A still picture needs nothing extra. Animated ones need Wallpaper Engine, a paid program on Steam.'; if (id === 'wallpaper') { const b = $('.m-engine', el); b.hidden = l.wall !== 'engine' || !DATA.pc.engine; b.disabled = !App.openEngine; }
    }
    // Motion is shown by doing it: a window flies to another place and back, as it will on the canvas
    const TIME = { soft: 420, quick: 130, off: 0 };
    function play(el, kind) {
      if (!el || calm.matches) return; for (const a of el.getAnimations()) if (a.id === 'm-play') a.cancel();
      const fly = TIME[kind], rest = 320, time = fly * 2 + rest, there = { transform: 'none' }, away = { transform: 'translate(-34%, -7%) scale(.86)' }, how = 'cubic-bezier(.77, 0, .175, 1)';
      el.animate([{ ...there, offset: 0, easing: how }, { ...away, offset: fly / time }, { ...away, offset: (fly + rest) / time, easing: how }, { ...there, offset: 1 }], { duration: time, id: 'm-play' });
    }
    const playOption = opt => { const [key, i] = (opt?.dataset.opt ?? '').split(':'); if (key === 'motion') play($('.win', opt), tuneOf.motion.options[i][0]); };
    const playAll = () => { play($('.win', left.el), App.look().motion); $$('[data-opt^="motion"]').forEach(playOption); };

    // ---------- Drawing the state ----------
    let shown = {}; // what the map showed last, to see what is new
    function render(still = false) {
      if (map.hidden) return; measure(); if (!MW) return;
      const l = App.look(), uses = App.cost().parts, mine = Object.keys(App.state.tunes), tone = App.state.tunes.accent, now = still || quick(), screens = DATA.pc.screens;
      places[0].firstChild.textContent = screens.length > 1 ? (screens.find(s => !s.main) ?? screens[0]).name : 'A second screen, when there is one'; places[1].firstChild.textContent = (screens.find(s => s.main) ?? screens.at(-1)).name;
      map.classList.toggle('m-quick', now); left.update(l, still); right.update(l, still);
      const own = uses.includes(COST.bars), cost = s => s ? `<small>${s}</small>` : '', plain = s => `<span>${s}</span>`, MB = COST.bars.memory + ' MB';
      const lines = {
        wallpaper: plain(App.word('wall', l) + (App.moves(l) ? ', moving' : '')) + cost(App.moves(l) && `${COST.wallpaper.memory} MB, ${COST.wallpaper.card}% of the card`),
        colors: plain(tone && tone !== 'auto' ? tuneOf.accent.options.find(o => o[0] === tone)?.[1] ?? 'As in Windows' : autoName(l)) + plain(`Glass ${words.glass[l.glass].toLowerCase()}, ${words.dark[l.dark].toLowerCase()} windows`),
        bar: plain(words.bar[l.bar]) + cost(own && l.bar !== 'taskbar' && (l.dock === 'none' ? MB : `Bar and dock, ${MB}`)),
        motion: plain(words.motion[l.motion]),
        windows: plain(`${words.corners[l.corners]} corners`) + plain(`${words.titles[l.titles]} title bars`),
        dock: plain(words.dock[l.dock]) + cost(own && l.bar === 'taskbar' && MB)
      };
      for (const p of all) { const changed = KEYS[p.id].some(k => mine.includes(k)); p.label.classList.toggle('mine', changed); p.label.firstChild.innerHTML = `<b>${NAMES[p.id]}</b>${lines[p.id]}${changed ? '<span class="sr">Changed by you</span>' : ''}`; p.w = p.label.offsetWidth; p.h = p.label.offsetHeight; }
      survey(l);
      if (at) {
        const p = parts[at], old = p.view; fill(at); p.view = viewOf(at); const same = Math.hypot(p.view.goal.x - old.goal.x, p.view.goal.y - old.goal.y) < 1 && Math.abs(p.view.goal.l - old.goal.l) < .001;
        if (p.mode === 'hand' && same) p.view = old; else { p.mode = p.mode === 'fly' && same ? 'fly' : 'pin'; goal = { ...p.view.goal }; hold = null; }
      } else if (MW !== shown.w || MH !== shown.h) goal = { ...HOME };
      if (at === 'wallpaper' && App.moves(l) !== shown.moving) drift();
      if (at === 'motion' && l.motion !== shown.motion && shown.motion) play($('.win', left.el), l.motion);
      shown = { w: MW, h: MH, moving: App.moves(l), motion: l.motion };
      now ? land() : wake();
    }
    new ResizeObserver(() => { if (map.clientWidth && (map.clientWidth !== MW || map.clientHeight !== MH)) render(true); }).observe(map);

    // ---------- Clicks and keys on the stage ----------
    map.addEventListener('change', e => { const d = e.target.dataset; if (d.wall) App.tune('wall', d.wall); else if (d.key) { App.tune(d.key, tuneOf[d.key].options[d.i][0]); if (d.key === 'motion') playOption(e.target.closest('.m-opt')); } });
    const inside = p => ($('input:checked', p.panel) ?? $('.m-switch', p.panel)).focus();
    let opened = 0; // Animated: a click with the mouse chooses it and opens Wallpaper Engine. The arrow keys only choose, the button below opens it
    const engine = () => { if (Date.now() - opened > 1500) { opened = Date.now(); App.openEngine?.(); } };
    map.addEventListener('click', e => {
      if (e.detail && !e.target.matches('input') && e.target.closest('[data-opt="wall:engine"]')) engine();
      const b = e.target.closest('button'); if (!b) return; const d = b.dataset, key = e.detail === 0;
      if (d.drop) { e.preventDefault(); return App.removePicture?.(d.drop); } if ('add' in d) return App.pick?.(); if ('engine' in d) return engine();
      if (d.pageTo) open(d.pageTo); else if (d.go) { go(d.go, key); if (key) inside(parts[d.go]); }
      else if ('home' in d) { const was = home(key); if (key && was) parts[was].label.focus(); }
      else if (d.switch) App.tune(d.switch, !App.look()[d.switch]);
    });
    for (const p of all) { p.label.addEventListener('pointerenter', () => setHot(p.id)); p.label.addEventListener('focus', () => p.label.matches(':focus-visible') && setHot(p.id)); for (const t of ['pointerleave', 'blur']) p.label.addEventListener(t, () => hot === p.id && setHot(null)); }
    for (const o of $$('[data-opt^="motion"]')) o.addEventListener('pointerenter', () => playOption(o));

    return {
      get at() { return at; }, get far() { return map.classList.contains('m-far'); },
      go, home, render, nudge, label: id => parts[id].label,
      /** the page with the map opens: always with the whole desk, so that a flight starts from there */
      enter() { map.hidden = false; for (const p of all) p.mode = 'pin'; turn(null); goal = null; render(true); Object.assign(cam, HOME); land(); },
      leave() { map.hidden = true; drag = goal = hold = null; coast = false; cancelAnimationFrame(raf); raf = 0; setHot(null); map.classList.remove('m-drift'); },
      /** the element of one choice, to mark it: ('corners', 8), ('glass'), or a part */
      find(key, value) {
        if (!key) return at && parts[at].panel; const s = $(`[data-switch="${key}"]`); if (s) return s;
        const i = key === 'wall' ? value ?? App.look().wall : tuneOf[key].options.findIndex(o => o[0] === value), opt = $(`[data-opt="${key}:${i}"]`);
        return opt?.hidden ? $(`[data-opt="${key}:0"]`) : (opt && $('.m-pic', opt)) ?? opt ?? $(`[data-key="${key}"]`)?.closest('.m-opts, .m-tones');
      }
    };
  }
  window.Stage = { mount, PARTS, NAMES, autoName, cap };
})();
