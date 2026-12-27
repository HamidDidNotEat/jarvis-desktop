using System.Diagnostics;
using System.Text.Json;
using JarvisDesktop.Metering;

namespace JarvisDesktop.App;

/// <summary>
/// The window process: shows the page, carries messages between the page and the background part, and measures when asked.
/// It decides nothing about Windows. When the window is closed, the process ends and all its memory is free again.
/// </summary>
sealed class WindowPart(Hub hub, string ui, string data, int port, string same)
{
    const uint MeasureTimer = 1; const int Steps = 40;   // 40 x 250 ms = 10 seconds
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly WindowHost _window = new(ui, data); Meter? _meter; int _step;

    public void Run()
    {
        StartBackground();
        _window.OnMessage = FromPage; _window.OnClosed = () => { _meter?.Dispose(); Win32.PostQuitMessage(0); };
#if DEBUG
        _window.TestPort = port;
#else
        _ = port;
#endif
        hub.OnText = text => { switch (text) { case "show": _window.Open(); break; case "close": _window.Close(); break; default: FromBackground(text); break; } };
        hub.OnTimer = _ => Measure();
        _window.Open(); Hub.Loop();
    }

    void StartBackground()
    {
        if (Win32.FindWindow(Hub.Background, null) != 0) return;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--background " + same))?.Dispose();
        for (int i = 0; i < 60 && Win32.FindWindow(Hub.Background, null) == 0; i++) Thread.Sleep(50);
    }

    /// <summary>The state goes to the page. While the question "Keep this look?" is open, the window is only as big as the question, so that the new desktop can be seen.</summary>
    void FromBackground(string text)
    {
        _window.Send(text);
        using var m = JsonDocument.Parse(text); _window.Small(m.RootElement.GetProperty("state").GetProperty("keepLeft").GetInt32() > 0);
    }

    void FromPage(string text)
    {
        try
        {
            using var m = JsonDocument.Parse(text); var r = m.RootElement;
            switch (r.GetProperty("cmd").GetString())
            {
                case "window": _window.Do(r.GetProperty("action").GetString()); break;
                case "measure": Begin(); break;
                default: if (!Hub.Tell(Hub.Background, text)) { StartBackground(); if (!Hub.Tell(Hub.Background, text)) { Log.Write("The background part does not answer"); _window.Send("{\"why\":\"refused\",\"state\":{}}"); } } break;
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { Log.Write("Refused a message of the page: " + e.Message); }
    }

    void Begin()
    {
        if (_step > 0) return;
        Win32.GetWindowThreadProcessId(Win32.FindWindow(Hub.Background, null), out uint pid); _meter?.Dispose(); _meter = new((int)pid); _meter.Begin(); _step = 1; Win32.SetTimer(hub.Hwnd, MeasureTimer, 250, 0); Show(null);
    }
    void Measure()
    {
        if (_meter == null) return;
        if (++_step % 4 == 0) _meter.SampleCard();
        if (_step <= Steps) { Show(null); return; }
        Win32.KillTimer(hub.Hwnd, MeasureTimer); _step = 0; Show(_meter.Finish());
    }
    void Show(MeterResult? measured) => _window.Send(JsonSerializer.Serialize(new { why = "measure", state = new { measuring = _step }, measured }, Json));
}
