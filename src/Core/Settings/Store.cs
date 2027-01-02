using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JarvisDesktop.Settings;

/// <summary>The small files of the app: the pictures the user has added, their own looks, and the switches of the page "This app".</summary>
public sealed class Store(string folder)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    string At(string name) => Path.Combine(folder, name);
    public string PicturesFolder => At("pictures");
    public List<Wall> Pictures { get => Read<List<Wall>>("pictures.json") ?? []; set => Files.Write(At("pictures.json"), JsonSerializer.SerializeToUtf8Bytes(value, Json)); }
    /// <summary>Two short runs may want to add a picture at the same moment. One after the other, so that none gets lost.</summary>
    public void ChangePictures(Action<List<Wall>> change)
    {
        using var turn = new Mutex(false, @"Local\JarvisDesktop.pictures"); bool mine = false; try { mine = turn.WaitOne(10000); } catch (AbandonedMutexException oops) { Log.Quiet(oops); mine = true; }
        try { var all = Pictures; change(all); Pictures = all; } finally { if (mine) turn.ReleaseMutex(); }
    }
    public List<MyLook> Looks { get => Read<List<MyLook>>("looks.json") ?? []; set => Files.Write(At("looks.json"), JsonSerializer.SerializeToUtf8Bytes(value, Json)); }
    public Switches Switches { get => Read<Switches>("app.json") ?? new(); set => Files.Write(At("app.json"), JsonSerializer.SerializeToUtf8Bytes(value, Json)); }
    public T? Read<T>(string name) where T : class
    {
        string file = At(name); if (!File.Exists(file)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllBytes(file), Json); } catch (JsonException oops) { Log.Quiet(oops); File.Move(file, file + ".broken", true); return null; } catch (IOException oops) { Log.Quiet(oops); return null; }
    }
    public void Write<T>(string name, T value) => Files.Write(At(name), JsonSerializer.SerializeToUtf8Bytes(value, Json));
    /// <summary>Everybody who asks for looks uses the same lists.</summary>
    public void Load(SettingsEngine engine) { JarvisDesktop.Looks.Pictures = Pictures; JarvisDesktop.Looks.Mine = Looks; JarvisDesktop.Looks.Own = OwnNow(engine); }

    /// <summary>What the user's own Windows looks like: the saved original values, or today's as long as nothing was changed.</summary>
    public static OwnWindows OwnNow(SettingsEngine engine)
    {
        var saved = engine.Originals.ToDictionary(v => v.Id); Saved Of(string id) { if (saved.TryGetValue(id, out var v)) return v; var e = Catalogue.Of(id)!; return e.Path.StartsWith(Live.Root, StringComparison.Ordinal) ? Live.Read(new(e.Id, e.Path, e.Name)) : Reg.Read(new(e.Id, e.Path, e.Name)); }
        bool dark = Of("darkApps").Text == "0", glass = Of("transparency").Text != "0", motion = Of("windowAnimation").Text == "1"; uint accent = 0x4CC2FF; var shades = Of("accentPalette");
        if (shades.Kind == "Binary" && shades.Text.Length >= 40) accent = Convert.ToUInt32(shades.Text.Substring(dark ? 8 : 32, 6), 16); return new(accent, dark, glass, motion);
    }
}

/// <summary>The switches of the page "This app". Keys are written like "Ctrl+Alt+J", empty = off.</summary>
public sealed record Switches
{
    /// <summary>False = practice: nothing in Windows is changed. The user is asked before the first real change.</summary>
    public bool Real { get; init; }
    public string CanvasKey { get; init; } = "Ctrl+Alt+J"; public string LauncherKey { get; init; } = "Alt+Space"; public string FlyKeys { get; init; } = "Ctrl+Alt+Win"; public string ReportKey { get; init; } = "Ctrl+Alt+F10"; public string OpenKey { get; init; } = "Ctrl+Alt+F11"; public string HomeKey { get; init; } = "Ctrl+Alt+F9"; public string SnapKey { get; init; } = "Ctrl+Alt+PrintScreen";
    /// <summary>When bar and dock are there: "always", "room" (until a window needs the place) or "edge" (while the mouse is at the edge). On: "all", "main", or the numbers of the screens from left to right.</summary>
    public string BarShow { get; init; } = "room"; public string DockShow { get; init; } = "room"; public string BarOn { get; init; } = "all"; public string DockOn { get; init; } = "main";
    /// <summary>The apps in the dock, as Windows can start them. Null = still those of the Windows taskbar.</summary>
    public List<string>? Apps { get; init; }
    /// <summary>The desktop is an endless ground on which the windows lie. Beside: a new window lies next to the others, not on them.</summary>
    public bool Endless { get; init; } = true; public bool Beside { get; init; } = true;
    /// <summary>All screens look at one ground. Dots = they can be seen while it moves. Icons = the desktop icons move too. Range = down to this size in percent the windows can be used.</summary>
    public bool Together { get; init; } = true; public bool Dots { get; init; } public bool Icons { get; init; } public int Range { get; init; } = 50;
}
