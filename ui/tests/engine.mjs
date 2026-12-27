// Tries "Animated" in the real app (debug build), with a pretend Windows and a pretend Wallpaper Engine: a folder that says what is installed, what runs and what it shows.
// Nobody sees a window, nothing on this PC changes, the real Wallpaper Engine is never touched.
//   node ui/tests/engine.mjs <debug JarvisDesktop.exe> <folder for the test>        takes about 50 seconds, only one at a time
import { mkdirSync, writeFileSync, copyFileSync, renameSync, rmSync } from 'node:fs'; import { join, resolve } from 'node:path';
import { base, sleep, step, time, now, js, start as run, quit, log, expect, wear, back, crash, end } from './app.mjs';
const work = join(base, 'engine-test'), walls = resolve(import.meta.dirname, '../../walls'), we = join(work, 'we'); let seen = 0;
// ---------- the pretend Wallpaper Engine ----------
const install = () => writeFileSync(join(we, 'wallpaper64.exe'), ''), runs = n => writeFileSync(join(we, 'id.txt'), String(n)), choose = () => writeFileSync(join(we, 'config.json'), JSON.stringify({ at: Date.now() }));
const shows = name => { try { copyFileSync(join(walls, name + '.jpg'), join(we, 'next.jpg')); renameSync(join(we, 'next.jpg'), join(we, 'now.jpg')); return true; } catch { return false; } }; // false: the app is just reading it
rmSync(work, { recursive: true, force: true }); mkdirSync(we, { recursive: true });

// ---------- the app ----------
const start = async name => { seen = 0; await run(work, name, { JARVIS_ENGINE: we }); await js(`document.querySelector('.g-nav [data-page=wallpaper]').click()`); };
/** what the app has told Wallpaper Engine (or Steam) since the last time this was asked */
const told = () => { const all = log().map(l => l.text).filter(l => l.startsWith('Would ')).map(l => l.replace('Would run wallpaper64.exe ', '').replace('Would open ', '')), fresh = all.slice(seen); seen = all.length; return fresh.join(', '); };
const say = async (what, want) => { let all = ''; await expect(what, () => all = [all, told()].filter(Boolean).join(', '), v => v === want, want ? 6000 : 0); };
const tile = `document.querySelector('[data-opt="wall:engine"] .m-pic')`, click = css => js(`${css}.dispatchEvent(new MouseEvent('click',{bubbles:true,cancelable:true,detail:1}))`), animated = `App.tune('wall','engine')`, forest = `App.setVariant('forest');App.resetTunes()`;

// ---------- somebody who uses Wallpaper Engine every day ----------
install(); runs(100); shows('forest'); choose(); await start('daily');
step('it runs already: its picture is in the tile, a click opens its window'); await expect('the picture', () => js('[DATA.engine.src,DATA.pc.engine,DATA.pc.engineOwn].join()'), v => /engine\.jpg.*true,true/.test(v)); const green = await js('DATA.engine.accent');
await say('nothing is told to it before the first look', ''); await click(tile); await say('its window', '-showbrowse'); await expect('chosen', () => js('App.look().wall'), v => v === 'engine');
step('the look is used for real'); await js('App.setReal(true)'); await sleep(300); await wear(animated); await say('it plays', '-control play');
step('another wallpaper is chosen there: bar, dock and accent color follow. One that changes its colors all the time is not followed without end');
{
  await sleep(500); const picture = join(now.data, 'pictures', 'engine.jpg'), order = join(now.data, 'order.json'); let next = 0, shot = time(picture), last = time(order), changes = 0, lastChange = 0; while (!shows('city')) await sleep(50); const begin = Date.now(); choose();
  while (Date.now() - begin < 21000) {
    await sleep(80); if (time(picture) !== shot) { shot = time(picture); if (next === 0) { await expect('the colors', () => js('App.active().accent'), v => v !== green); await expect('all previews show the new picture', () => js(`(()=>{const w=[...document.querySelectorAll('[data-mini="wall:engine"] .wall')];return[w.length>0,w.every(x=>x.style.backgroundImage.includes(DATA.engine.src))].join()})()`), v => v === 'true,true'); } const name = ['forest', 'city'][next++ % 2]; for (let i = 0; i < 40 && !shows(name); i++) await sleep(50); }
    if (time(order) !== last) { last = time(order); changes++; lastChange = Date.now() - begin; }
  }
  await expect('it looks twice and changes Windows twice', () => [next, changes, lastChange < 18000].join(), v => v === '2,2,true', 0); await say('it is not told anything for that', '');
}
step('a look with a still picture: it stops. The app has a crash, the PC starts again'); await wear(forest); await say('it stops', '-control stop');
await crash(); await say('still the same one: it knows already', ''); runs(200); await crash(); await say('a new one plays, so it is stopped again', '-control stop');
step('back to the own Windows: it plays again'); await back(); await say('it plays', '-control play'); await wear(forest); await say('it stops', '-control stop'); await quit(); await say('the app ends: it plays again', '-control play');

// ---------- somebody without it, who installs it now ----------
rmSync(join(we, 'wallpaper64.exe')); runs(0); shows('saturn'); await start('new');
step('not installed: the way to Steam. Installed in the meantime: the tile can be chosen'); await expect('a button', () => js(`!!document.querySelector('.m-add[data-engine]')&&!DATA.pc.engine`), Boolean); await click(`document.querySelector('.m-add[data-engine]')`); await say('its page', 'https://store.steampowered.com/app/431960/Wallpaper_Engine/');
install(); await js(`dispatchEvent(new Event('focus'))`); await expect('the tile', () => js(`!!${tile}&&DATA.pc.engine`), Boolean); await sleep(1600); await click(tile); await say('its window', '-showbrowse'); runs(300); await sleep(400); // a second click within 1.5 seconds does not count
step('it only runs because of us: with the own Windows it stops, every time'); await js('App.setReal(true)'); await sleep(300); await wear(animated); await expect('not part of the own desktop', () => js('DATA.pc.engineOwn'), v => v === false); told(); await back(); await say('it stops', '-control stop'); await wear(animated); await say('it plays', '-control play'); await back(); await say('it stops again', '-control stop');
step('it does not run and is needed: the app starts it, quietly'); runs(0); await wear(animated); await say('started', '-silent'); runs(400); await back(); await say('it stops', '-control stop'); await quit(); await say('the app ends: it stays off', '');

end();
