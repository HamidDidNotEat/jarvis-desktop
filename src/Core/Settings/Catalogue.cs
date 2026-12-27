using System.Globalization;

namespace JarvisDesktop.Settings;

/// <summary>One thing the app may change. Follows = Windows changes it by itself together with this other one, so it is saved and put back with it.</summary>
public sealed record Entry(string Id, string Path, string Name, string Group, string Label, string? Follows = null);

/// <summary>The complete list of what the app may change in Windows. Nothing else is ever written. All of it belongs to the signed-in user, nothing needs administrator rights.</summary>
public static class Catalogue
{
    const string Dwm = @"HKCU\Software\Microsoft\Windows\DWM", Now = @"HKCU\Software\Microsoft\Windows\CurrentVersion", Accent = Now + @"\Explorer\Accent", Personal = Now + @"\Themes\Personalize", Taskbar = Now + @"\Explorer\Advanced", Colors = Now + @"\Themes\History\Colors", Walls = Now + @"\Explorer\Wallpapers", Spotlight = Now + @"\DesktopSpotlight\Settings";

    public static readonly Entry[] All =
    [
        new("darkApps", Personal, "AppsUseLightTheme", "Colors", "Dark mode for programs"), new("darkSystem", Personal, "SystemUsesLightTheme", "Colors", "Dark mode for the taskbar and menus"),
        new("transparency", Personal, "EnableTransparency", "Colors", "Transparency effects"),
        new("accent", Live.Colors, "Accent", "Colors", "Accent color"),
        // The same color in all the places where Windows keeps it
        new("accentMenu", Accent, "AccentColorMenu", "Colors", "Accent color, menus", "accent"), new("accentStart", Accent, "StartColorMenu", "Colors", "Accent color, Start", "accent"), new("accentPalette", Accent, "AccentPalette", "Colors", "Accent color, its shades", "accent"),
        new("accentColor", Dwm, "AccentColor", "Colors", "Accent color, windows", "accent"), new("colorization", Dwm, "ColorizationColor", "Colors", "Accent color, older place", "accent"), new("afterglow", Dwm, "ColorizationAfterglow", "Colors", "Accent color, older place 2", "accent"),
        new("colorBalance", Dwm, "ColorizationColorBalance", "Colors", "Accent color, strength", "accent"), new("glowBalance", Dwm, "ColorizationAfterglowBalance", "Colors", "Accent color, strength 2", "accent"), new("blurBalance", Dwm, "ColorizationBlurBalance", "Colors", "Accent color, strength 3", "accent"),
        .. Enumerable.Range(0, 6).Select(i => new Entry("colorHistory" + i, Colors, "ColorHistory" + i, "Colors", "Recent colors", "accent")),

        new("windowAnimation", Live.Effects, "ClientAnimation", "Motion", "Animations inside windows"), new("minimizeAnimation", Live.Effects, "MinimizeAnimation", "Motion", "Animation when a window opens or closes"), new("taskbarAnimation", Taskbar, "TaskbarAnimations", "Motion", "Animations of the taskbar"),

        new("wallpaper", Live.Desktop, "Wallpaper", "Wallpaper", "Desktop picture"),
        new("backgroundType", Walls, "BackgroundType", "Wallpaper", "Kind of background", "wallpaper"), new("spotlight", Spotlight, "EnabledState", "Wallpaper", "Windows Spotlight", "wallpaper"),
        .. Enumerable.Range(0, 5).Select(i => new Entry("recentPicture" + i, Walls, "BackgroundHistoryPath" + i, "Wallpaper", "Recent pictures", "wallpaper")),

        new("terminal", Live.Shell, "Look", "Windows", "Windows Terminal"),

        new("taskbarHides", Live.Taskbar, "HidesItself", "Taskbar", "Windows taskbar hides itself"), new("taskbarBlinks", Taskbar, "TaskbarFlashing", "Taskbar", "Windows taskbar comes up when a program calls"),
    ];
    static readonly Dictionary<string, (Entry Entry, int Order)> By = All.Select((e, i) => (e, i)).ToDictionary(x => x.e.Id, x => x);
    public static Entry? Of(string id) => By.TryGetValue(id, out var e) ? e.Entry : null;
    public static int Order(string id) => By.TryGetValue(id, out var e) ? e.Order : 1000;

    static Saved Want(string id, string kind, string data) { var e = By[id].Entry; string at = e.Path.StartsWith(Live.Root, StringComparison.Ordinal) ? e.Path : Reg.Read(new(e.Id, e.Path, e.Name)).KeyBase; return new(e.Id, e.Path, e.Name, true, kind, [data], at); }
    static Saved Number(string id, uint value) => Want(id, "DWord", value.ToString(CultureInfo.InvariantCulture));
    static Saved Flag(string id, bool on) => Want(id, "Flag", on ? "1" : "0");

