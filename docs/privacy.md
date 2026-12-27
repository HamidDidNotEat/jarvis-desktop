# Privacy

**Short: nothing leaves your PC.** The app has no account, no statistics, no update check and no server.

## Network

The app itself opens no connection. Its page may only load files of the app and the small pictures of your own wallpapers; everything else is refused and noted in the log. Three things can lead to the internet, and only when you click them: "Animated" opens the Steam page of Wallpaper Engine in your browser when it is not installed, the launcher opens a web address that you type, and the programs you start do what they always do. The page is shown by Microsoft's WebView2, which is a part of Windows.

## What is written on your PC

Everything is in `%LOCALAPPDATA%\Jarvis Desktop`:

| File | What is in it |
|---|---|
| `app.json`, `desk.json`, `looks.json`, `pictures.json`, `engine.json` | Your choices, your looks, the colors of your pictures |
| `my-windows.json` | The old values of the Windows settings, so that everything can be put back |
| `pictures`, `icons`, `launcher` | Small copies of your wallpapers, icons and the list of your programs |
| `log.txt`, `log.old.txt` | What the app did, at most about 8 MB |
| `reports` | The newest reports you have made |
| `webview` | What WebView2 needs for the page |

Delete the folder and all of it is gone. Put everything back first, because `my-windows.json` is needed for that.

## What is in the log and in a report

- Times, clicks on parts of the app, hotkeys, settings before and after, errors
- About your PC: Windows version, language, screens, graphics card, memory, model of the PC, free space
- Which programs have a window open (only the file name of the program), and which programs run that often disturb others
- Paths of files the app used, for example your wallpaper. Your user folder is shown as `%USERPROFILE%`

Never in it: titles of windows, what you type (also not in the launcher), contents of documents. A picture of the screens is only made inside a virtual machine.

**Read a report before you post it in public.** It stays on your PC until you paste it somewhere.
