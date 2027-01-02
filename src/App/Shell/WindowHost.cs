using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using static JarvisDesktop.App.Win32;

namespace JarvisDesktop.App;

/// <summary>
/// The window of the app: a normal Windows window without the standard title strip, filled with the page from the folder "ui".
/// It runs in its own process. Closing it ends that process and all WebView2 helpers, so nothing of it stays in memory.
/// The page may only talk to us through checked messages, and it can never load anything from the internet.
/// </summary>
sealed class WindowHost(string uiFolder, string dataFolder)
{
    const string Class = "JarvisDesktop.Window", Site = "app.jarvis-desktop.example", Pictures = "pictures.jarvis-desktop.example", Dock = "dock.jarvis-desktop.example", Programs = "programs.jarvis-desktop.example", Start = $"https://{Site}/index.html";
    const int Width = 1180, Height = 780, MinWidth = 960, MinHeight = 640, SmallWidth = 656, SmallHeight = 112;
    static WndProc? _proc; static WindowHost? _open;
    nint _hwnd, _ground; CoreWebView2Controller? _view; bool _small, _wasLarge; RECT _normal;
    public Action<string>? OnMessage; public Action? OnClosed;
    /// <summary>The window opens on this page. Empty = the first one.</summary>
    public string Page = "";
#if DEBUG
    /// <summary>For automatic tests: nobody sees the window, and the test looks into the page through this port.</summary>
    public int TestPort;
#endif
    public bool IsOpen => _hwnd != 0;
    public nint Hwnd => _hwnd;

