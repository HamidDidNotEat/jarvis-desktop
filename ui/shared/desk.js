// Draws a small, live desktop of a look at any size, from a thumbnail to the whole screen.
//   const d = Desk.mount(element, App.look(), { windows: true });  d.update(App.look());  d.update(App.look(), true) without any movement
// All sizes inside are "pixels on a 1920 wide screen", as measured in VIDEO.md. Parts carry data-part="bar|dock|windows|wallpaper".
(() => {
  const time = () => new Date().toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
  const day = () => new Date().toLocaleDateString('en-GB', { weekday: 'long' }), date = () => new Date().toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
  const base = document.currentScript.src.replace(/desk\.js.*$/, ''), pic = f => (window.IMG?.[f]) ?? `${base}img/${f}`;
  /** the address of a wallpaper: one of the app, or one of the user */
  const src = id => { const w = id === 'own' ? DATA.own : id === 'engine' ? DATA.engine : DATA.walls[id] ?? DATA.own; return !w.src ? pic(id + '.jpg') : w.src.startsWith('https:') ? w.src : pic(w.src); }, wall = l => `background-image:url("${src(l.wall)}")`;
  const app = a => `<span class="app${DATA.open.includes(a) ? ' open' : ''}${DATA.active === a ? ' active' : ''}"><img src="${pic('app-' + a + '.png')}" alt="" draggable="false"></span>`;
  const clock = `<b class="d-time">${time()}</b><span class="d-date"><i>${day()}</i><i>${date()}</i></span>`, dots = `<span class="dots"><i></i><i class="on"></i><i></i><i></i></span>`;
  const bars = {
    island: () => `<div class="bar island" data-part="bar">${icon('sliders')}${icon('search')}${clock}${dots}<span class="song"><i class="cover"></i>Kirakira Days</span>${icon('bluetooth')}<span class="num">${icon('cpu')}9%</span>${icon('bell')}${icon('wifi')}<span class="num">${icon('volume')}70</span><span class="off">${icon('power')}</span></div>`,
    strip: () => `<div class="bar strip" data-part="bar"><span class="spaces"><i class="on">1</i><i>2</i><i>3</i><i>4</i></span><span class="d-title">bracket_v4.3mf</span><span class="right"><span class="num">${icon('cpu')}9%</span><span class="num">${icon('memory')}14.9 GB</span>${icon('wifi')}<span class="num">${icon('volume')}70</span><b class="d-time">${time()}</b></span></div>`,
    corners: () => `<div class="bar corner left" data-part="bar">${clock}</div><div class="bar corner rightc" data-part="bar">${icon('wifi')}<span class="num">${icon('volume')}70</span><span class="off">${icon('power')}</span></div>`,
    taskbar: () => `<div class="bar taskbar" data-part="bar"><span class="mid"><span class="start"><i></i><i></i><i></i><i></i></span>${DATA.dock.map(app).join('')}</span><span class="right">${icon('wifi')}${icon('volume')}<span class="d-date two"><i>${time()}</i><i>${new Date().toLocaleDateString('de-CH')}</i></span></span></div>`
  };
  const dock = l => l.dock === 'none' ? '' : `<div class="dock ${l.dock}" data-part="dock">${DATA.dock.map(app).join('')}</div>`;
  // Only the terminal can hide its title bar. Every other window keeps one, in the color of the look or the normal dark one.
  const title = (l, t, hides) => l.titles === 'none' && hides ? '' : `<div class="title"><span>${t}</span><span class="tb">${icon('minimize', 12)}${icon('maximize', 12)}${icon('close', 12)}</span></div>`;
  const spec = [['OS', 'Windows 11 Pro 26300'], ['Shell', 'PowerShell 7.7'], ['Display', '2560x1440 @ 60 Hz'], ['CPU', '8 cores, 16 threads'], ['GPU', 'Your graphics card'], ['Memory', '6.20 GiB / 16.00 GiB']];
  const term = l => `<div class="win term" data-part="windows">${title(l, 'PowerShell', true)}<div class="body"><p><em>~ ❯</em> fastfetch</p><div class="fetch"><div class="logo"><i></i><i></i><i></i><i></i></div><div class="spec"><p><em>you</em>@<em>desktop</em></p><p class="dim">--------------</p>${spec.map(([a, b]) => `<p><em>${a}</em>: ${b}</p>`).join('')}<div class="sw">${['#4a4f55', '#c9605a', '#8fae5b', '#d3b45c', '#6d93d6', '#a481c4', '#62aba8', '#d9dcde'].map(c => `<i style="background:${c}"></i>`).join('')}</div></div></div><p><em>~ ❯</em> <span class="cur"></span></p></div></div>`;
  const model = l => `<div class="win model" data-part="windows">${title(l, 'bracket_v4.3mf')}<div class="body"><svg viewBox="0 0 420 300" preserveAspectRatio="xMidYMid meet"><g class="grid">${Array.from({ length: 9 }, (_, i) => `<path d="M${40 + i * 21.2} ${188 + i * 11}l170-88M${40 + i * 21.2} ${188 - i * 11}l170 88"/>`).join('')}</g><g transform="translate(210 178)"><path class="s2" d="M-92 -8L0 40v26L-92 18z"/><path class="s3" d="M92 -8L0 40v26l92-48z"/><path class="s1" d="M0-56L92-8 0 40-92-8z"/><path class="s2" d="M-92-8l30-15.600v-74l-30 15.600z"/><path class="s1" d="M-92-82l30-15.600 62 32.300-30 15.600z"/><path class="s3" d="M-30-49.700L0-65.300v74L-30 24.300z" style="opacity:.0"/><path class="s2b" d="M-92-82l62 32.300v74L-92-8z"/><path class="s3" d="M-30-49.700l30-15.600v74.300l-30 15.600z"/><ellipse class="hole" cx="-61" cy="-31" rx="13" ry="17" transform="rotate(-14 -61 -31)"/><ellipse class="hole" cx="42" cy="-8" rx="21" ry="11"/></g></svg><div class="side"><p>Bracket v4</p><span>PETG, 0.2 mm</span><span>42 min, 31 g</span><b>Slice</b></div></div></div>`;
  const vars = l => `--accent:${l.accent};--on:${l.on};--tint:${l.tint};--corner:${l.corners};`;
  const cls = l => `desk${l.glass ? ' glassy' : ''} t-${l.titles}`;
  const front = (l, o) => (o.windows ? term(l) + model(l) : '') + (bars[l.bar] ?? bars.taskbar)() + dock(l);
  const key = l => [l.bar, l.dock, l.titles, l.glass, l.screens].join('|');
  window.Desk = {
    time, pic, src,
    /** opts.windows: draw two example windows (default true). opts.second: the second screen, without bar and dock */
    mount(el, look, opts = {}) {
      const o = { windows: true, second: false, ...opts }; let last = look, shown = src(look.wall);
      const inner = l => o.second ? (o.windows ? model(l) : '') + (l.bar === 'taskbar' || l.screens ? bars[l.bar]() : '') : front(l, o);
      el.className = cls(look) + (el.dataset.keep ? ' ' + el.dataset.keep : ''); el.style.cssText += ';' + vars(look);
      el.innerHTML = `<div class="desk-in"><div class="walls" data-part="wallpaper"><div class="wall w-${look.wall}" style='${wall(look)}'></div></div><div class="front">${inner(look)}</div></div>`;
      const walls = el.querySelector('.walls'), frontEl = el.querySelector('.front');
      return {
        el,
        update(l, still = false) {
          const now = src(l.wall), other = l.wall !== last.wall || now !== shown; shown = now; // the animated wallpaper can get a new picture while it is shown
          if (other && still) walls.innerHTML = `<div class="wall w-${l.wall}" style='${wall(l)}'></div>`;
          else if (other) { const w = document.createElement('div'); w.className = `wall fresh w-${l.wall}`; w.style.cssText = wall(l); walls.append(w); requestAnimationFrame(() => requestAnimationFrame(() => w.classList.remove('fresh'))); setTimeout(() => { while (walls.children.length > 1 && walls.lastChild !== walls.firstChild) walls.firstChild.remove(); }, 420); }
          el.className = cls(l) + (el.dataset.keep ? ' ' + el.dataset.keep : ''); for (const [k, v] of [['--accent', l.accent], ['--on', l.on], ['--tint', l.tint], ['--corner', l.corners]]) el.style.setProperty(k, v);
          if (key(l) !== key(last)) { frontEl.innerHTML = inner(l); frontEl.classList.remove('arrive'); if (!still) { void frontEl.offsetWidth; frontEl.classList.add('arrive'); } }
          last = l;
        }
      };
    }
  };
})();
