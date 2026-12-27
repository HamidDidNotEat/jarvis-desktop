using System.Text.Json;
using System.Text.Json.Nodes;

namespace JarvisDesktop.Settings;

/// <summary>
/// The look of Windows Terminal: no title bar, a little see-through, as in the video. It is the only program that can hide its title bar by itself.
/// Its settings are one file. We change three lines in it, and put exactly these three lines back.
/// </summary>
public static class Terminal
{
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, IndentSize = 4, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly JsonDocumentOptions Loose = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    const string None = "-"; static readonly string[] Lines = ["launchMode", "opacity", "useAcrylic"];
    /// <summary>Tests put another file here.</summary>
    public static string File { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json");
    /// <summary>Installed and started at least once.</summary>
    public static bool There => System.IO.File.Exists(File);
    public static readonly string[] Look = ["\"focus\"", "82", "true"];

    static JsonObject Read() => JsonNode.Parse(System.IO.File.ReadAllText(File), documentOptions: Loose) as JsonObject ?? throw new IOException("The settings of Windows Terminal cannot be read");
    /// <summary>The first line belongs to the program, the others to all its profiles.</summary>
    static JsonObject? Home(JsonObject all, int line, bool make)
    {
        if (line == 0) return all; if (all["profiles"] is not JsonObject profiles) { if (!make || all["profiles"] != null) return null; all["profiles"] = profiles = []; }
        if (profiles["defaults"] is not JsonObject defaults) { if (!make) return null; profiles["defaults"] = defaults = []; } return defaults;
    }
    public static string[] Values { get { try { var all = Read(); return [.. Lines.Select((name, i) => Home(all, i, false)?[name]?.ToJsonString() ?? None)]; } catch (JsonException e) { throw new IOException("The settings of Windows Terminal cannot be read", e); } } }

    /// <param name="spare">The file as it was before. When nobody else has changed it since, it comes back letter by letter, with all comments.</param>
    public static void Write(string[] values, string? spare)
    {
        try
        {
            var all = Read(); for (int i = 0; i < Lines.Length; i++) if (values[i] == None) Home(all, i, false)?.Remove(Lines[i]); else if (Home(all, i, true) is { } home) home[Lines[i]] = JsonNode.Parse(values[i]);
            if (spare != null && System.IO.File.Exists(spare) && JsonNode.DeepEquals(all, JsonNode.Parse(System.IO.File.ReadAllText(spare), documentOptions: Loose))) { System.IO.File.Copy(spare, File, true); return; }
            System.IO.File.WriteAllText(File, all.ToJsonString(Pretty));
        }
        catch (JsonException e) { throw new IOException("The settings of Windows Terminal cannot be read", e); }
    }
}
