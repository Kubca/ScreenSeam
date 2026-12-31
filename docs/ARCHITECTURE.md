# How it is put together

| Project | What it is |
|---|---|
| `ScreenSeam.Core` | Everything that can be decided without Windows: the desk in millimetres, the path of the cursor, settings, brands, texts. Fully covered by tests. |
| `ScreenSeam` | Runs all the time. Listens to the mouse, carries windows, watches displays, shows the icon and panel by the clock. Plain Win32, no window framework, so it stays small. |
| `ScreenSeam.Window` | The window. Starts when it is opened and ends when it is closed. |
| `ScreenSeam.Cli` | `seam.exe`. |
| `ScreenSeam.Lock` | Add-on. Shows the wallpaper on the other displays while the computer is locked. |
| `ScreenSeam.Sound` | Add-on. Returns sound to the display it was moved from. |

The window and the command line talk to `ScreenSeam` over a named pipe that only the signed-in user can open. One request and one answer, each a line of JSON; `watch` keeps sending.

## The cursor

`DeskMap` places every display on a plane in millimetres. `CursorPilot` gets each movement before Windows applies it, follows the straight line from the old point to the new one, finds the edge it crosses and the display behind it, and answers with the pixel where the cursor belongs. It decides in microseconds and keeps no history except how far the user has pushed against an edge and the unused rest of a pixel, so crossing back and forth never shifts the cursor. It runs inside the mouse hook: no allocation, no locks, no calls to Windows.

A low-level mouse hook sees where a movement would end even beyond the edge of the desktop. That is enough for all of the above, so there is no driver and no injected code.

- Windows cuts off a hook that answers too slowly and tells nobody. `MouseHook` has a thread of its own that does nothing else and never waits. `Engine` connects it again when the cursor moves and nothing arrives.
- Pen and touch report themselves as a mouse with a signature and are left alone. So is a cursor held by a game.
- Some games have an anti-cheat without a program of its own. When a borderless window keeps the cursor inside, there is nothing to steer, so the hook is removed altogether.
- Listing all programs takes about ten milliseconds, so it happens every three seconds and after another program comes to the front.
- A fast movement can run across a whole narrow display, so it is followed edge by edge.
- Windows hides mouse events from ordinary programs while a program with administrator rights is in front.

## Windows

When a dragged window touches a second display with another scale, `WindowDragger` makes the real window invisible and puts one plain window on each display with a live picture of it (a DWM thumbnail) in the right size. `WindowCloak` marks every window it hides, so the next start can reveal it if this one died.

- The picture has to be on the screen before the window goes, otherwise it blinks.
- While the window is invisible its size is frozen, because Windows changes the size and the scale one after the other.
- A preview is one row shorter than its display, otherwise the taskbar takes it for a full screen program.
- Windows gives a window to the display that holds most of it, so a large one would go back where it came from. Here the cursor decides.
- Nothing is hidden or moved until the window has really moved, otherwise a double click on the title bar would be lost.
- Programs answer a change of scale by picking a size of their own, so the final place is checked and set again until it holds.
- `WindowCloak` asks the shell to hide the window, the public call only accepts windows of the calling process. The shell interfaces are not documented. The numbers in it hold for Windows 10 22H2 and Windows 11 24H2. When they do not fit, the window simply stays visible.

`WindowRestorer` remembers where windows were while all displays were present and puts them back after a missing one returns. A position only counts once the displays have not changed for a few seconds after it was read, so the pile Windows makes on the remaining display is never remembered. Windows are restored from the back, so they end up in the order they had.

Windows 10 has one start menu and one search window for all displays. After a display drops out they can keep the scale of another one, so they open tiny or huge. While such a window is closed, `FlyoutScaler` moves it to another display and back, which makes Windows read the scale again.

## A display that stays black

Some displays need so long to wake up that Windows reads an empty identity and leaves them out. `DisplayWaker` finds outputs that have a display but no picture, lights them in a basic mode so that Windows reads them again, and restores the saved arrangement.

Now and then a display gets a picture but its identity stays empty, so Windows treats it as an unknown one with a small resolution. Turning the output off and on does not help, restarting the graphics driver does. `WakeWatch` asks for it once in ten minutes at most, never during a game and never on the lock screen, where the shortcut of Windows would not arrive.

