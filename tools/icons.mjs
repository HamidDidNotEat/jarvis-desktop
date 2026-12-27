// Takes the icon family of the window (ui\shared\icons.js) over into the bar and the dock: node tools\icons.mjs
// Every line of the result: name|parts. A part is "p path", "f filled path", "c x y radius", "d x y radius" (filled dot) or "r x y width height corner".
import { readFileSync, writeFileSync } from 'node:fs';
const root = new URL('../', import.meta.url), window = {}; new Function('window', readFileSync(new URL('ui/shared/icons.js', root), 'utf8') + ';globalThis.icon = window.icon;')(window);
const num = n => String(+(+n).toFixed(3)).replace(/^(-?)0\./, '$1.'), path = d => d.replace(/-?\d*\.\d+/g, num), at = (t, n) => num(t.match(new RegExp(`\\b${n}="([^"]*)"`))[1]);
const parts = svg => [...svg.matchAll(/<(circle|rect|path)\b[^>]*>/g)].map(([t, kind]) => kind === 'path' ? `${t.includes('fill=') ? 'f' : 'p'} ${path(t.match(/ d="([^"]*)"/)[1])}` : kind === 'circle' ? `${t.includes('fill=') ? 'd' : 'c'} ${at(t, 'cx')} ${at(t, 'cy')} ${at(t, 'r')}` : `r ${at(t, 'x')} ${at(t, 'y')} ${at(t, 'width')} ${at(t, 'height')} ${at(t, 'rx')}`);
const lines = icon.names.map(n => `        ${n}|${parts(icon(n)).join(';')}`);
writeFileSync(new URL('src/Bars/Icons.cs', root), `namespace JarvisDesktop.Bars;

/// <summary>The icon family of the window, made by tools\\icons.mjs from ui\\shared\\icons.js. Do not change it here.</summary>
static class Icons
{
    /// <summary>On a grid of 24, line width 1.7, round ends. p = path, f = filled path, c = circle, d = filled dot, r = rectangle with round corners.</summary>
    public static readonly Dictionary<string, string> All = """
${lines.join('\n')}
        """.Split('\\n').Select(l => l.Trim().Split('|')).ToDictionary(l => l[0], l => l[1]);
}
`);
console.log(lines.length + ' icons');
