# How it works

For developers. The app is C# on .NET 10 with plain Win32 functions, and a page in HTML, CSS and JavaScript without libraries. The only package is WebView2.

## Three kinds of processes

| Process | Lives | Does |
|---|---|---|
| `JarvisDesktop.exe --background` | always | Icon at the clock, hotkeys, bar, dock, launcher, view of all windows, which look is in use. No web page inside, so it stays small |
| `JarvisDesktop.exe --window` | while the window is open | Hosts the page in WebView2, carries messages, measures. When it is closed, all its memory is free again |
| Short runs, for example `--change` | some seconds | Do one heavy thing and end: change Windows, read a picture, list the programs, make a report. What Windows loads for this never stays in memory |

Why the changes are a short run: a slow Explorer cannot make the bar hang, and "put everything back" works the same way without the app.

## From a click to Windows

```mermaid
sequenceDiagram
    participant P as Page
    participant W as Window process
    participant B as Background process
    participant C as Short run --change
    participant X as Windows
    P->>W: message { cmd: "apply", look }
    W->>B: the same text (WM_COPYDATA)
    B->>B: LookCheck: only known looks, options and values
    B->>C: order.json
    C->>X: read all values
    C->>C: save the old ones to disk
    C->>X: write, read again, up to 3 rounds
    C-->>B: answer.json: what changed, what was refused
    B-->>W: new state
    W-->>P: draw it, ask "Keep this look?"
```

## Security between page and program

- The page only asks. `LookCheck` refuses everything that is not on its list, and `JarvisApp.FromWindow` knows only a fixed set of commands.
- The page can load only its own files and the small pictures of the wallpapers. Every other address is answered with 403 and noted.
- The page never names a file or an address. For a picture it asks for the dialog of Windows; for Wallpaper Engine the program knows the two addresses.

## The parts

- **Settings** (`src/Core/Settings`): a look says everything it wants. Whatever the app has touched before and the look does not mention goes back to its old value. "My Windows" wants nothing, so everything goes back. See [what it changes](what-it-changes.md).
- **Looks** (`src/Core/Look.cs`): the looks are written once, in `ui/shared/data.js`. `tools/looks.mjs` makes the C# side from it.
- **Colors from a picture** (`Photo.cs`): the accent is the strongest color of the lit parts, the dark shades come from the same family. Text stays readable on the brightest spot.
- **Bar and dock** (`src/Bars`): own windows, drawn only when something changes. The glass is one blurred copy of the desktop picture, made once, not a blur in every frame. `Stage.cs` keeps the strip for the bar with the official function for app bars.
- **Endless desktop** (`src/Canvas`). At rest every window is the real one at its real place, windows out of view wait next to the screens. While something moves or is small, one window of ours covers the screen with live pictures of all windows (DWM thumbnails, drawn by Windows itself), exactly where the windows are. At the end the real windows are moved to where their pictures are, then the cover vanishes. The empty desktop is caught by an invisible window directly above it, with holes for the icons: it has no picture at all, so it costs nothing. At rest nothing runs, Windows tells us when a window comes, goes or gets the focus.
- **Using small windows** (`Reach.cs`). The real window stands unseen below the cover, always so that the point under the mouse is the same one in the picture and in the real window. The cover lets the mouse through, so clicks, wheel and keys are real and nothing is imitated. A mouse hook on a thread of its own moves the window along, just before Windows passes on the mouse. The cover is always on top, but below the bars, because a clicked window would come up above it. Menus that open get their real size, and the window stands still as long as one is open.
- **Making room** (`Bars.cs`). Bar and side dock keep their strip, so desktop icons and new windows never lie below them. When a maximized window ends next to such a strip, it gets the strip too, and the bar leaves at the same moment.
- While you look from further away, the real windows stand like a fan below the cover, because a browser stops drawing when its window cannot be seen.
- **Wallpaper Engine** (`Real.cs`): told with its official commands. A change of its settings file wakes the app, which then looks at the desktop again, at most twice, and takes the new colors.
- **Log and report** (`Log.cs`, `Report.cs`): see [build and test](build-and-test.md).

At rest nothing runs: no timers in short steps, no polling. Everything waits for a message of Windows.

## After a crash

The background part starts itself again, and Windows is asked to do the same. So bar and taskbar are never left half done. The old values are on the disk before anything changes, so even a power cut in the middle loses nothing.

## How it is tested without touching the PC

- **A private registry file** and a pretend Windows take the place of the real ones. The settings test saves, changes, breaks off at every single step, and puts back, then compares everything.
- **The whole app** runs like this, too, in the debug version. Its windows are drawn but hidden.
- **The page** is used with real mouse and key events in a browser.
- **For real** only in a virtual machine: `JarvisDesktop.exe --check` tries every look, takes pictures and puts everything back.