    /// <summary>
    /// What a look wants from Windows. Parts that the user has put back ("own") are not mentioned, so the engine returns them to their original values.
    /// </summary>
    /// <param name="alive">Our bar and dock are running. Without them the Windows taskbar must be where it always was.</param>
    /// <param name="picture">The file of a wallpaper. Null: leave the desktop picture alone.</param>
    public static List<Saved> Wanted(Look look, bool alive, Func<string, string?> picture)
    {
        var list = new List<Saved>();
        if (!look.IsOwn("dark")) { uint light = look.Dark ? 0u : 1; list.Add(Number("darkApps", light)); list.Add(Number("darkSystem", light)); }
        if (!look.IsOwn("glass")) list.Add(Number("transparency", look.Glass ? 1u : 0));
        if (!look.IsOwn("accent")) list.AddRange(Color(look.Accent, look.Dark));
        if (!look.IsOwn("motion")) { bool on = look.Motion != "off"; list.Add(Flag("windowAnimation", on)); list.Add(Flag("minimizeAnimation", on)); list.Add(Number("taskbarAnimation", on ? 1u : 0)); }
        if (!look.IsOwn("wall") && picture(look.Wall) is { } file) list.Add(new("wallpaper", Live.Desktop, "Wallpaper", true, "Picture", ["position=4", "color=000000", "kind=picture", "*|" + file], Live.Desktop));
        if (alive && look.Bar != "taskbar") { list.Add(Flag("taskbarHides", true)); list.Add(Number("taskbarBlinks", 0)); }
        if (look.Titles == "none" && Terminal.There) list.Add(new("terminal", Live.Shell, "Look", true, "Terminal", Terminal.Look, Live.Shell));
        return list;
    }

    /// <summary>
    /// The seven shades Windows makes of an accent color, light to dark. In dark mode Windows paints its buttons with the second one, in light mode with the fifth.
    /// So the color of the look goes exactly there, and Windows' own buttons have the same color as our bar.
    /// </summary>
    public static uint[] ShadesOf(uint color, bool dark) => dark
        ? [Mix(color, 0xFFFFFF, .45), color, Mix(color, 0, .22), Mix(color, 0, .38), Mix(color, 0, .5), Mix(color, 0, .66), Mix(color, 0, .8)]
        : [Mix(color, 0xFFFFFF, .72), Mix(color, 0xFFFFFF, .5), Mix(color, 0xFFFFFF, .3), Mix(color, 0xFFFFFF, .14), color, Mix(color, 0, .28), Mix(color, 0, .5)];

    static IEnumerable<Saved> Color(uint color, bool dark)
    {
        var s = ShadesOf(color, dark); uint accent = 0xFF000000 | Turn(s[3]), start = 0xFF000000 | Turn(s[4]), older = 0xC4000000 | s[3];
        var live = By["accent"].Entry; yield return new(live.Id, live.Path, live.Name, true, "Accent", [start.ToString("X8", CultureInfo.InvariantCulture), accent.ToString("X8", CultureInfo.InvariantCulture)], live.Path);
        yield return Number("accentMenu", accent); yield return Number("accentStart", start); yield return Number("accentColor", accent); yield return Number("colorization", older); yield return Number("afterglow", older);
        yield return Want("accentPalette", "Binary", Convert.ToHexString([.. s.SelectMany(c => new[] { (byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)0 }), 0xF7, 0x63, 0x0C, 0]));
    }
    /// <summary>0xRRGGBB to 0xBBGGRR and back.</summary>
    static uint Turn(uint c) => (c & 0xFF) << 16 | c & 0xFF00 | c >> 16 & 0xFF;
    public static uint Mix(uint a, uint b, double k) { uint One(int s) => (uint)Math.Round((a >> s & 255) * (1 - k) + (b >> s & 255) * k) << s; return One(16) | One(8) | One(0); }

    /// <summary>A value in words, for the list "everything this app has changed".</summary>
    public static string Say(Saved v)
    {
        if (!v.Exists) return "not set"; string d = v.Data is { Length: > 0 } ? v.Data[0] : "";
        return v.Id switch
        {
            "darkApps" or "darkSystem" => d == "0" ? "dark" : "light", "transparency" or "taskbarAnimation" or "taskbarBlinks" or "windowAnimation" or "minimizeAnimation" => d is "1" ? "on" : "off", "taskbarHides" => d == "1" ? "yes" : "no",
            "accent" => "#" + Turn(uint.Parse(v.Data![1], NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString("x6", CultureInfo.InvariantCulture),
            "wallpaper" => v.Data!.FirstOrDefault(x => x.StartsWith("kind=", StringComparison.Ordinal))?[5..] switch { "color" => "a plain color", "slideshow" => "slideshow", _ => Path.GetFileName(v.Data!.FirstOrDefault(x => x.Contains('|'))?.Split('|')[1] ?? "") },
            "terminal" => v.Data![0] == "\"focus\"" ? "no title bar, see-through" : "with title bar",
            _ => v.Text.Length > 40 ? v.Text[..38] + "..." : v.Text
        };
    }
}
