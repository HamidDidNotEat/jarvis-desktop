# What it changes in Windows

Only in real mode. In practice mode nothing on this page happens. The complete list is in the code in one place, [`Catalogue.cs`](../src/Core/Settings/Catalogue.cs); the app cannot change a setting that is not in it.

## Settings that are saved and put back

`HKCU` is the part of the Windows registry that belongs only to you.

| Setting | Where | Changed by |
|---|---|---|
| Dark mode for programs | `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`, `AppsUseLightTheme` | Dark windows |
| Dark mode for the taskbar and menus | the same place, `SystemUsesLightTheme` | Dark windows |
| Transparency effects | the same place, `EnableTransparency` | Glass |
| Accent color | the function of Windows for it | Accent color, or the wallpaper |
| Animations inside windows, and when a window opens or closes | the function of Windows for it (`SystemParametersInfo`) | Motion |
| Animations in the taskbar | `HKCU\...\CurrentVersion\Explorer\Advanced`, `TaskbarAnimations` | Motion |
| Desktop picture, on every screen | the function of Windows for it | Wallpaper |
| Windows Terminal: no title bar, see-through | its own settings file | Title bars: hidden in the terminal |
| The Windows taskbar hides itself | the function of Windows for it | Bar: every bar of the app |
| The Windows taskbar comes up when a program calls | `HKCU\...\CurrentVersion\Explorer\Advanced`, `TaskbarFlashing` | Bar: every bar of the app |

Windows writes more values by itself when the accent color or the picture changes. The app saves these, too, and puts them back:
- in `HKCU\...\Explorer\Accent`: `AccentColorMenu`, `StartColorMenu`, `AccentPalette`
- in `HKCU\Software\Microsoft\Windows\DWM`: `AccentColor`, `ColorizationColor`, `ColorizationAfterglow`, `ColorizationColorBalance`, `ColorizationAfterglowBalance`, `ColorizationBlurBalance`
- in `HKCU\...\Themes\History\Colors`: `ColorHistory0` to `ColorHistory5`
- in `HKCU\...\Explorer\Wallpapers`: `BackgroundType`, `BackgroundHistoryPath0` to `BackgroundHistoryPath4`
- in `HKCU\...\DesktopSpotlight\Settings`: `EnabledState`

## Things that end with the app

- Corners and title bar colors of the windows of other programs, set with the official function of Windows (`DwmSetWindowAttribute`)
- The Windows taskbars are hidden while our own bar or dock is there (`ShowWindow`), and can be seen again at the end
- The strip at the edge of the screen that belongs to the bar or the dock, so that new windows open next to it. With "makes room", a maximized window gets this strip too
- The places of the desktop icons when that strip moves them: they are noted before, and put back when the strip is gone. An icon that you have moved yourself stays
- Wallpaper Engine is told to play, pause or stop, with its official commands. Its files are never changed
- If you switch it on: the layer with the desktop icons moves with the endless desktop. The saved places of the icons never change, and at the end the layer is where it was
- The icon of the app on the desktop and in the Start menu. It comes when you keep a look for the first time, and goes with "Say goodbye" or its switch on the page "This app"
- Start with Windows, only when it is switched on: one line `Jarvis Desktop` in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`

## How the old values are kept

1. Before the first change, all old values go into `my-windows.json` in `%LOCALAPPDATA%\Jarvis Desktop`, and the file is forced to the disk. Copies of files (Windows Terminal, desktop picture) go into `originals`.
2. An old value that is saved is never overwritten while a look is in use.
3. After writing, the app reads every value again, up to three times. What Windows did not accept is shown on the page **Go back** and is in the log with the reason.
4. A value that cannot be read is not changed.
5. When everything is back and checked, the file is renamed to `my-windows.last.json`. The next look starts with the Windows of that day.

## Ways back

| Way | When |
|---|---|
| Wait 15 seconds, or press **Go back** | Right after a change |
| Page **Go back** | One thing, the last step, or everything |
| `Ctrl+Alt+F9` | From everywhere, at once |
| Menu of the icon at the clock, **Put my own Windows back** | When you do not want to open the window |
| `Put everything back.cmd` in the folder of the app | Also when the app is broken. It uses `restore.ps1` and the PowerShell that is part of every Windows |
| The Windows restore point, if you made one | The last safety net |

`restore.ps1 -Show` only lists what it would put back. `-Folder` names another data folder.

## What it does not do

- It changes no system files and no fonts, and it puts no code into other programs.
- It needs no administrator rights. Only the restore point asks for them, because Windows wants it.
- It does not close or remove the Windows taskbar, it only hides it.
- It installs nothing. Everything is in the folder you unpacked and in `%LOCALAPPDATA%\Jarvis Desktop`.

## Your windows

The endless desktop moves the windows of your programs. It changes nothing in the programs themselves, and never their size, with one exception: a maximized window also gets the strip of the bar. While you use a window that is shown small, a mouse hook follows the mouse. It notes nothing, and it is only there as long as you look from further away. It is no Windows setting, so it also works in practice mode. With "My Windows", at the end of the app and before Windows shuts down, all windows come back onto the screen: those you have not moved yourself exactly to where they were.