Only displays that worked before count, so an output that was turned off on purpose is left alone. Nothing happens while nobody uses the computer, because lighting a display up would keep it from sleeping. `PathTable` handles the records of Windows as raw bytes, most of them have to go back exactly as they came.

## Wallpaper

`PicturePlan` lays the picture over the desk in millimetres, so what lies between two displays stays hidden there, as behind the bars of a window. `PictureCutter` makes one picture for each display in its own pixels. A line that continues in the picture then continues on the desk, whatever the density of the displays.

- The frames of displays are not in any data. `LinesWindow` shows the picture on all of them and the user shifts it until it meets. That is the same arrangement the cursor uses.
- `ScreenSeam` only remembers the path and starts `ScreenSeamWindow.exe --wallpaper` after the displays or their places change. The file is opened there, with the rights of the user.
- When none of the displays shows a picture from here any more, the user has chosen another wallpaper in Windows. It is left alone and the picture is forgotten.

## The lock screen

Programs of the user cannot show anything on the lock screen, it is a separate desktop that belongs to Windows. So the add-on is a scheduled task of the system that Windows starts when the user locks the computer.

- The task starts `ScreenSeamLock.exe` with the user it was made for. It checks that this user really is the one at the locked computer, and starts itself again on the desktop of the lock screen with most rights taken away.
- The picture is prepared beforehand by `ScreenSeamWindow.exe --lock-screen` with the rights of the user, one block of pixels in the size of each display. The system part does not decode pictures. It checks the sizes, opens the file as the user and hands over the open file.
- Its windows cover every display but the main one, never take the keyboard and never react to the mouse. The main display with the password stays with Windows. The program ends on unlocking.
- It can only be installed from Program Files. A task of the system must not start a file that any program can replace.
- Windows darkens its picture on the lock screen. When the main display shows its part of the wallpaper, the others are darkened by the same fifth, so the brightness matches.
- Removing the add-on or the program removes the task, the pictures and returns the earlier lock screen picture.

## Sound

`ScreenSeamSound.exe` runs only when the add-on is installed. `SoundKeeper` decides, `WindowsMixer` and `SonarMixer` read and set.

- A change to another display while displays are leaving or coming back, and for 25 seconds after, is the work of Windows, not of the user. The sound returns once its display is there again. A later change, or one to headphones or speakers, is taken as a choice of the user.
- SteelSeries Sonar has outputs of its own for each channel. It is reached over its local address, connections elsewhere are refused.
- Setting the default output uses an interface of Windows that is not documented. Where it is missing, nothing changes.

## The look of the window

- Rounded corners on Windows 10 come from a window without a frame whose background DWM treats as transparent. `AllowsTransparency` would do the same, but it draws the window on the processor and animations stutter. Windows 11 rounds windows itself.
- WPF draws the exact colour `#0D0B0C` as black. A dark picture with that shade gets black specks, so the dark background keeps blue at or below green.
- Pages slide in the direction of the tab. Only position and opacity move, so the graphics card does it alone.

## The icon by the clock

Windows keeps the icon of a program that was killed until the cursor passes over it. `TrayHost` writes down its window, and the next start removes the icon of a window that no longer exists.

## Rights

- Settings that give the program more rights, or that turn off the pause for anti-cheats, are only accepted from the ScreenSeam window. The other end of the pipe is identified by the path of its program.
- An order never names a file to read or write. `seam export` and `seam import` read and write files themselves, with the rights of whoever runs them.
- "Run as administrator" is a scheduled task. Windows asks once, when it is created. Use it with a copy in Program Files: a task with these rights should not start a file that any program can replace.

## Texts

`assets/words/<language>.json`. Tests check that all languages have the same texts and that no text is missing or left over.

## Logos

`assets/brands/brands.json` connects the maker code of a display (and parts of its model name) with a brand. To add a logo, add `<key>.svg` with plain `<path>` elements, fill in `logo`, and note the source in `SOURCES.md`.

The three letters of a maker come from the display itself. Some displays repeat the maker in front of the model, for example `DELL AW3423DW`, and a model line without a logo of its own carries the one of its maker.

## Trying a build beside the installed one

Set `SCREENSEAM_FOLDER` to an empty folder. Settings, history and logs then live there. Only one copy can run at a time.
