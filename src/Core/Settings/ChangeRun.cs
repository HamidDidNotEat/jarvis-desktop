using System.Text.Json;

namespace JarvisDesktop.Settings;

/// <summary>What the background part asks for. Walls = the folder with the big pictures of the app. Strip = our bar will have its own space at the top of the screen.</summary>
public sealed record Order(Chosen Look, bool Alive, bool Strip, bool Dry, string Walls);
/// <summary>One line of "everything this app has changed".</summary>
public sealed record Line(string Id, string Label, string Group, string Was, string Now);
public sealed record Answer(int Changed, List<string> Refused, List<Line> List);

/// <summary>
/// A short second run of the program that does the changes and ends. So nothing Windows loads for this stays in the memory of the part that
/// is always there, a slow Explorer cannot make the bar hang, and "put everything back" works the same way without the app.
/// </summary>
public static class ChangeRun
{
    /// <summary>Null = the desktop picture of Windows stays or goes back to what it was. Wallpaper Engine draws over it by itself.</summary>
    static string? FileOf(string wall, string walls) => wall is "own" or Looks.Engine ? null : Looks.Pictures.FirstOrDefault(p => p.Id == wall) is { } mine ? (File.Exists(mine.File) ? mine.File : null) : Path.Combine(walls, wall + ".jpg") is var file && File.Exists(file) ? file : null;

