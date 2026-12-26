# Design brief: the window of the app

Written on 2026-12-26 for "stop 1": the user chooses one of three directions. The directions are clickable prototypes. Nothing in them touches Windows.

## Who, when, why

Somebody with one or two big screens who loves the look of Linux desktops. They open this window a few times a week to change how their whole Windows looks, to tune one thing, to see what it costs, or to go back. They are not a developer. Two feelings must win: "I want that one" and "nothing can go wrong". The window is dark, because the room is.

**The one main task:** see a look, use it, keep it or go back.

## What every direction must do (all of it really works)

1. **Choose a look:** 5 looks, Monolith has 3 color variants. The preview (`Desk`) is a real little desktop, never an icon
2. **Tune it:** all 8 tunes from `DATA.tunes`. The preview changes at once
3. **Use it:** "Use this look" changes the screen behind the window. Then "Keep this look?" counts down from 15: "Keep it" or "Go back". At 0 it goes back by itself. This must be impossible to miss and must not cover the new look more than needed
4. **See the cost:** compared with the user's own Windows, in total and per part, with where each number comes from ("measured on this PC", "measured in the test VM", "goal"). "Measure again" plays the example measurement
5. **Go back:** a list of everything that differs from "My Windows", each with "Put back", and "Put everything back". Also undo the last change
6. When the chosen look is the one in use, say so instead of offering "Use this look"

## Rules for all three

- **Color:** the window takes `look.ground` as its darkest color, `look.accent` for the main button, the selection and "on", `look.on` for text on the accent. Changing the look changes the window's colors (240 ms). Tint neutrals with the ground. All text 4.5:1 or better in all 7 looks, also Grey forest (white accent) and Saturn (sand)
- **Type:** Segoe UI Variable: Display from 20 px up, Text for 13 to 19 px, Small for 12 px. Sizes 12, 13, 14, 16, 20, 28, 40. Weights 400 and 600. Never below 12 px. `font-variant-numeric: tabular-nums` for numbers
- **Space:** 4, 8, 12, 16, 24, 32, 48. Tight inside a group, generous between groups. Inner radius = outer radius minus the gap
- **Motion:** press `scale(.97)` 120 ms, small things 160 ms, panels 220 ms, one signature move per direction up to 420 ms. Curves `cubic-bezier(.23,1,.32,1)` for entering and leaving, `cubic-bezier(.77,0,.175,1)` for moving on screen. Only `transform`, `opacity`, `clip-path`. Can be interrupted at any moment. Actions by keyboard are instant. `prefers-reduced-motion`: no movement, short fades
- **States:** hover, pressed, keyboard focus (2 px outline in the accent, 2 px away), disabled, selected, empty ("Nothing to put back. This is your own Windows.")
- **Refuse:** a grid of same-size cards with icon, heading and text; cards in cards; a small label above a heading; numbered labels; capital-letter labels; gradient text; glow; a colored bar on one side of a box; rings; sparklines; emoji; arrows as decoration; invented features, numbers or quotes
- **Words:** simple, short English. A look is a "look" (not theme, preset or skin). Buttons say what happens: "Use this look", "Keep it", "Go back", "Put back", "Put everything back", "Measure again". No jargon, no exclamation marks, no long dashes. Sentence case

## The three directions

They differ in how you find and change things. Layout is the difference, not color.

### 1. Stage: choose with your eyes (`stage\`)
**Idea:** choosing a look is like choosing a film. One big desktop in the middle, its neighbors smaller and darker at the sides, cut by the window's edge (the "coverflow" of the video's wallpaper picker, `reference\11-wallpaper-coverflow.jpg`). No pages, no menu.
**Window 1240 x 800.** Top: 44 px title line, app name left, window buttons right. Middle: the coverflow, center preview about 900 px wide. Under it, centered on one axis: name (40 px), one line, the color variants as three small wallpaper chips, and the main button. Bottom: a quiet tool line: left "Undo", middle the tunes as six to eight words with their current value, right the cost in one short phrase. A tool opens a small panel upward from its own button; the big preview stays visible and changes live.
**Use it with:** drag or flick the desktops sideways with real momentum (project the flick, snap to the nearest, rubber band at the ends), click a neighbor, wheel, left and right keys.
**Signature move:** "Use this look" lets the center desktop grow out of the window until it is the screen; the window comes back on top of it.
**Density:** low. The pictures carry the color, the ground is `look.ground`.

