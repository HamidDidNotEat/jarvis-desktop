# Jarvis Desktop

One light app that gives Windows 11 the look and feel of a Linux desktop. It has its own bar, dock and launcher, shows all open windows as live pictures, and every change can be undone.

![The window of the app with the look Monolith](docs/pictures/looks.png)

> **Early version.** The automatic tests run against a pretend Windows, so they prove the logic, not every PC. The real changes to Windows have not been tried for days on many computers yet. The app starts in practice mode, where no setting of Windows is changed. Make a restore point before you switch it to real.

## What it does

- **Looks.** Four ready looks, one of them like the Monolith shell in three colors, and always your own Windows. You can change every part and save your own looks.
- **Bar and dock.** Clock, workspaces, music, sound, network and power in the bar. Your programs in the dock. They leave when a window needs the place, and come back when the mouse is at the edge. Drawn by the app itself, with glass over your wallpaper.
- **Launcher** (`Alt+Space`). Finds programs, Windows settings, recent files and emoji.
- **A desktop without edges.** Your windows lie side by side on an endless ground, and the screen shows a part of it. Drag the empty desktop to move around, turn the wheel on it to look from further away, click a window to go there. A new window never covers the others: they make room. You can even click and type in a window while it is small. The windows stay real windows, the wallpaper stands still, and all screens look at the same ground.
- **All windows** (`Ctrl+Alt+J`, or a double click on the empty desktop). Everything that is open, as live pictures.
- **Wallpapers.** Six painted ones, your own pictures, or animated ones from Wallpaper Engine if you have it. The colors follow the picture.
- **Performance.** Shows what every part really costs on your PC, measured, not guessed.
- **A way back.** Every old value is saved before the first change. One click puts everything back, also when the app itself is broken.

![The endless desktop from further away, with test windows and the dots switched on](docs/pictures/endless.png)

![Your desk as a map: click a part to change it](docs/pictures/desk.png)

## Download

Take the newest version from the [releases](../../releases). There are two files for each version:

| File | For whom |
|---|---|
| `JarvisDesktop-2.1.2-with-dotnet.zip` | Everybody. It brings its own .NET, nothing has to be installed |
| `JarvisDesktop-2.1.2.zip` | Smaller, when the .NET 10 runtime (x64) is already on the PC |

It needs Windows 11 (x64) and the WebView2 runtime, which is a part of Windows 11.

## First start

1. Unpack the zip into a folder where it can stay, for example `Documents\Jarvis Desktop`.
2. Start `JarvisDesktop.exe`. The program is not signed, so Windows SmartScreen shows a warning the first time.
3. Choose a look and press **Use this look**. This is practice mode: no setting of Windows is changed.
4. When you like it: page **This app**, make a **Windows restore point**, then switch on **Change Windows for real**. You see a list of everything that will change before you say yes.
5. After every change you have 15 seconds to say **Keep it**. If you do nothing, the old look comes back.

More in the [guide](docs/guide.md).

## Go back

- In the app: page **Go back**, then **Put everything back**.
- Without the app: `Put everything back.cmd` in its folder.
- To remove the app: put everything back, quit it with the icon at the clock, delete its folder and `%LOCALAPPDATA%\Jarvis Desktop`.

[What it changes in Windows](docs/what-it-changes.md) lists every single setting.

## Light

The app was made because a nice desktop should not slow the PC down. On a desktop PC with one large screen in use, the part that is always there needed 9 to 16 MB of memory and no measurable processor time at rest. The window with the settings needs more, but only while it is open. The page **Performance** measures your own PC.

## Privacy

The app itself never goes online, has no account and sends nothing. Its log and its report stay on your PC until you copy them somewhere. Details: [privacy](docs/privacy.md).

## Something went wrong

Press `Ctrl+Alt+F10` at that moment. A report with the problems and their causes is now in the clipboard. If the app does not start, use `Copy report.cmd`. Please read the report before you post it: it has no window titles and nothing you typed, but it does describe your PC. Then open an [issue](../../issues/new/choose).

## Documentation

- [Guide](docs/guide.md): every page and every option
- [What it changes in Windows](docs/what-it-changes.md): every setting, and how it is put back
- [Privacy](docs/privacy.md): what is written where
- [How it works](docs/how-it-works.md): for developers
- [Build and test](docs/build-and-test.md): for developers
- [Changes](CHANGELOG.md): what is new in every version

## Thanks

The ideas come from the [Monolith](https://github.com/apolloKapa/monolith) shell, from DriftWM and from Spatial Canvas. No code of them is used. The app is built with [.NET](https://dotnet.microsoft.com) and [WebView2](https://developer.microsoft.com/microsoft-edge/webview2) by Microsoft, and was written with [Claude Code](https://claude.com/claude-code).

Windows, Steam and Wallpaper Engine belong to their owners. This project has no connection to them.

## License

You may look at the code and use the app for yourself, for free. Selling it or publishing it somewhere else needs permission. The exact words are in [LICENSE](LICENSE).
