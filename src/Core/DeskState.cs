using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JarvisDesktop;

/// <summary>A look as the user has set it up: which one, which color variant, and what was tuned by hand.</summary>
public sealed record Chosen(string Id, string? Variant, Dictionary<string, JsonElement> Tunes)
{
    public static Chosen MyWindows => new("mywindows", null, []);
    public bool IsMyWindows => Id == "mywindows" && Tunes.Count == 0;
    /// <summary>For the log: the look, its variant, and what the user has changed about it.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Said => Id + (Variant != null ? "/" + Variant : "") + (Tunes.Count > 0 ? " with " + string.Join(", ", Tunes.Select(t => t.Key + "=" + t.Value)) : "");
}

public sealed record HistoryItem(string Time, string Title, Chosen State);

/// <summary>
/// Which look is in use, the question "Keep this look?" with its 15 seconds, and the way back.
/// This is the one place that decides; the window only shows it. It is saved after every step, so that an answer that
/// never came (crash, power cut) counts as "go back" at the next start.
/// </summary>
public sealed class DeskState
{
    public const int KeepSeconds = 15;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    sealed record Saved(Chosen Active, Chosen? Before, List<HistoryItem> History);

    readonly string _file;
    readonly Action<Chosen, Chosen> _change;   // makes the PC look like the second one, coming from the first one

    public Chosen Active { get; private set; } = Chosen.MyWindows;
    public Chosen? Before { get; private set; }
    public int KeepLeft { get; private set; }
    public List<HistoryItem> History { get; private set; } = [];

    public DeskState(string folder, Action<Chosen, Chosen> change)
    {
        _file = Path.Combine(folder, "desk.json"); _change = change;
        if (!File.Exists(_file)) return;
        try { var s = JsonSerializer.Deserialize<Saved>(File.ReadAllBytes(_file), Json)!; (Active, Before, History) = (s.Active, s.Before, s.History); }
        catch (JsonException oops) { Log.Quiet(oops); File.Move(_file, _file + ".broken", true); return; }
        if (Before != null) Revert();
    }

    public bool Apply(Chosen look)
    {
        if (KeepLeft > 0 && Before != null) { _change(Active, look); Active = look; }
        else { var from = Active; Before = from; Active = look; Save(); _change(from, look); }   // saved first: a crash during the change leads back
        KeepLeft = KeepSeconds; Save(); return true;
    }

    /// <summary>One second has passed. Returns true when the time is over and the old look is back.</summary>
    public bool Tick() { if (KeepLeft == 0) return false; if (--KeepLeft > 0) return false; Revert(); return true; }

    public void Keep(string title) { if (Before == null) return; Remember(title, Before); Before = null; KeepLeft = 0; Save(); }
    public void Revert() { KeepLeft = 0; if (Before is not { } old) return; var from = Active; _change(from, old); Active = old; Before = null; Save(); }

    public void UndoLast() { if (KeepLeft > 0 || History.Count == 0) return; var last = History[0]; _change(Active, last.State); Active = last.State; History.RemoveAt(0); Save(); }

    /// <summary>One thing goes back to how it is in the user's own Windows. Some belong together, like a color and the text on it.</summary>
    public void PutBack(Dictionary<string, JsonElement> originals)
    {
        if (KeepLeft > 0 || originals.Count == 0) return;
        var tunes = new Dictionary<string, JsonElement>(Active.Tunes); foreach (var (key, value) in originals) tunes[key] = value;
        Move("Put back one change", Active with { Tunes = tunes });
    }
    /// <summary>Also while a look is only being tried, and also when an earlier attempt did not bring everything back.</summary>
    public void PutAllBack() { if (KeepLeft > 0) Revert(); if (Active.IsMyWindows) _change(Active, Active); else Move("Everything put back", Chosen.MyWindows); }
    /// <summary>From practice to real changes: Windows itself is still untouched, whatever was practiced. So "go back" leads there, and not to a look that was never real.</summary>
    public void StartReal() { if (Before != null) Before = Chosen.MyWindows; else Active = Chosen.MyWindows; Save(); }

    /// <summary>A saved look or a picture was deleted: whatever still names it gets something else. The desktop itself does not change.</summary>
    public void Resolve(Func<Chosen, Chosen> other) { Active = other(Active); if (Before != null) Before = other(Before); History = [.. History.Select(h => h with { State = other(h.State) })]; Save(); }

    void Move(string title, Chosen to) { Remember(title, Active); _change(Active, to); Active = to; Save(); }
    void Remember(string title, Chosen old) { History.Insert(0, new(DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture), title, old)); if (History.Count > 30) History.RemoveRange(30, History.Count - 30); }

    void Save()
    {
        string fresh = _file + ".new"; Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { f.Write(JsonSerializer.SerializeToUtf8Bytes(new Saved(Active, Before, History), Json)); f.Flush(true); }
        File.Move(fresh, _file, true);
    }
}
