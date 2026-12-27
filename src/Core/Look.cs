using System.Text.Json;
using System.Text.Json.Serialization;

namespace JarvisDesktop;

/// <summary>Everything that belongs to a look. Colors are 0xRRGGBB.</summary>
public sealed record Look(string Id, string? Variant, string Name, string Wall, string Bar, string Dock, int Corners, string Titles, bool Glass, bool Dark, string Motion, bool Moving, bool Screens, uint Accent = 0, uint On = 0, uint Tint = 0, uint Ground = 0)
{
    /// <summary>The parts that stay as they are in the user's own Windows. They are not changed, and what was changed there goes back.</summary>
    public IReadOnlySet<string> Own { get; init; } = new HashSet<string>();
    public bool IsOwn(string part) => Own.Contains(part);
}

/// <summary>A wallpaper with the colors that belong to it. File is empty for the pictures that come with the app.</summary>
public sealed record Wall(string Id, string Name, uint Accent, uint On, uint Tint, uint Ground, int Veil, string File = "");

/// <summary>A look the user has saved under a name of their own.</summary>
public sealed record MyLook(string Id, string Name, Chosen State);

/// <summary>What the user's own Windows looks like, as far as the app can change it. Measured before the first change.</summary>
public sealed record OwnWindows(uint Accent, bool Dark, bool Glass, bool Motion);

/// <summary>The looks. Those that come with the app are in Looks.Data.cs, made from ui\shared\data.js.</summary>
public static partial class Looks
{
    public static readonly string[] CanBeOwn = ["accent", "dark", "glass", "motion", "wall"];
    public static OwnWindows Own { get; set; } = new(0x4CC2FF, true, true, true);
    /// <summary>The pictures the user has added, and "own": the desktop picture from before.</summary>
    public static List<Wall> Pictures { get; set; } = [];
    public static List<MyLook> Mine { get; set; } = [];

    /// <summary>The id of "whatever Wallpaper Engine shows". Its colors are read from the screen, until then these quiet ones are used.</summary>
    public const string Engine = "engine"; static readonly Wall Unseen = new(Engine, "Animated", 0xC9CDD2, 0x16181B, 0x24272B, 0x111315, 62);
    public static Wall? WallOf(string id) => Pictures.FirstOrDefault(w => w.Id == id) ?? Walls.FirstOrDefault(w => w.Id == id) ?? (id == Engine ? Unseen : null);
    public static bool Known(string id, string? variant) => id == "mywindows" || Mine.Any(m => m.Id == id) || All.Any(l => l.Id == id && (variant == null || l.Variant == variant));

    /// <summary>The look with everything the user has tuned by hand. The same rules as in ui\shared\app.js.</summary>
    public static Look Of(Chosen c)
    {
        if (Mine.FirstOrDefault(m => m.Id == c.Id) is { } mine) return Tune(Of(mine.State) with { Id = c.Id, Variant = null, Name = mine.Name }, c.Tunes);
        var l = c.Id == "mywindows" ? null : All.FirstOrDefault(x => x.Id == c.Id && x.Variant == c.Variant) ?? All.FirstOrDefault(x => x.Id == c.Id);
        l ??= new Look("mywindows", null, "My Windows", "own", "taskbar", "none", 8, "dark", Own.Glass, Own.Dark, Own.Motion ? "soft" : "off", true, true) { Own = CanBeOwn.ToHashSet() };
        l = Colored(l, l.Wall); if (l.Id == "mywindows") l = l with { Accent = Own.Accent, On = 0x14161A }; return Tune(l, c.Tunes);
    }
    static Look Colored(Look l, string wall) => WallOf(wall) is { } w ? l with { Wall = w.Id, Accent = w.Accent, On = w.On, Tint = w.Tint, Ground = w.Ground } : l with { Wall = wall, Accent = l.Accent == 0 ? Own.Accent : l.Accent, On = l.On == 0 ? 0x14161Au : l.On, Tint = l.Tint == 0 ? 0x202022u : l.Tint, Ground = l.Ground == 0 ? 0x101113u : l.Ground };

    static Look Tune(Look l, Dictionary<string, JsonElement> tunes)
    {
        if (tunes.Count == 0) return l; var own = l.Own.ToHashSet();
        foreach (var (key, v) in tunes.OrderBy(t => t.Key == "wall" ? 0 : 1))                          // the picture first: its colors count until the user picks one
        {
            bool back = v.ValueKind == JsonValueKind.String && v.GetString() == "own"; if (key != "on") { if (back) own.Add(key); else own.Remove(key); }
            l = key switch
            {
                "wall" => l.IsOwn("accent") && !tunes.ContainsKey("accent") ? Colored(l, back ? "own" : v.GetString()!) with { Accent = l.Accent, On = l.On } : Colored(l, back ? "own" : v.GetString()!),
                "accent" when back => l with { Accent = Own.Accent, On = 0x14161A }, "accent" => v.GetString() is { } a && a != "auto" ? l with { Accent = Color(a), On = 0x14161A } : l,
                "glass" => l with { Glass = back ? Own.Glass : v.GetBoolean() }, "dark" => l with { Dark = back ? Own.Dark : v.GetBoolean() }, "motion" => l with { Motion = back ? Own.Motion ? "soft" : "off" : v.GetString()! },
                "bar" => l with { Bar = v.GetString()! }, "dock" => l with { Dock = v.GetString()! }, "corners" => l with { Corners = v.GetInt32() }, "titles" => l with { Titles = v.GetString()! },
                "moving" => l with { Moving = v.GetBoolean() }, "screens" => l with { Screens = v.GetBoolean() }, _ => l
            };
        }
        return l with { Own = own };
    }
    static uint Color(string c) => Convert.ToUInt32(c.TrimStart('#'), 16);
}
