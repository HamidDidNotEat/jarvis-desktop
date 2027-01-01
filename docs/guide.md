# Guide

## The first minutes

Start `JarvisDesktop.exe`. The app begins in **practice mode**: you can try everything, and Windows is not changed. The line at the top of the window says so.

1. Page **Looks**: click a look. The picture shows how your desk would be.
2. Press **Use this look**. The first time, the app asks **Change Windows for real?** and lists every setting that would change. Choose **Only practice** or **Change Windows**.
3. The window becomes a small question at the bottom of the screen: **Keep this look?** You have 15 seconds. **Keep it** keeps the look, **Go back** brings the old one back. If you do nothing, the old look comes back by itself.

You can switch between practice and real at any time on the page **This app**.

## The pages

| Page | What you do there |
|---|---|
| **Looks** | Choose Monolith (Forest, Blue city or Grey forest), Saturn, Workbench, Lean, one of your own looks, or My Windows. Each one says what it costs |
| **Your desk** | Your desk as a map. Click a part to change it. Drag to move, turn the wheel to zoom |
| **Colors** | Accent color: from the picture, Moss, Sky, Sand, Orange, Rose. Glass. Dark windows |
| **Bar** | Island, Full width, Two corners, or the Windows taskbar. On every screen or only on the main one |
| **Dock** | Floating, Left side, or no dock |
| **Windows** | Corners: square, slightly round, round. Title bars: hidden in the terminal, in the color of the look, normal |
| **Motion** | Soft, Quick or Off |
| **Wallpaper** | A painted picture, your own, one you add, or an animated one |
| **Endless desktop** | The desktop without edges: on or off, and where new windows go |
| **Performance** | What each part costs. **Measure again** takes 10 seconds |
| **Go back** | Everything that is different from your own Windows. Put back one thing, undo the last step, or put everything back |
| **This app** | Practice or real, start with Windows, place for the bar, hotkeys, restore point, report, goodbye |

**Search settings** on the left finds every page and every option.

When you have changed something, **Save as my look** keeps it under a name of up to 30 letters, and **Reset** throws your changes away.

## Wallpaper

Each picture brings its own colors: accent color, glass and dark shades are taken from it. **Add yours** makes a copy of your picture in the folder of the app, the original is not touched.

**Animated** needs [Wallpaper Engine](https://store.steampowered.com/app/431960/Wallpaper_Engine/), a paid program on Steam.
- If you have it, a click chooses it and opens its window. Choose a wallpaper there. A few seconds later, bar, dock and accent color follow.
- If you do not have it, the click opens its page on Steam.
- **Moving wallpaper** off: it stands still and saves power.
- With a look that has a still picture, Wallpaper Engine rests. With your own Windows it does what it did before.

## The bar

| Part | Click |
|---|---|
| Sliders | Opens this app |
| Magnifying glass | Opens the launcher |
| Clock and date | Opens the notifications of Windows |
| Dots | One for each desktop of Windows, if there are several. Click one to go there |
| Small map | Your endless desktop: every window as a plate, the frame is the part you see. Click: all windows. The wheel zooms, here and everywhere else on the bar |
| Music | Plays or pauses. The middle mouse button goes to the next song. Only there when something plays |
| Processor | Opens the Task Manager |
| Network, sound, power | Settings of Windows, a small volume panel, and lock, sleep, restart, shut down |
| Arrow down | The other icons of the Windows taskbar |

**Full width** also shows the name of the window in front and the memory in use. **Two corners** has the clock on the left, and network, sound and power on the right.

The Windows taskbar is not closed. It hides itself and comes up when you move the pointer to its edge.

## The dock

It shows the programs you have pinned to the Windows taskbar and all programs with an open window. A click starts a program, brings it to the front, or minimizes it when it is already there. The dock steps aside when a window needs its place, and it sleeps while a game is in front.

## The launcher

Open it with **Alt+Space** and type.

| You type | You get |
|---|---|
| a word | Programs, Windows settings, commands. What you use often comes first |
| `>` and a word | Commands and settings, or run it like in the Windows box "Run" |
| `/` and a word | Recent files, or a search in the File Explorer |
| `:` and a word | Emoji, copied with Enter |
| a path or a web address | Opens it |

**Enter** starts it, **Ctrl+Shift+Enter** starts a program as administrator, **Esc** closes. **Sign out**, **Restart** and **Shut down** ask once more.

## The endless desktop

With a look in use, the desktop has no edges any more. Your windows lie side by side on a ground that is much bigger than the screen, and the screen shows a part of it.

| Do this | and this happens |
|---|---|
| Drag the empty desktop | The ground with all its windows glides along. A quick flick glides on a little |
| Turn the wheel on the empty desktop, or on the bar | You look from further away, toward the mouse. Turn it back and you are at real size again |
| Click a window while you look from further away | You go there |
| Drag a window while you look from further away | It gets another place, also on another screen. A middle click closes it |
| Double click on the empty desktop, or **Ctrl+Alt+J** | Every screen shows all its windows. **Esc** goes back |
| **Ctrl+Alt+Win** and an arrow | Straight to the next window in this direction |
| Open a program | It stays where it opens, and the others make room |
| Choose a window in the dock, or with Alt+Tab | The ground glides until you can see it |

- At real size every window is the real one and works as always. From further away you see live pictures: you can look and choose, but not type.
- Every screen has its own ground. The wallpaper, the bar, the dock and the desktop icons stand still.
- Windows that are "always on top", for example a small video, stay on the screen while the ground moves. So do windows of programs with administrator rights, because Windows does not let other programs move them.
- A right click on the empty desktop, the desktop icons and dragging files there work as always. Only drawing a frame around several icons does not: that is now the way to move around.
- Full-screen games and videos are left alone.
- With "My Windows", when you quit, and when you sign out, every window comes back onto the screen. After a crash the app finds all places again at its next start, and `Put everything back.cmd` brings them back too.
- You can switch it off on the page **Endless desktop**. Then only the view of all windows is left, and it moves no window.

## Hotkeys

| Keys | What |
|---|---|
| Alt+Space | Launcher |
| Ctrl+Alt+J | All windows |
| Ctrl+Alt+Win and an arrow | Fly to the next window in this direction |
| Ctrl+Alt+F10 | Copy a report |

You can change the first three on the page **This app**. If another program already uses the keys, the page says so. All hotkeys sleep while a full-screen game is in front.

## The icon at the clock

A click opens the window. A right click shows a menu: open the app, show all windows, put your own Windows back, copy a report, quit. When you quit, the Windows taskbar comes back; colors and picture of a look you kept stay.

## When something is wrong

Press **Ctrl+Alt+F10** at that moment. The report names what went wrong and why, and is in the clipboard now. Read it before you show it to others, see [privacy](privacy.md).

If the app does not start, use the files in its folder: `Copy report.cmd` and `Put everything back.cmd`.