    public static int Run(string folder)
    {
        var store = new Store(folder); var order = store.Read<Order>("order.json"); if (order == null) return 2; var engine = new SettingsEngine(folder); store.Load(engine);
        var wanted = Catalogue.Wanted(Looks.Of(order.Look), order.Alive, w => FileOf(w, order.Walls)); bool first = engine.Originals.Count == 0; var icons = Path.Combine(folder, "icons.json");
        if (order.Dry) { store.Write("answer.json", new Answer(0, [], [.. engine.Plan(wanted).Where(c => Catalogue.Of(c.Wanted.Id)?.Follows == null).Select(c => LineOf(c.Now, c.Wanted))])); return 0; }
        bool desktop = Live.Os is WindowsItself; if (desktop && order.Strip && !File.Exists(icons)) store.Write("icons.json", new Icons(Screens(), IconPlaces.Read(), null));      // first of all: the strip may come any moment
        if (first && wanted.Count > 0) Snapshot(store, engine);
        var done = engine.Reach(wanted);
        if (desktop && !order.Strip) { WindowsItself.ForgetDeadStrips(); if (File.Exists(icons)) { Thread.Sleep(600); IconsBack(store); File.Delete(icons); } }
        store.Write("answer.json", new Answer(done.Done.Count, [.. done.Refused.Select(id => Catalogue.Of(id)?.Label ?? id).Distinct()], Changed(engine))); return done.Refused.Count == 0 ? 0 : 1;
    }
    /// <summary>List = before the strip came. With = when it was there. An icon that lies somewhere else today was moved by the user, and stays.</summary>
    sealed record Icons(string Screens, List<IconPlace> List, List<IconPlace>? With);
    static void IconsBack(Store store)
    {
        if (store.Read<Icons>("icons.json") is not { } was || was.Screens != Screens()) return; var now = IconPlaces.Read().GroupBy(i => i.Name).ToDictionary(g => g.Key, g => g.First()); var with = was.With?.GroupBy(i => i.Name).ToDictionary(g => g.Key, g => g.First());
        IconPlaces.Put([.. was.List.Where(i => with == null || now.TryGetValue(i.Name, out var n) && with.TryGetValue(i.Name, out var w) && n == w)]);
    }
    /// <summary>A moment after the strip has come: where did Explorer put the icons?</summary>
    public static int Places(Store store) { if (Live.Os is WindowsItself && store.Read<Icons>("icons.json") is { With: null } was) store.Write("icons.json", was with { With = IconPlaces.Read() }); return 0; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    static string Screens() => string.Join(' ', new[] { 76, 77, 78, 79 }.Select(GetSystemMetrics));

    static Line LineOf(Saved was, Saved now) { var e = Catalogue.Of(now.Id); return new(now.Id, e?.Label ?? now.Id, e?.Group ?? "", Catalogue.Say(was), Catalogue.Say(now)); }
    /// <summary>Everything that is different from the user's own Windows at this moment, read again from Windows.</summary>
    public static List<Line> Changed(SettingsEngine engine) => [.. engine.Plan([]).Where(c => Catalogue.Of(c.Wanted.Id)?.Follows == null).Select(c => LineOf(c.Wanted, c.Now))];

    /// <summary>"My Windows" as a small picture, for the previews, with the colors that are in it. Only while nothing has been changed.</summary>
    public static int Snapshot(Store store, SettingsEngine engine)
    {
        if (engine.Originals.Count > 0) return 0; using var desktop = Photo.Desktop(); if (desktop == null) return 1; string file = Path.Combine(store.PicturesFolder, "own.jpg");
        using (var small = desktop.Cover(1600, 900)) small.SaveJpeg(file, 86); var c = Palette.Of(desktop); store.ChangePictures(all => { all.RemoveAll(p => p.Id == "own"); all.Insert(0, new("own", "Your own", c.Accent, c.On, c.Tint, c.Ground, c.Veil, file)); }); return 0;
    }

    /// <summary>What Wallpaper Engine shows right now, as a small picture with its colors. The bar and the accent color follow it.</summary>
    /// <returns>0 = another picture than the last time. 3 = still the same, it only moves a little. Then nothing is written.</returns>
    public static int EngineShot(Store store)
    {
        using var desktop = Seen(); if (desktop == null) return 1; string file = Path.Combine(store.PicturesFolder, "engine.jpg"); var c = Palette.Of(desktop); var old = store.Pictures.FirstOrDefault(p => p.Id == Looks.Engine);
        bool near = old != null && new[] { 0, 8, 16 }.All(s => Math.Abs((int)(old.Accent >> s & 255) - (int)(c.Accent >> s & 255)) <= 16);
        if (near && File.Exists(file)) try { using var was = Photo.Load(file); if (was.Distance(desktop) < 6) return 3; } catch (InvalidDataException oops) { Log.Quiet(oops); }
        using (var small = desktop.Cover(1600, 900)) small.SaveJpeg(file, 86);
        store.ChangePictures(all => { all.RemoveAll(p => p.Id == Looks.Engine); all.Add(near ? old! with { File = file } : new(Looks.Engine, "Animated", c.Accent, c.On, c.Tint, c.Ground, c.Veil, file)); }); return 0;
    }
    static Photo? Seen()
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("JARVIS_ENGINE") is { } test) return Photo.Load(Path.Combine(test, "now.jpg"));
#endif
        return Photo.Desktop();
    }
    /// <summary>Adds a picture of the user: a copy in our folder (the original stays untouched), a small one for the previews, and its colors.</summary>
    public static int Add(Store store, string source)
    {
        using var photo = Photo.Load(source); if (photo.Width < 640 || photo.Height < 360) return 3; string id = "my-" + Math.Abs((source.ToLowerInvariant() + new FileInfo(source).Length).Aggregate(17L, (h, ch) => unchecked(h * 31 + ch))).ToString("x"), kind = Path.GetExtension(source).ToLowerInvariant();
        string file = Path.Combine(store.PicturesFolder, id + (kind is ".jpg" or ".jpeg" or ".png" or ".bmp" ? kind : ".jpg")); Directory.CreateDirectory(store.PicturesFolder); if (file.EndsWith(kind, StringComparison.Ordinal)) File.Copy(source, file, true); else photo.SaveJpeg(file, 95);
        using (var small = photo.Cover(1600, 900)) small.SaveJpeg(Path.Combine(store.PicturesFolder, id + "-small.jpg"), 86); var c = Palette.Of(photo); string name = Path.GetFileNameWithoutExtension(source); if (name.Length > 28) name = name[..26] + "...";
        store.ChangePictures(all => { all.RemoveAll(p => p.Id == id); all.Add(new(id, name, c.Accent, c.On, c.Tint, c.Ground, c.Veil, file)); }); store.Write("added.json", id); return 0;
    }
}
