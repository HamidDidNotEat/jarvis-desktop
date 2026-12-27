# Design of the window ("Glass with Map")

One glass window. A list of names on the left, one page on the right. "Your desk" and its six parts are one map with a camera: a name in the list and the thing on the map are two ways to the same place. The highlight in the list always follows the camera.

## Files
- `index.html` loads: `host.js` (demo or app), `shared\` (icons, data, desk, app, shell), `stage.js` + `stage.css` (the map, classes `m-`), `ui.js` + `style.css` (frame and pages, classes `g-`). `desk.css` owns short names like `.bar`, `.title`, `.win`: never use those elsewhere
- `shared\` belongs to the page and to the background part (see `tools\`). In it: `Desk.update(look, still)`, `App.state.practice` (demo: `?practice=1`), the icon `restore`, and what Windows can really do (corners 0, 4, 8; title bars none, tinted, dark)
- Test: `node tests\hands.mjs --clicks` and `--sizes` (browser on port 9333). It uses real mouse and keys, a slow Windows, and checks every label in all looks with all bars and docks in four window sizes. `node tests\contrast.mjs` measures the contrast of all text from real pictures

## Rules for the code
- The window only asks (`App.select`, `App.tune`, `App.apply`...) and draws on `App.on(...)`. It never writes `App.state` and never expects an answer in the same moment. While it waits, the button says "One moment"
- So the Windows side must answer every call with one `App.on` word, also when it failed. An unknown word simply redraws. The keep box follows `App.state.keepLeft > 0`
- Nothing runs while nothing moves: `requestAnimationFrame` only during a flight, no endless CSS animation, one timer for the minute of the clock. The glass is blurred once into a small canvas, never with a CSS filter
- The Windows side may shrink the real window to the keep box while the question is open: below 240 px of height the box fills the page

## Color
- From the look: `--ground` (darkest), `--accent` (main button, selection, "on"), `--on` (text on the accent), `--tint` (glass). All others are mixed from these: `--text`, `--soft` (second text), `--line` (thin outlines), `--row` and `--rail` (panels of the glass), `--well` (fields, buttons), `--sheet`, `--raise`, `--edge` (solid, for what floats above the map)
- Each wallpaper brings its colors and its `veil` (how dark the glass is over it), in `DATA.walls`. For the user's own pictures the app computes both. All text must reach 4.5:1 on the brightest spot
- The look without glass gets a solid window (`.solid`)

## Type
Segoe UI Variable. Display 28 (name of the look), 20 (page title, box title), 40 (countdown). Text 16 (app name), 14 (names, buttons), 13 (lines, values). Small 12 (costs, sources, list values). Weights 400 and 600. `tabular-nums` for numbers. Second text is `--soft`, never plain grey

## Space and corners
- Steps 4, 8, 12, 16, 24, 32. Window edge 8, rail 270 (236 below 1080 px of width), header 48, gap 16, bottom bar 64
- Corners nest: window 20 (in the app 8, as Windows cuts it; maximized 0), panels 12, rows, buttons and pictures 6 to 10
- Text keeps its size in every window. Pictures and the stage grow. Performance and Go back stop at 1100 px, Looks puts its rows in two columns from 1240 px

## Motion
- Curves: `--out` for entering, `--move` for moving on screen. Press 120 ms, small things 160, highlight 200, panels 220
- The drop of water (300 ms circle from the pointer): only for a look or color chosen with the mouse, and only when the look has really changed
- The flight: critically damped springs, `W = 18`, about 300 ms, a new target keeps the speed. By keyboard there is no movement at all; with reduced motion only short fades
- Motion is shown by a window that flies as on the canvas, because Windows itself can only switch its movements on or off. A moving wallpaper drifts once for 9 s, then rests

## Parts
- **Row**: round icon, name, one line, one control on the right
- **Look chip**: picture, white mark where the bar sits, accent ring when chosen, check mark when in use, name as tooltip
- **Label on the map**: name, value, cost only where it arises, a 1 px line to the thing. Two rows, above and below the screens. In a row the left label gives way
- **Choices beside a part**: small real desktops cut to the piece that differs (`CUT` in `stage.js`), 2 px accent ring and check mark, below them one fact with its source. Always inside the stage, never over the thing they change (`viewOf` in `stage.js` decides place, camera and line)
- **Whole desk**: the button with the tiny map, only while the camera is away
- **Bottom bar**: what changes, "Reset changes", "Use this look"; when it is in use, it says so
- **Keep box**: 640 x 96 at the bottom, the only thing left of the window. "Keep it" has the focus, Esc goes back
- **Message** in the title line: stays until the next click or key
- **Question** (`question(title, line, inside, buttons)`): 496 px, in the middle, the rest gets darker. For what cannot be taken back by one click: the first real change, a name, deleting, goodbye. The main button is on the right, Esc and a click beside it close it
- **Animated** (wallpaper tile with a play sign): a click with the mouse chooses it and opens Wallpaper Engine, the arrow keys only choose. Not installed: the tile is a button that opens the Steam page
- **Something went wrong?** (page This app): the button copies the report, says `One moment` while it is made, then the note at the top tells to paste it. Same in the tray menu and with Ctrl+Alt+F10
- **New hotkey**: the row waits for the keys, Esc keeps the old ones. The words are the app's (`Ctrl+Alt+J`)
- **Found by search**: lights up once in the accent color (1.3 s)

## Words
Simple English, sentence case. Buttons say what happens. A look is a "look". Numbers only from `data.js`, always with their source. Never offer or show something Windows cannot do
