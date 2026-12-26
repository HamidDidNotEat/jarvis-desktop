# Jarvis Desktop: the app

Status on 2026-12-26: version 1 in work, **practice mode only** (`JarvisApp.Practice` is true): the window works completely, but nothing changes Windows.

| Folder | What |
|---|---|
| `src\App` | The program `JarvisDesktop.exe`. `--background` = tray icon, hotkeys, canvas, look in use (7 MB). `--window` = second process with the page in WebView2, the messages and the meter |
| `src\Core` | Which look is in use and the 15 seconds (`DeskState`), the check of everything the page sends (`LookCheck`), save and restore (`Settings\Engine.cs`), meter |
| `src\Canvas` | All windows as live pictures, one camera per screen. `src\CanvasDemo` tests it |
| `ui` | The page (HTML, CSS, JavaScript, no libraries). `DESIGN.md` has the rules, `native.js` connects it with the program, `tests\hands.mjs` uses it with real mouse and keys |
| `design` | The three directions and their brief. The user chose Glass with Map |
| `experiments` | The first tests of the risky parts |

**Build:** `dotnet build src\App\App.csproj -c Release --artifacts-path <folder outside the project>`. The only package is Microsoft.Web.WebView2 1.0.4402.50 (in `.packages`).

**Test**
- Canvas: `canvas-demo --self-test` (math), `--hidden` (25 times, nothing on the screen), `--auto` (visible, own test windows, stops when somebody uses the PC)
- Page alone: open `ui\index.html` in a browser (demo), or `?app=1`. Pictures: `node design\tools\shot.mjs`, needs a browser with `--remote-debugging-port=9333` and an OLD profile folder (never a new one, see `..\APP-BRIEF.md` part 11)
- Whole app without anything on the screen: debug build with `--window --data <folder> --test-port 9444`, then talk to the page through that port

**Rules that must stay**
- The page only asks; `LookCheck` refuses everything that is not on its list. The page cannot load anything from the internet
- Every request gets one answer (`Tell`), also when it is refused, otherwise the page waits
- The canvas never moves or changes a real window, stays closed while a full-screen program is in front, and is a tool window (`WS_EX_TOOLWINDOW`), so that browsers keep drawing under it
- Nothing runs while nothing moves. Stop heavy tests when the user plays a full-screen game

**Next:** see the canvas on the screen, bar and dock (our own or Seelen UI: the user decides), the real changes one by one in the test VM, start with Windows, choice of hotkeys.