    public void Open(string ground = "#101113")
    {
        if (IsOpen) { if (IsIconic(_hwnd)) ShowWindow(_hwnd, 9); SetForegroundWindow(_hwnd); return; }
        try { CreateFrame(ground); MakeView(ground); } catch (Exception e) { Log.Error("The window could not be opened", e); Close(); }
    }
    int _again; long _began;
    /// <summary>Puts the page into the frame. Also used when the browser part has ended by itself: twice it is simply started again.</summary>
    async void MakeView(string ground)
    {
        _began = Environment.TickCount64; try
        {
            string arguments = "--disable-background-networking --disable-component-update --disable-sync --no-pings";
#if DEBUG
            if (TestPort > 0) arguments += $" --remote-debugging-port={TestPort} --remote-debugging-address=127.0.0.1";
#endif
            var options = new CoreWebView2EnvironmentOptions(arguments);
            var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(dataFolder, "webview"), options);
            Log.Write($"WebView2 {environment.BrowserVersionString} started, {Environment.TickCount64 - _began} ms after the window"); if (!IsOpen) return;   // closed again while it was starting
            var view = await environment.CreateCoreWebView2ControllerAsync(_hwnd);
            if (!IsOpen) { view.Close(); return; }
            _view = view; Prepare(view, ground); Fit(); view.CoreWebView2.Navigate(Start + (Page.Length > 0 ? "#" + Page : ""));
        }
        catch (Exception e) { Log.Error("The page could not be opened", e); if (IsOpen && _again < 2) { _again++; await Task.Delay(700); if (IsOpen) MakeView(ground); } else Close(); }
    }
    void CreateFrame(string ground)
    {
        _open = this; _ground = CreateSolidBrush(BgrOf(ground)); var inst = GetModuleHandle(0);
        if (_proc == null) { _proc = (h, m, w, l) => _open?.Handle(h, m, w, l) ?? DefWindowProc(h, m, w, l); var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = _proc, Instance = inst, Name = Class, Icon = LoadImage(inst, 32512, 1, 0, 0, 0x8040), Cursor = LoadCursor(0, 32512) }; RegisterClassEx(ref c); }
        GetCursorPos(out var p); var monitor = MonitorFromPoint(p, 1); var i = new MONITORINFO { Size = (uint)Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(monitor, ref i); GetDpiForMonitor(monitor, 0, out uint dpi, out _);
        int w = Math.Min(Width * (int)dpi / 96, i.Work.Width), h = Math.Min(Height * (int)dpi / 96, i.Work.Height);
        _hwnd = CreateWindowEx(0, Class, "Jarvis Desktop", 0x00CF0000, i.Work.Left + (i.Work.Width - w) / 2, i.Work.Top + (i.Work.Height - h) / 2, w, h, 0, 0, inst, 0);
        int dark = 1, border = (int)BgrOf("#5a6157"); DwmSetWindowAttribute(_hwnd, 20, ref dark, 4); DwmSetWindowAttribute(_hwnd, 34, ref border, 4);
        SetWindowPos(_hwnd, 0, 0, 0, 0, 0, 0x1 | 0x2 | 0x4 | 0x20);   // makes Windows ask for the frame size again, now without the title strip
#if DEBUG
        if (TestPort > 0) { int hidden = 1; DwmSetWindowAttribute(_hwnd, 13, ref hidden, 4); ShowWindow(_hwnd, 4); return; }
#endif
        ShowWindow(_hwnd, 5); SetForegroundWindow(_hwnd);
    }

    void Prepare(CoreWebView2Controller view, string ground)
    {
        var web = view.CoreWebView2; var s = web.Settings; uint c = Convert.ToUInt32(ground.TrimStart('#'), 16);
        view.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, (int)(c >> 16), (int)(c >> 8 & 255), (int)(c & 255));
        s.AreDevToolsEnabled = s.AreDefaultContextMenusEnabled = s.AreDefaultScriptDialogsEnabled = s.AreHostObjectsAllowed = s.IsStatusBarEnabled = s.IsZoomControlEnabled = false;
        s.AreBrowserAcceleratorKeysEnabled = s.IsGeneralAutofillEnabled = s.IsPasswordAutosaveEnabled = s.IsSwipeNavigationEnabled = s.IsPinchZoomEnabled = s.IsBuiltInErrorPageEnabled = s.IsReputationCheckingRequired = false;
        s.IsNonClientRegionSupportEnabled = true;   // the page marks the strip that moves the window
        web.SetVirtualHostNameToFolderMapping(Site, uiFolder, CoreWebView2HostResourceAccessKind.DenyCors);
        string pictures = Path.Combine(dataFolder, "pictures"); Directory.CreateDirectory(pictures); web.SetVirtualHostNameToFolderMapping(Pictures, pictures, CoreWebView2HostResourceAccessKind.Allow);   // the small pictures of the user's own wallpapers, nothing else
        foreach (var (host, name) in new[] { (Dock, "icons"), (Programs, "launcher") }) { string icons = Path.Combine(dataFolder, name); Directory.CreateDirectory(icons); web.SetVirtualHostNameToFolderMapping(host, icons, CoreWebView2HostResourceAccessKind.Allow); }      // the icons of the programs, for the page with the apps in the dock
        web.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith($"https://{Site}/", StringComparison.Ordinal)) { e.Cancel = true; Log.Write("Refused to open " + e.Uri); } };
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        web.DownloadStarting += (_, e) => e.Cancel = true;
        web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += (_, e) => { if (!e.Request.Uri.StartsWith($"https://{Site}/", StringComparison.Ordinal) && !new[] { Pictures, Dock, Programs }.Any(h => e.Request.Uri.StartsWith($"https://{h}/", StringComparison.Ordinal)) && !e.Request.Uri.StartsWith("data:", StringComparison.Ordinal)) { e.Response = web.Environment.CreateWebResourceResponse(null, 403, "Blocked", ""); Log.Warn("Refused to load " + e.Request.Uri); } };
        web.WebMessageReceived += (_, e) => { if (e.Source.StartsWith($"https://{Site}/", StringComparison.Ordinal)) OnMessage?.Invoke(e.WebMessageAsJson); };
        web.NavigationCompleted += (_, e) => { string how = $"Page loaded: {e.IsSuccess}, {e.WebErrorStatus}, {Environment.TickCount64 - _began} ms after the window"; if (e.IsSuccess) Log.Write(how); else Log.Error(how); };
        web.ProcessFailed += async (_, e) =>
        {
            Log.Error($"WebView2 stopped: {e.ProcessFailedKind}, {e.Reason}, code {e.ExitCode}"); if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) { web.Reload(); return; } if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited) return;
            _view = null; if (_again++ >= 2) { Close(); return; } await Task.Delay(500); if (IsOpen) MakeView(ground);
        };
    }

    public void Send(string json) { try { _view?.CoreWebView2.PostWebMessageAsJson(json); } catch (InvalidOperationException oops) { Log.Quiet(oops); } }
    public void Do(string? action) { switch (action) { case "minimize": ShowWindow(_hwnd, 6); break; case "maximize": ShowWindow(_hwnd, IsZoomed(_hwnd) ? 9 : 3); break; case "close": Close(); break; } }

    /// <summary>Only as big as the question "Keep this look?", at the bottom of the screen and above everything. And back again.</summary>
    public void Small(bool on)
    {
        if (on == _small || !IsOpen) return; _small = on;
        if (!on) { SetWindowPos(_hwnd, -2, _normal.Left, _normal.Top, _normal.Width, _normal.Height, 0); if (_wasLarge) ShowWindow(_hwnd, 3); return; }
        _wasLarge = IsZoomed(_hwnd); if (_wasLarge) ShowWindow(_hwnd, 9); GetWindowRect(_hwnd, out _normal);
        var i = new MONITORINFO { Size = (uint)Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(MonitorFromWindow(_hwnd, 2), ref i); double k = GetDpiForWindow(_hwnd) / 96.0;
        int side = GetSystemMetricsForDpi(32, GetDpiForWindow(_hwnd)) + GetSystemMetricsForDpi(92, GetDpiForWindow(_hwnd)), w = (int)(SmallWidth * k) + 2 * side, h = (int)(SmallHeight * k) + side;   // plus the invisible borders
        SetWindowPos(_hwnd, -1, (i.Monitor.Left + i.Monitor.Right - w) / 2, i.Monitor.Bottom - h - (int)(124 * k), w, h, 0);
    }

    void Fit() { if (_view == null || !GetClientRect(_hwnd, out var r)) return; _view.IsVisible = !IsIconic(_hwnd); if (r.Width > 0) _view.Bounds = new System.Drawing.Rectangle(0, 0, r.Width, r.Height); }

    unsafe nint? Handle(nint h, uint m, nint w, nint l)
    {
        if (h != _hwnd && _hwnd != 0) return null;
        try
        {
            switch (m)
            {
                case 0x83 when w != 0:   // the frame: keep the borders for resizing, give the title strip to the page
                    var r = (RECT*)l; int top = r->Top; DefWindowProc(h, m, w, l); uint dpi = GetDpiForWindow(h);
                    r->Top = IsZoomed(h) ? top + GetSystemMetricsForDpi(33, dpi) + GetSystemMetricsForDpi(92, dpi) : top; return 0;
                case 0x24: var i = (MINMAXINFO*)l; uint d = Math.Max(96, GetDpiForWindow(h)); i->MinTrack.X = (_small ? 300 : MinWidth) * (int)d / 96; i->MinTrack.Y = (_small ? 60 : MinHeight) * (int)d / 96; return 0;
                case 0x14: GetClientRect(h, out var c); FillRect(w, ref c, _ground); return 1;
                case 0x05: Fit(); return 0;
                case 0x03: _view?.NotifyParentWindowPositionChanged(); return null;
                case 0x07: _view?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); return 0;
                case 0x2E0: var n = (RECT*)l; SetWindowPos(h, 0, n->Left, n->Top, n->Width, n->Height, 0x14); return 0;
                case 0x10: Close(); return 0;
            }
        }
        catch (Exception e) { Log.Error("Error in the window", e); }
        return null;
    }

    public void Close()
    {
        if (_hwnd == 0) return;
        var h = _hwnd; var view = _view; (_hwnd, _view, _small) = (0, null, false); try { view?.Close(); } catch (Exception e) { Log.Error("Closing", e); }
        DestroyWindow(h); DeleteObject(_ground); _open = null; OnClosed?.Invoke();
    }
}
