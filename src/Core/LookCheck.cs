using System.Text.Json;
using System.Text.RegularExpressions;

namespace JarvisDesktop;

/// <summary>
/// The window is a web page, so everything it sends is checked against this short list before anything happens.
/// Unknown looks, unknown keys and unknown values are refused, never "repaired".
/// </summary>
public static partial class LookCheck
{
    static readonly Dictionary<string, string[]?> Looks = new()
    {
        ["monolith"] = ["forest", "city", "grey"], ["saturn"] = null, ["workbench"] = null, ["lean"] = null, ["mywindows"] = null
    };
    static readonly Dictionary<string, string[]> Choices = new()
    {
        ["bar"] = ["island", "strip", "corners", "taskbar"], ["dock"] = ["float", "side", "none"], ["titles"] = ["none", "tinted", "dark"], ["motion"] = ["soft", "quick", "off"],
        ["wall"] = ["forest", "city", "grey", "saturn", "workbench", "lean"]
    };
    public static readonly string[] Keys = ["accent", "on", "glass", "bar", "dock", "corners", "titles", "motion", "moving", "wall"];

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")] private static partial Regex Color();

    static bool Good(string key, JsonElement v) => key switch
    {
        "accent" => v.ValueKind == JsonValueKind.String && (v.GetString() == "auto" || Color().IsMatch(v.GetString()!)),
        "on" => v.ValueKind == JsonValueKind.String && Color().IsMatch(v.GetString()!),
        "glass" or "moving" => v.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "corners" => v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int c) && c is 0 or 4 or 8,
        _ => Choices.TryGetValue(key, out var list) && v.ValueKind == JsonValueKind.String && list.Contains(v.GetString())
    };

    public static Chosen Read(JsonElement look)
    {
        string id = look.GetProperty("id").GetString() ?? "";
        if (!Looks.TryGetValue(id, out var variants)) throw new InvalidDataException("unknown look");
        string? variant = look.TryGetProperty("variant", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (variant != null && variants?.Contains(variant) != true) throw new InvalidDataException("unknown variant");
        return new(id, variant, look.TryGetProperty("tunes", out var t) ? Values(t) : []);
    }

    public static Dictionary<string, JsonElement> Values(JsonElement from)
    {
        var result = new Dictionary<string, JsonElement>();
        foreach (var p in from.EnumerateObject()) result[p.Name] = Good(p.Name, p.Value) ? p.Value.Clone() : throw new InvalidDataException($"unknown value for {p.Name}");
        return result;
    }
}
