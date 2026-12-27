// Takes the looks and wallpapers of the window (ui\shared\data.js) over into the background part: node tools\looks.mjs
import { readFileSync, writeFileSync } from 'node:fs';
const root = new URL('../', import.meta.url), window = {}; new Function('window', readFileSync(new URL('ui/shared/data.js', root), 'utf8'))(window);
const hex = c => '0x' + c.replace('#', '').toUpperCase(), rgb = t => '0x' + t.split(' ').map(n => (+n).toString(16).padStart(2, '0')).join('').toUpperCase(), s = t => t == null ? 'null' : `"${t}"`, { looks, walls } = window.DATA;
const all = looks.filter(l => l.id !== 'mywindows').flatMap(l => (l.variants ?? [{}]).map(v => ({ ...l, ...v, id: l.id, name: l.name, variant: v.id ?? null })));
const line = l => `        new(${[s(l.id), s(l.variant), s(l.name), s(l.wall), s(l.bar), s(l.dock), l.corners, s(l.titles), l.glass, l.dark, s(l.motion), l.moving, l.screens].join(', ')})`;
writeFileSync(new URL('src/Core/Looks.Data.cs', root), `namespace JarvisDesktop;

// Made by tools\\looks.mjs from ui\\shared\\data.js. Do not change it here.
public static partial class Looks
{
    public static readonly Look[] All =
    [
${all.map(line).join(',\n')}
    ];
    public static readonly Wall[] Walls =
    [
${Object.entries(walls).map(([id, w]) => `        new(${[s(id), s(w.name), hex(w.accent), hex(w.on), rgb(w.tint), hex(w.ground), w.veil].join(', ')})`).join(',\n')}
    ];
}
`);
console.log(`${all.length} looks, ${Object.keys(walls).length} wallpapers`);
