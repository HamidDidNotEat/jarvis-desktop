# Changes

## 2.1.2 (2 January 2027)

**Better**
- The version is in the name of the package and of the folder in it.
- A new version takes over from the old one: when it is opened, the old one ends, and autostart and the icon on the desktop open the new one.

## 2.1.1 (2 January 2027)

**Better**
- The test for the virtual machine also takes a screenshot across both screens with the tool of Windows, once without the app and once with it. So it shows whether the app is in its way.

## 2.1.0 (2 January 2027)

**New**
- All screens look at one and the same ground: pull on one, and the windows glide over to the other. Or each screen on its own, as before.
- Interaction range: click, scroll and type in a window while it is shown small, down to 75, 50 or 25 percent of its size.
- Bar and dock make room: they leave when a window needs the place, and come back when the mouse stays at the edge for a moment. Or they are always there, or only at the edge.
- A maximized window gets the whole screen.
- Page "Screens": which screens have a bar and a dock, and when they hide.
- Page "Apps in the dock": add programs, take them out, change their order. Also with a right click in the dock or in the launcher, and by pulling an icon.
- Info boxes: stay on something with the mouse, and it is explained.
- A picture of any part of the screens, also across two of them: `Ctrl+Alt+PrintScreen`.
- `Ctrl+Alt+F9` puts your own Windows back at once, `Ctrl+Alt+F11` opens the app. An icon on the desktop and in the Start menu.
- The desktop icons can move along with the ground. The dots of the ground can be switched on and off (off at first).

**Better**
- The Windows taskbar is completely hidden while our own bar or dock is there. It no longer comes up at the lower edge.
- A new window only moves those on its own screen.
- Without a graphics card (virtual machine, remote session) much less is drawn.

**Fixed**
- Windows took the endless desktop for a full-screen program: the hotkey for all windows did nothing then, and notifications were held back.
- In a look with square corners, the window of the app still drew round ones.

## 2.0.0 (1 January 2027)

**New**
- The desktop itself is an endless ground. Windows lie side by side, drag the empty desktop to move around, turn the wheel to look from further away, click a window to go there.
- A new window never covers the others: they make room. A window that comes to the front comes into view.
- A small map in the bar shows where your windows are. The wheel over the bar zooms.
- Two switches on the page "Endless desktop".

**Better**
- "Two corners" has its own strip at the top now, so the clock no longer covers a desktop icon.
- The animation setting and the note about the taskbar go back exactly as they were, also in a remote session.

**Fixed**
- The colored frame around a window and the dark plate of a minimized one were missing in the view of all windows.

## 1.2.0 (27 December 2026)

**New**
- One precise log for all parts of the app: every Windows setting with its value before and after, clicks, hotkeys, slow moments, crashes, and errors with their place in the code.
- A report with one click, `Ctrl+Alt+F10`, the menu of the icon at the clock, or `Copy report.cmd`: problems first, then the notes of Windows about crashes, wanted and real settings, the windows on the screen, the PC, and what happened.

**Better**
- The previews show a new picture as soon as the animated wallpaper has changed.
- After a restart of the PC, Wallpaper Engine is stopped again when the look has a still picture.
- A wallpaper that changes its colors all the time no longer changes the colors of Windows without end.
- When Wallpaper Engine only runs because of the app, it is stopped again with your own Windows.

**Fixed**
- The list of programs in the launcher could crash when two parts of the app wrote it at the same moment.

## 1.1.0 (27 December 2026)

**New**
- The wallpaper "Animated" opens your Wallpaper Engine. If it is not installed, it opens its page on Steam. Bar, dock and accent color follow the wallpaper.

**Better**
- The colors taken from dark pictures: only the lit parts count, not a black sky.

## 1.0.0 (27 December 2026)

The first complete version.
- Four looks, one of them in three colors, own looks, own pictures with their own colors, six painted wallpapers
- Own bar (three kinds), dock (two kinds) and launcher
- All windows as live pictures, on every screen
- Real changes to Windows with a list before the first one, 15 seconds to keep a look, and three ways back
- Practice mode, performance meter, choice of hotkeys, start with Windows
- A test for a virtual machine that tries every look for real

The files of 1.0.0 and 1.1.0 were built again from their original code for this page. Private example data and pictures of others were replaced in all versions before publishing.
