// Takes the looks of the window (ui\shared\data.js) over into the background part: node tools\looks.mjs
import { readFileSync, writeFileSync } from 'node:fs';
const root = new URL('../', import.meta.url), window = {}; new Function('window', readFileSync(new URL('ui/shared/data.js', root), 'utf8'))(window);
const hex = c => '0x' + c.replace('#', '').toUpperCase(), rgb = t => '0x' + t.split(' ').map(n => (+n).toString(16).padStart(2, '0')).join('').toUpperCase(), s = t => t == null ? 'null' : `"${t}"`;
const all = window.DATA.looks.flatMap(l => (l.variants ?? [{}]).map(v => ({ ...l, ...v, id: l.id, variant: v.id ?? null, variants: undefined })));
const line = l => `        new(${[s(l.id), s(l.variant), hex(l.accent), hex(l.on), rgb(l.tint), hex(l.ground), s(l.bar), s(l.dock), l.corners, s(l.titles), l.glass, s(l.motion), l.moving, s(l.wall)].join(', ')})`;
writeFileSync(new URL('src/Core/Looks.cs', root), `using System.Text.Json;

namespace JarvisDesktop;

/// <summary>Everything that belongs to a look. Colors are 0xRRGGBB.</summary>
public sealed record Look(string Id, string? Variant, uint Accent, uint On, uint Tint, uint Ground, string Bar, string Dock, int Corners, string Titles, bool Glass, string Motion, bool Moving, string Wall);

/// <summary>The looks of the window, made by tools\\looks.mjs from ui\\shared\\data.js. Do not change them here.</summary>
public static class Looks
{
    public static readonly Look[] All =
    [
${all.map(line).join(',\n')}
    ];

    /// <summary>The look with everything the user has tuned by hand. The same rules as in ui\\shared\\app.js.</summary>
    public static Look Of(Chosen c)
    {
        var l = All.FirstOrDefault(x => x.Id == c.Id && x.Variant == c.Variant) ?? All.FirstOrDefault(x => x.Id == c.Id) ?? All[^1];
        foreach (var (key, v) in c.Tunes) l = key switch
        {
            "accent" when v.GetString() is { } a && a != "auto" => l with { Accent = Color(a), On = c.Tunes.TryGetValue("on", out var on) ? Color(on.GetString()!) : 0x14161A },
            "glass" => l with { Glass = v.GetBoolean() }, "bar" => l with { Bar = v.GetString()! }, "dock" => l with { Dock = v.GetString()! }, "corners" => l with { Corners = v.GetInt32() }, "titles" => l with { Titles = v.GetString()! },
            "motion" => l with { Motion = v.GetString()! }, "moving" => l with { Moving = v.GetBoolean() }, "wall" => l with { Wall = v.GetString()! }, _ => l
        };
        return l;
    }
    static uint Color(string c) => Convert.ToUInt32(c.TrimStart('#'), 16);
}
`);
console.log(all.length + ' looks');
