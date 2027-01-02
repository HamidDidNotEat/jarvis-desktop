# Puts your own Windows back WITHOUT the app. Works with the PowerShell that is part of every Windows (5.1).
# It needs the file "my-windows.json", in which the app saved the original values before its first change.
#   "Put everything back.cmd" starts it. By hand:  .\restore.ps1 -Show   only shows what it would put back, and changes nothing
param([string]$Folder = "$env:LOCALAPPDATA\Jarvis Desktop", [switch]$Show, [string]$Hive, [int]$Keep)     # -Hive: a private registry file, -Keep: a program that stays open. Both only for tests
$ErrorActionPreference = 'Stop'; $test = $Hive -ne ''; $User = [Microsoft.Win32.Registry]::CurrentUser; $Machine = [Microsoft.Win32.Registry]::LocalMachine

Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices; using System.Text;
public static class Jd {
    [StructLayout(LayoutKind.Sequential)] public struct Pref { public uint Start, Accent; }
    [StructLayout(LayoutKind.Sequential)] public struct AppBar { public int Size; public IntPtr Hwnd; public uint Message, Edge; public int L, T, R, B; public IntPtr Value; }
    [DllImport("uxtheme.dll", EntryPoint = "#120")] static extern int GetPref(out Pref p, bool reload);
    [DllImport("uxtheme.dll", EntryPoint = "#122")] static extern int SetPref(ref Pref p, bool commit);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Spi(uint what, uint n, IntPtr v, uint how);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SpiArray(uint what, uint n, int[] v, uint how);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)] static extern bool SpiText(uint what, uint n, string v, uint how);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref AppBar d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
    delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(Each e, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref uint v, int s);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKeyW(string file, out IntPtr key, int access, int options, int reserved);
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IWall {
        [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string file); [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] out string file);
        [PreserveSig] int GetId(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetRect(IntPtr id, IntPtr r); [PreserveSig] int SetColor(uint c); [PreserveSig] int GetColor(out uint c); [PreserveSig] int SetPosition(int p); [PreserveSig] int GetPosition(out int p); }
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class Wall { }
    public static void Accent(uint start, uint accent) { try { Pref p; if (GetPref(out p, false) >= 0) { p.Start = start; p.Accent = accent; SetPref(ref p, true); } } catch (EntryPointNotFoundException) { } }
    public static bool Effect(string name, bool on) { return name == "MinimizeAnimation" ? SpiArray(0x49, 8, new int[] { 8, on ? 1 : 0 }, 3) : Spi(0x1043, 0, new IntPtr(on ? 1 : 0), 3); }
    public static bool TaskbarHides(bool on) { AppBar d = new AppBar(); d.Size = Marshal.SizeOf(typeof(AppBar)); d.Hwnd = FindWindow("Shell_TrayWnd", null); if (d.Hwnd == IntPtr.Zero) return false; d.Value = new IntPtr(on ? 1 : 2); SHAppBarMessage(10, ref d); return (SHAppBarMessage(4, ref d).ToInt64() & 1) == (on ? 1 : 0); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex, string c, string t, uint style, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l); [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    public static void NoStrips() { IntPtr h = IntPtr.Zero; while ((h = FindWindowEx(IntPtr.Zero, h, "JarvisDesktop.Space", null)) != IntPtr.Zero) { AppBar d = new AppBar(); d.Size = Marshal.SizeOf(typeof(AppBar)); d.Hwnd = h; SHAppBarMessage(1, ref d); } }
    public static void ForgetDeadStrips() { IntPtr h = CreateWindowEx(0x80, "Static", null, 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); AppBar d = new AppBar(); d.Size = Marshal.SizeOf(typeof(AppBar)); d.Hwnd = h; d.Message = 0x8011; d.Edge = 1; if (SHAppBarMessage(0, ref d) != IntPtr.Zero) { SHAppBarMessage(3, ref d); SHAppBarMessage(1, ref d); } DestroyWindow(h); }
    public static bool PlainColor(uint c) { ((IWall)new Wall()).SetColor(c); return SpiText(0x14, 0, "", 3); }
    public static bool Picture(int position, string[] ids, string[] files) { IWall w = (IWall)new Wall(); if (w.SetPosition(position) < 0) return false; bool same = true; foreach (string f in files) if (f != files[0]) same = false; if (same) return w.SetWallpaper(null, files[0]) >= 0; bool any = false; for (int i = 0; i < ids.Length; i++) any = w.SetWallpaper(ids[i], files[i]) >= 0 || any; return any; }
    public static void PlainWindows() { EnumWindows(delegate(IntPtr h, IntPtr l) { if (IsWindowVisible(h)) { uint v = 0; DwmSetWindowAttribute(h, 33, ref v, 4); v = 0xFFFFFFFF; DwmSetWindowAttribute(h, 35, ref v, 4); DwmSetWindowAttribute(h, 36, ref v, 4); } return true; }, IntPtr.Zero); }
    [StructLayout(LayoutKind.Sequential)] public struct Box { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Box r, int s); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint how); [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref Box r, uint how);
    public static bool Visible(long window) { Box r; return DwmGetWindowAttribute(new IntPtr(window), 9, out r, 16) == 0 && MonitorFromRect(ref r, 0) != IntPtr.Zero; }
    public static bool Bring(long window, uint process, int left, int top) { IntPtr h = new IntPtr(window); uint pid; GetWindowThreadProcessId(h, out pid); Box f, w; if (pid != process || DwmGetWindowAttribute(h, 9, out f, 16) != 0 || !GetWindowRect(h, out w)) return false; return SetWindowPos(h, IntPtr.Zero, w.L + left - f.L, w.T + top - f.T, 0, 0, 0x15); }
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int how); [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    public static void Taskbars() { foreach (string c in new string[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) { IntPtr h = IntPtr.Zero; while ((h = FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero) ShowWindowAsync(h, 8); } }
    public static void Icons() { IntPtr v = FindWindowEx(GetShellWindow(), IntPtr.Zero, "SHELLDLL_DefView", null); if (v != IntPtr.Zero) SetWindowPos(v, IntPtr.Zero, 0, 0, 0, 0, 0x4055); }
    public static void Tell(string what) { IntPtr r; SendMessageTimeout(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, what, 2, 400, out r); }
    public static IntPtr Load(string file) { IntPtr k; int e = RegLoadAppKeyW(file, out k, 0xF003F, 0, 0); if (e != 0) throw new Exception("private registry file: " + e); return k; }
}
"@
if ($test) { $root = [Microsoft.Win32.RegistryKey]::FromHandle((New-Object Microsoft.Win32.SafeHandles.SafeRegistryHandle ([Jd]::Load($Hive)), $true)); $User = $root.OpenSubKey('user', $true); $Machine = $root.OpenSubKey('machine', $true) }

function Split-Place([string]$path) {
    $cut = $path.IndexOf('\'); $top = $path.Substring(0, $cut); if ($top -eq 'HKCU') { $root = $User } elseif ($top -eq 'HKLM') { $root = $Machine } else { throw "This script never touches $top" }
    [pscustomobject]@{ Root = $root; Sub = $path.Substring($cut + 1) }
}
function Read-Now($v) {
    $p = Split-Place $v.Path; $key = $p.Root.OpenSubKey($p.Sub); if ($null -eq $key) { return '(not set)' }
    try {
        if (@($key.GetValueNames()) -notcontains $v.Name) { return '(not set)' }
        $raw = $key.GetValue($v.Name, $null, 'DoNotExpandEnvironmentNames')
        switch ($key.GetValueKind($v.Name)) {
            'DWord'  { 'DWord ' + [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$raw), 0) }
            'QWord'  { 'QWord ' + [BitConverter]::ToUInt64([BitConverter]::GetBytes([long]$raw), 0) }
            'Binary' { 'Binary ' + ([BitConverter]::ToString($raw) -replace '-') }
            default  { "$_ " + ($raw -join "`0") }
        }
    } finally { $key.Dispose() }
}
function Set-Back($v) {
    $p = Split-Place $v.Path
    if ($v.Exists) {
        $data = @($v.Data)
        $raw = switch ($v.Kind) {
            'DWord'       { [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$data[0]), 0) }
            'QWord'       { [BitConverter]::ToInt64([BitConverter]::GetBytes([uint64]$data[0]), 0) }
            'Binary'      { $b = New-Object byte[] ($data[0].Length / 2); for ($i = 0; $i -lt $b.Length; $i++) { $b[$i] = [Convert]::ToByte($data[0].Substring($i * 2, 2), 16) }; , $b }
            'MultiString' { , [string[]]$data }
            default       { [string]$data[0] }
        }
        $key = $p.Root.CreateSubKey($p.Sub); try { $key.SetValue($v.Name, $raw, [Microsoft.Win32.RegistryValueKind]$v.Kind) } finally { $key.Dispose() }; return
    }
    $key = $p.Root.OpenSubKey($p.Sub, $true); if ($null -ne $key) { try { $key.DeleteValue($v.Name, $false) } finally { $key.Dispose() } }
    $at = $v.Path                                                                                  # also remove the keys the app had to create, as long as they are completely empty
    while ($at.Length -gt $v.KeyBase.Length -and $at -ne $v.KeyBase) {
        $q = Split-Place $at; $key = $q.Root.OpenSubKey($q.Sub); if ($null -ne $key) { $full = $key.ValueCount -gt 0 -or $key.SubKeyCount -gt 0; $key.Dispose(); if ($full) { break } }
        $q.Root.DeleteSubKey($q.Sub, $false); $at = $at.Substring(0, $at.LastIndexOf('\'))
    }
}
# What is not a plain registry value: Windows has a function for it
function Set-WindowsBack($v) {
    $d = @($v.Data); $name = ($v.Path -split '\\')[1]
    if ($test -and $name -ne 'Terminal') { "  (test) $($v.Id): $(@{ Effects = 'animation'; Taskbar = 'taskbar'; Colors = 'accent color'; Desktop = 'picture' }[$name]) would go back to $($d -join ', ')"; return }
    switch ($name) {
        'Effects' { if (-not [Jd]::Effect($v.Name, $d[0] -eq '1')) { throw 'refused' }; if ($d.Count -gt 1 -and $v.Name -eq 'MinimizeAnimation') { $at = 'HKCU:\Control Panel\Desktop\WindowMetrics'; if ($d[1] -eq '-') { Remove-ItemProperty $at -Name MinAnimate -ErrorAction SilentlyContinue } else { Set-ItemProperty $at -Name MinAnimate -Value $d[1].Substring(1) -Type String } }; "  animations: $(if ($d[0] -eq '1') { 'on' } else { 'off' })" }
        'Taskbar' { if (-not [Jd]::TaskbarHides($d[0] -eq '1')) { throw 'refused' }; if ($d[0] -ne '1') { foreach ($n in 'StuckRects3', 'MMStuckRects3') { $at = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\$n"; $k = Get-Item $at -ErrorAction SilentlyContinue; if ($k) { foreach ($x in $k.GetValueNames()) { $b = $k.GetValue($x); if ($b -is [byte[]] -and $b.Length -gt 8 -and ($b[8] -band 1)) { $b[8] = $b[8] -band 0xFE; Set-ItemProperty $at -Name $x -Value $b -Type Binary } } } } }; "  taskbar: $(if ($d[0] -eq '1') { 'hides itself, as before' } else { 'always there' })" }
        'Colors'  { [Jd]::Accent([Convert]::ToUInt32($d[0], 16), [Convert]::ToUInt32($d[1], 16)); '  accent color' }
        'Desktop' {
            $say = @{}; foreach ($x in $d | Where-Object { $_ -notmatch '\|' }) { $k, $w = $x -split '=', 2; $say[$k] = $w }
            if ($say.kind -eq 'color') { if (-not [Jd]::PlainColor([Convert]::ToUInt32($say.color, 16))) { throw 'refused' }; '  desktop: a plain color'; break }
            $ids = @(); $files = @(); foreach ($x in $d | Where-Object { $_ -match '\|' }) { $s = $x -split '\|'; $ids += $s[0]; $files += $(if ($s.Count -gt 2 -and -not (Test-Path -LiteralPath $s[1])) { $s[2] } else { $s[1] }) }
            if ($files.Count) { if (-not [Jd]::Picture([int]$say.position, $ids, $files)) { throw 'refused' }; "  desktop picture: $(Split-Path $files[0] -Leaf)" }
            if ($say.kind -eq 'slideshow') { '  Your slideshow has to be switched on again: Settings, Personalization, Background.' }
        }
        'Terminal' { if ($d.Count -gt 3 -and (Test-Path -LiteralPath $d[3])) { $file = if ($test) { Join-Path (Split-Path $Folder) 'terminal.json' } else { "$env:LOCALAPPDATA\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json" }; if (Test-Path -LiteralPath $file) { Copy-Item -LiteralPath $file "$file.before-restore" -Force; Copy-Item -LiteralPath $d[3] $file -Force; '  Windows Terminal: its settings from before' } } }
    }
}

$file = Join-Path $Folder 'my-windows.json'; $saved = @(); if (Test-Path -LiteralPath $file) { $saved = @(Get-Content -Raw -Encoding UTF8 -LiteralPath $file | ConvertFrom-Json | ForEach-Object { $_ }) }
function Want($v) { if ($v.Exists) { $v.Kind + ' ' + (@($v.Data) -join "`0") } else { '(not set)' } }
$live = @($saved | Where-Object { $_.Path -like 'WINDOWS\*' }); $plain = @($saved | Where-Object { $_.Path -notlike 'WINDOWS\*' })
if ($Show) { "Would put back $($live.Count) things through Windows itself and these values:"; foreach ($v in $plain) { $now = Read-Now $v; if ($now -cne (Want $v)) { "  {0}: {1} -> {2}" -f $v.Id, $now, (Want $v) } }; return }

if (-not $test) {
    'Closing the app ...'; [Jd]::NoStrips(); Get-Process JarvisDesktop -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $Keep } | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 700; [Jd]::ForgetDeadStrips(); [Jd]::PlainWindows(); [Jd]::Taskbars(); [Jd]::Icons()      # bar, dock and the strip at the top disappear with it, taskbar and desktop icons can be seen again
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Jarvis Desktop' -ErrorAction SilentlyContinue                                                            # it no longer starts with Windows
    foreach ($f in 'desk.json', 'order.json', 'icons.json') { $at = Join-Path $Folder $f; if (Test-Path -LiteralPath $at) { Move-Item -LiteralPath $at "$at.old" -Force } }                                 # and it will not put the look on again
}
# The endless desktop: windows that were out of view come back onto the screen
$ground = Join-Path $Folder 'ground.json'; if (-not $test -and (Test-Path -LiteralPath $ground)) {
    $n = 0; try { foreach ($w in @((Get-Content -Raw -Encoding UTF8 -LiteralPath $ground | ConvertFrom-Json).Windows)) { if ($w.Touched -and [Jd]::Visible($w.Window)) { continue }; $x, $y = if ($w.Touched) { (80 + 30 * ($n % 10)), (80 + 30 * ($n % 10)) } else { $w.Home[0], $w.Home[1] }; if ([Jd]::Bring($w.Window, $w.Process, $x, $y)) { $n++ } } } catch { '  the places of the windows could not be read' }
    Remove-Item -LiteralPath $ground -Force -ErrorAction SilentlyContinue; "  $n windows are where they were before"
}
if (-not $test) { $we = (Get-ItemProperty 'HKCU:\Software\WallpaperEngine' -ErrorAction SilentlyContinue).installPath; if ($we -and (Test-Path -LiteralPath $we) -and (Get-Process wallpaper64, wallpaper32 -ErrorAction SilentlyContinue)) { & $we -control play; '  Wallpaper Engine plays again' } }
if (-not $saved.Count) { 'Nothing to put back: the app has not changed any Windows setting, or everything is back already.'; return }
$bad = @(); foreach ($v in $live) { try { Set-WindowsBack $v } catch { $bad += $v.Id } }; if (-not $test) { Start-Sleep 1 }
$back = 0
foreach ($round in 1, 2) { foreach ($v in $plain) { if ((Read-Now $v) -ceq (Want $v)) { continue }; try { Set-Back $v; $back++ } catch { if ($bad -notcontains $v.Id) { $bad += $v.Id } } }; if (-not $test) { [Jd]::Tell('ImmersiveColorSet'); [Jd]::Tell('TraySettings'); Start-Sleep -Milliseconds 600 } }
foreach ($v in $plain) { if ((Read-Now $v) -cne (Want $v) -and $bad -notcontains $v.Id) { $bad += $v.Id } }
"$back values put back."
if ($bad.Count) { "Windows did not accept: $($bad -join ', ')"; exit 1 }
Move-Item -LiteralPath $file (Join-Path $Folder 'my-windows.last.json') -Force
'Done. This is your own Windows again.'
