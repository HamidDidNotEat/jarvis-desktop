# Jarvis Desktop: the app

Status on 2026-12-27: version 1 in work, **practice mode** (`JarvisApp.Practice` is true): bar, dock and the view of all windows are real, nothing else on the PC changes.

| Folder | What |
|---|---|
| `src\App` | The program `JarvisDesktop.exe`. `--background` = tray icon, hotkeys, canvas, bar, dock, look in use (14 MB). `--window` = second process with the page in WebView2, the messages and the meter. `--icons` = a very short run that reads app icons |
| `src\Core` | Which look is in use and the 15 seconds (`DeskState`), the check of everything the page sends (`LookCheck`), the looks (`Looks.cs`, made by `tools\looks.mjs`), save and restore (`Settings\Engine.cs`, not connected yet), meter |
| `src\Canvas` | All windows as live pictures, one camera per screen. `src\CanvasDemo` tests it |
| `src\Bars` | Our own bar and dock. `Bars.cs` decides what is in view, `Strip.cs` and `Bar.cs` are the bar, `Dock.cs` the dock, `Ink.cs` and `Paper.cs` draw, `Glass.cs` is the glass, `Facts\` asks Windows. `src\BarsDemo` tests it |
| `ui` | The page (HTML, CSS, JavaScript, no libraries). `DESIGN.md` has the rules, `native.js` connects it with the program, `tests\hands.mjs` uses it with real mouse and keys |
| `tools` | `release.ps1` makes the version to try. `icons.mjs` and `looks.mjs` take icons and looks of the page over into C#: run them after every change of `ui\shared\icons.js` or `data.js` |
| `design` | The brief and the pictures of the three directions. The user chose Glass with Map |
| `experiments` | The first tests of the risky parts, and `facts\vt.py` (function places from the Windows headers) |

**Build:** `pwsh tools\release.ps1` makes `artifacts\JarvisDesktop\JarvisDesktop.exe`. For tests: `dotnet build src\App\App.csproj -c Debug --artifacts-path <folder outside the project>`. The only package is Microsoft.Web.WebView2 1.0.4402.50 (in `.packages`).

**Test, without anything on the screen**
- Canvas: `canvas-demo --self-test` (math), `--hidden` (50 times, leftovers), `--picture <folder>`, `--real` (numbers with the real windows)
- Bar and dock: `bars-demo --behave <canvas-demo.exe>`, `--starts`, `--cycle` (memory), `--picture <folder> --look "island float" --wall <file.bmp>`, `--together <file.bmp> --windows <canvas-demo.exe>`
- Page alone: `ui\index.html` in a browser (demo). `node ui\tests\hands.mjs`, needs a browser with `--remote-debugging-port=9333` and an OLD profile folder (never a new one, see `..\APP-BRIEF.md` part 11)
- Whole app: debug build with `--window --data <folder> --test-port 9444`, then talk to the page through that port
- On the screen (say it to the user first, stops when somebody uses the PC): `canvas-demo --auto`, `bars-demo --visible <folder>`

**Rules that must stay**
- The page only asks; `LookCheck` refuses everything that is not on its list. The page cannot load anything from the internet
- Every request gets one answer (`Tell`), also when it is refused, otherwise the page waits
- The canvas never moves or changes a real window, stays closed while a full-screen program is in front, and is a tool window (`WS_EX_TOOLWINDOW`), so that browsers keep drawing under it
- Nothing runs while nothing moves. Bar and dock do not draw while they are out of view
- Nothing on the main thread may wait for Windows' shell: icons come from the helper run, programs are started on their own thread

**Next:** the user tries it. Then the real changes one by one (test VM first), start with Windows, choice of hotkeys, our own launcher.
