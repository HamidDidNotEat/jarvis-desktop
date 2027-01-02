# Build and test

For developers. How the parts work together is in [how it works](how-it-works.md). You need Windows 11, the .NET 10 SDK and PowerShell 7; Node.js for the tests of the page.

| Folder | What |
|---|---|
| `src\App` | The program `JarvisDesktop.exe`. `--background` = tray icon, hotkeys, canvas, bar, dock, launcher, look in use (16 MB). `--window` = second process with the page in WebView2, the messages and the meter. Short runs that do one thing and end: `--change` (changes Windows), `--own`, `--engine`, `--picture`, `--places`, `--icons`, `--apps`, `--restore`, `--report`, `--check`. `Real.cs` = corners and title colors, Wallpaper Engine, start with Windows, hotkeys |
| `src\Core` | Which look is in use and the 15 seconds (`DeskState`), what a look is (`Look.cs`, `Looks.Data.cs` is made by `tools\looks.mjs`), the check of everything the page sends (`LookCheck`), meter |
| `src\Core\Settings` | `Catalogue.cs` = everything the app may change in Windows. `Engine.cs` = saves the originals, changes, checks, puts back. `Live.cs` = what Windows has its own function for. `ChangeRun.cs` = the short run. `Photo.cs` = pictures and their colors. `CoreTest` tests all of it in a private registry file |
| `src\Canvas` | The endless desktop: `World` (places of all windows), `Cover` (the moving view), `Pane` (the empty desktop), `CanvasView` (mouse, keys, new windows). `src\CanvasDemo` tests it |
| `src\Bars` | Bar, dock, launcher. `Bars.cs` decides what is in view, `Stage.cs` = one screen and the strip that belongs to the bar, `Strip.cs` and `Bar.cs` = the bar, `Dock.cs`, `Launcher.cs` with `AppList.cs`, `Ink.cs` and `Paper.cs` draw, `Glass.cs` = the glass, `Facts\` asks Windows. `src\BarsDemo` tests it |
| `ui` | The page (HTML, CSS, JavaScript, no libraries). `DESIGN.md` has the rules, `native.js` connects it with the program, `tests\hands.mjs` uses it with real mouse and keys |
| `walls` | The wallpapers, painted by `tools\walls\paint.html`, saved by `node tools\walls.mjs` |
| `package` | What lies next to the program: `restore.ps1` with `Put everything back.cmd`, and the test for the VM |
| `tools` | `release.ps1` makes the version to use, with `-Vm` also the package for the VM. `icons.mjs` and `looks.mjs` take icons and looks of the page over into C#: run them after every change of `ui\shared\icons.js` or `data.js` |
| `design` | The brief of the first design |
| `experiments` | The first tests of the risky parts, and `facts\vt.py` (function places from the Windows headers) |

**Build:** `pwsh tools\release.ps1` makes `artifacts\JarvisDesktop\JarvisDesktop.exe`. For tests: `dotnet build src\App\App.csproj -c Debug --artifacts-path <folder outside the project>`. The only package is Microsoft.Web.WebView2 1.0.4402.50 (in `.packages`).

**Test, without anything on the screen and without touching this PC**
- Save, change, put back: `core-test --work <empty folder> --restore package\restore.ps1`, also with `--bare`. Colors of a picture: `core-test --colors <files>`
- Whole app with "real" changes in a pretend Windows: debug build, variable `JARVIS_PRETEND=<folder>`, `--window --data <folder> --test-port 9444`, then talk to the page through that port
- Corners and title colors: debug build, `--paint-test <folder> <canvas-demo.exe>`
- Canvas: `canvas-demo --self-test` (math), `--hidden` (50 times, leftovers), `--picture <folder>`, `--real` (numbers with the real windows)
- One ground for all screens, small windows in use, desktop icons, pictures of the screens: `canvas-demo --shared`. All choices of the pages in the whole app: `node ui\tests\wishes.mjs <JarvisDesktop.exe> <folder>`. With the real mouse (only when nobody uses the PC): `canvas-demo --real-use`
- Endless desktop: `canvas-demo --ground` (real windows of other programs, cloaked), `--scene <wallpaper> --shots <folder>` (pictures), `node ui\tests\ground.mjs <JarvisDesktop.exe> <folder> <canvas-demo.exe>` (in the whole app, with a crash)
- Bar, dock, launcher: `bars-demo --behave <canvas-demo.exe>`, `--launcher <folder> --type "fire"`, `--starts`, `--cycle` (memory), `--picture <folder> --look "island float" --wall <file.bmp>`
- Whole app with a pretend Windows (debug build, nobody sees it): `node ui\tests\engine.mjs <JarvisDesktop.exe> <folder>` (pretend Wallpaper Engine), `node ui\tests\report.mjs <JarvisDesktop.exe> <folder>` (breaks things on purpose, checks that the report names every cause)
- Page alone: `ui\index.html` in a browser (demo). `node ui\tests\hands.mjs --clicks`, then `--sizes`. Needs a browser with `--remote-debugging-port=9333` and a profile folder of its own
- For real, only in the VM: `JarvisDesktop.exe --check`

**Rules that must stay**
- The page only asks; `LookCheck` refuses everything that is not on its list. The page cannot load anything from the internet, only the small pictures of the user's own wallpapers
- Every request gets one answer (`Send`), also when it is refused, otherwise the page waits
- An original value goes to disk before anything is changed, and it is never overwritten while a look is in use
- Only `--change` changes settings of Windows, one run at a time. Never call it from the main thread and wait
- The Windows taskbar only hides itself. Never hide or close its window
- The strip for the bar is taken after the icon places are saved, and given back before they are restored
- Real windows are only moved, never resized, and always without waiting for them. Whoever moves them must be able to bring them back: places go to `ground.json` at every rest
- A stretched live picture is cut off by Windows (build 26300) unless only an inner part of its source is used (`Plates.Edge`)
- The canvas stays closed while a full-screen program is in front, and is a tool window (`WS_EX_TOOLWINDOW`), so that browsers keep drawing under it
- Nothing runs while nothing moves. Bar and dock do not draw while they are out of view
- Nothing on the main thread may wait for Windows' shell: icons and the list of programs come from helper runs, programs are started on their own thread

## The log and the report
- `src\Core\Log.cs`: one file `log.txt` in the data folder (`%LOCALAPPDATA%\Jarvis Desktop`) for all processes, one line per event, with milliseconds. Blank = happened, `!` = not as it should be, `X` = error with its whole story. At 4 MB it becomes `log.old.txt`.
- Write with `Log.Write / Warn / Error(text, e)`. An error the app can do without: `Log.Quiet(e)` (notes the place in the code, only the first three times). Functions of Windows: `Log.Ok(bool, "what")`, `Log.Hr(result, "what")` note the reason Windows gives. Never an empty `catch`.
- Never in the log: window titles, typed text, lines per frame. At rest nothing is written (one line per hour).
- `src\App\Report.cs` (`--report`): problems first, then Windows' event log, crash files, wanted and real settings, windows on the screen, this PC, our files, timeline. To the clipboard and to `reports\`. Only in a virtual machine it also takes a picture of the screens.
