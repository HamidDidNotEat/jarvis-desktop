using System.Text.Json;

namespace JarvisDesktop;

/// <summary>Everything that belongs to a look. Colors are 0xRRGGBB.</summary>
public sealed record Look(string Id, string? Variant, uint Accent, uint On, uint Tint, uint Ground, string Bar, string Dock, int Corners, string Titles, bool Glass, string Motion, bool Moving, string Wall);

/// <summary>The looks of the window, made by tools\looks.mjs from ui\shared\data.js. Do not change them here.</summary>
public static class Looks
{
    public static readonly Look[] All =
    [
        new("monolith", "forest", 0x9DBD94, 0x10200C, 0x182C0F, 0x0E160B, "island", "float", 8, "none", true, "soft", true, "forest"),
        new("monolith", "city", 0xA0BAF4, 0x0D1A3D, 0x182B62, 0x0B1127, "island", "float", 8, "none", true, "soft", true, "city"),
        new("monolith", "grey", 0xEEEEEE, 0x1C1C1B, 0x4C4A49, 0x161716, "island", "float", 8, "none", true, "soft", true, "grey"),
        new("saturn", null, 0xE2CFA6, 0x241D0F, 0x141210, 0x0D0C0A, "corners", "none", 8, "none", true, "soft", true, "saturn"),
        new("workbench", null, 0xFF9D57, 0x2B1303, 0x0D262B, 0x0B1B1F, "strip", "side", 0, "tinted", false, "quick", false, "workbench"),
        new("lean", null, 0x7FC4D6, 0x08242B, 0x222629, 0x131618, "taskbar", "none", 8, "dark", false, "off", false, "lean"),
        new("mywindows", null, 0x4CC2FF, 0x00263D, 0x202022, 0x101113, "taskbar", "none", 8, "dark", true, "soft", true, "saturn")
    ];

    /// <summary>The look with everything the user has tuned by hand. The same rules as in ui\shared\app.js.</summary>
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