### 2. Glass: find it by name (`glass\`)
**Idea:** the app looks like a part of the video itself: Monolith's own settings window (`reference\07-settings-green.jpg`, `08-settings-grey.jpg`, `09-settings-rows.jpg`, `13-control-center-controls.jpg`). Everything has a name and a place.
**Window 1180 x 780.** The whole window is one glass panel: a frozen, blurred, more vivid, darker copy of the wallpaper behind it (your own element with the picture, lined up with the screen; not `backdrop-filter`), 2 px light outline, 20 px corners. Left rail 270 px, darker glass: on top a live mini desktop with the look's name (it shows the look being prepared), then a working search ("Search settings"), then the pages in groups split by thin lines: Looks / Colors, Bar, Dock, Windows, Motion, Wallpaper / Performance, Go back. Right: page icon on an accent tile, page name, one line; below it rows on darker glass: icon, name, one line of explanation, control on the right (switch with a check mark in the knob, segmented choice, color dots).
**Looks page:** the chosen look large on top with its variants and the main button; the other looks below as wide rows (small preview, name, line, cost), not as a grid.
**Performance page:** "Your Windows" against "With this look", part by part, in plain bars with numbers.
**Signature move:** the drop of water: choosing a look opens a circle from the pointer (`clip-path: circle()`, 300 ms) in which the window already has the new glass and colors (`reference\06-panel-opening-ripple.jpg`).
**Density:** medium to high. Hover: the row gets darker. Page change: the new content fades in from top to bottom in 150 ms, the highlight slides in 200 ms.

### 3. Map: click the thing you want to change (`map\`)
**Idea:** no list of settings. Your desk is drawn as a map: both screens side by side as they really stand (one left, one right, the main one). You click the bar to change the bar. It works like the endless canvas the user is going to get: the camera flies to the part.
**Window 1260 x 800.** Top line: app name, the five looks as a row of names with a small wallpaper chip each (Monolith opens its variants), window buttons. Middle: the map on a calm ground (`look.ground`, a little lighter, with a faint dot grid that moves with the camera so that gliding can be felt). The two screens are `Desk` previews. Short labels with a 1 px line lead to the parts: Bar, Dock, Windows, Wallpaper, Colors, Motion. Each label shows the current value and, where a part costs something, how much ("Bar and dock, 287 MB"). Bottom: the main button with the total cost beside it, and the history as a thin timeline (each change a point; click a point to go back to that moment; "Put everything back" at its start).
**Use it with:** click a part or its label: the camera flies to it (about 300 ms), the part is large, and its choices appear right beside it, each choice shown as a small real preview where the difference is visible. Esc, a click on the empty ground or the wheel flies back. Wheel zooms toward the pointer (45% to 300%), drag glides with a little drift.
**Signature move:** the flight. It can be interrupted and redirected at any moment.
**Density:** medium. Nothing floats without a line or a place.

## Shared base (`shared\`, read only for the designs)

Load in this order: `desk.css`, `icons.js`, `data.js`, `desk.js`, `app.js`, `shell.js`, then your own files.
- `Shell.open({width, height})` draws the simulated screen (it changes when a look is used) and returns the window element. `Shell.buttons()` gives the three window buttons
- `Desk.mount(el, look, {windows, second})` draws a live desktop into `el` at any size (give `el` a width and `aspect-ratio: 16/9`), returns `{update(look)}`. Extra classes for `el` go into `data-keep="..."`. Parts have `data-part="bar|dock|windows|wallpaper"`
- `App`: `look(id?)`, `active()`, `isActive()`, `select(id)`, `step(-1|1)`, `setVariant(id)`, `tune(key, value)`, `resetTunes()`, `apply()`, `keep()`, `revert()`, `undoLast()`, `changes()`, `putBack(key)`, `putAllBack()`, `cost(look?)`, `measure()`, `signed(n, unit)`, `on(fn(why, state))` with why = select, variant, tune, apply, tick, keep, revert, undo, measure. `state.keepLeft` is the countdown, `state.history` the list, `state.measuring` 0 to 40
- `icon(name, size)`; names: sliders search bell wifi volume power cpu memory card palette bar dock launcher window motion image canvas gauge undo check right left down up close minimize maximize plus minus refresh folder terminal play monitor moon info clock drop box corner bluetooth more

## How it is judged

A person who sees the three pictures side by side at thumbnail size must see three different ways to work. Each one must look like a finished Windows app that someone cared about, not like a web page and not like a template.
