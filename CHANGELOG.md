# Changes

## 1.1.0

- One wallpaper across all displays, cut by their real size and place, on the new Wallpaper page or with `seam wallpaper <file>`
- The wallpaper can be matched by eye on the displays, by tenths of a millimetre
- Add-ons, a new page. They come with the program and do nothing until you install them
  - The wallpaper on every display while the computer is locked, `lockScreen.allDisplays` and `lockScreen.mainToo`
  - Sound returns to its display after sleep, in Windows and in SteelSeries Sonar, `sound.keep`
- New look: rounded window, glass switch and tabs, pages that slide, new backgrounds for light and dark
- A guide for AI assistants that set the program up, with a text to paste
- The window opens in the right size on the display with the cursor, it no longer hangs over the edge of a smaller one

## 1.0.4

- A display that woke up in a wrong resolution and recovered on its own also gets its place back

## 1.0.3

- A display that woke up in a wrong, small resolution returns to its own one. The graphics driver is restarted for that, `displays.restartDriver` turns it off
- `seam wake` and its shortcut repair such a display too
- When a display cannot be repaired, the history says so

## 1.0.2

- Lets go of the mouse when a borderless game holds it, whatever anti-cheat the game has
- Recognises BattlEye, Easy Anti-Cheat and EA AntiCheat under other names too
- Lets go of the mouse already when the launcher of a protected game starts
- Leaves displays and other windows alone while such a game is played
- `games.alsoAntiCheat` accepts names with `*`

## 1.0.1

- A large window stays on the display where you drop it, it no longer returns to the one it came from
- A window larger than the display shrinks to fit, so it no longer hangs over the neighbours
- Pressing Esc while dragging puts the window back where it was
- `seam displays` no longer repeats the brand

## 1.0.0

First version.

- The cursor and windows cross between different displays as if they were one desk
- Windows return to their places when a display comes back
- The start menu of Windows 10 keeps the right size after a display dropped out
- Displays that stay black after sleep are restarted
- Brightness of all displays in one place
- Lets go of the mouse while a game with a known anti-cheat runs
- `seam`, a command line for scripts and AI assistants
- English, Czech, German, Polish and Turkish

`ScreenSeam-setup.exe` installs the program, `ScreenSeam-portable-win-x64.zip` runs from any folder. Windows 10 version 2004 or newer, 64-bit. The files are not signed, so Windows may ask on the first start: choose **More info** and **Run anyway**.
