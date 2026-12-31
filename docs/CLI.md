# seam, the command line

`seam.exe` talks to the ScreenSeam that is running in your Windows session. A change works at once and is saved, exactly as if you made it in the window. If ScreenSeam is not running, use `seam start`.

`<display>` is a part of the name of a display, its number from `seam displays`, or `main`. Numbers accept a point or a comma. Positions and sizes are millimetres on your desk.

```powershell
seam displays
seam move Dell 0 4 --by
seam brightness all 60
seam rule-add photoshop noWindows
```

## For scripts and AI assistants

1. `seam commands --json` lists every command and setting with its allowed values.
2. `seam status --json` and `seam displays --json` say how things are now. `reason` in the status says why the program is or is not working at this moment.
3. Save a copy with `seam export <file>` before a change. `seam import <file>` brings it back.
4. Change one thing, then read it back.
5. Exit code 4 means that only the user may change it. Ask them and do not look for another way.

With `--json` the output is always one object:

```json
{ "ok": true, "data": { } }
{ "ok": false, "error": "There is no setting 'x'. Run 'seam get' for the list.", "code": 2 }
```

| Exit code | Meaning |
|---|---|
| 0 | Done |
| 1 | It failed, the message says why |
| 2 | Wrong command, setting or value |
| 3 | ScreenSeam is not running |
| 4 | Only the user can change this, in the window |

## Commands

| Command | What it does |
|---|---|
| `seam status` | What the program is doing right now and why. |
| `seam displays` | Displays with their place and size in millimetres, brand, refresh rate, and any that are connected but black. |
| `seam get [setting]` | One setting, or all of them with their meaning and allowed values. |
| `seam set <setting> <value>` | Change a setting. It works at once and is saved. |
| `seam on` | Turn the program on. |
| `seam off` | Turn the program off. Windows moves the cursor its own way. |
| `seam move <display> <x> <y>` | Place a display at a position in millimetres. With --by, move it by that much. |
| `seam size <display> <width> <height>` | Set the size of the picture in millimetres. 'size <display> auto' uses what the display reports. |
| `seam edge <display> <left\|top\|right\|bottom> <mm\|default>` | Give one edge its own resistance. |
| `seam replan` | Forget the placement and take it from Windows again. |
| `seam brightness [display\|all] [0-100]` | Read or set the brightness of displays that support it. |
| `seam wake` | Restart displays that are connected but stayed black. The picture goes dark for a few seconds. |
| `seam wallpaper [file\|off]` | One picture across all displays, cut by their real size and place. 'off' brings back the previous wallpaper. |
| `seam identify` | Show the name of each display on it for a moment. |
| `seam send <display\|next>` | Move the active window to a display and keep its real size. |
| `seam find` | Bring the cursor to the middle of the main display. |
| `seam rules` | Rules for individual programs. |
| `seam rule-add <program> <correct\|ignore\|noWindows>` | Add or change the rule for a program. A trailing * matches the beginning of the name. |
| `seam rule-remove <program>` | Remove the rule for a program. |
| `seam history [count]` | What happened lately: displays that left, woke up or came back, games, repairs. |
| `seam log [lines]` | The latest log lines, 40 by default. |
| `seam reload` | Read the displays again and reconnect to the mouse. |
| `seam watch` | Keep reporting what the program does, one JSON object per line. |
| `seam export <file>` | Save all settings to a file. |
| `seam import <file>` | Load settings from a file. Values only the user may change stay as they are. |
| `seam show` | Open the ScreenSeam window. |
| `seam start` | Start ScreenSeam in the background. |
| `seam quit` | Stop ScreenSeam. |
| `seam commands` | This list. With --json it also has every setting, for programs. |

## Settings

| Setting | Values | Meaning |
|---|---|---|
| `enabled` | `on`, `off` | The master switch. Off leaves the cursor and windows to Windows. |
| `cursor.align` | `on`, `off` | Cross to the next display at the same height on the desk. |
| `cursor.corners` | `on`, `off` | Let the cursor through where the neighbour is a little shorter or shifted, up to 6 cm. |
| `cursor.evenSpeed` | `on`, `off` | The same hand movement covers the same distance on every display. |
| `cursor.wrap` | `none`, `horizontal`, `vertical`, `both` | Going past the outer edge continues at the opposite one. |
| `edge.resistance` | 0 to 100 | How many millimetres the cursor has to push into an edge before it crosses. |
| `edge.fastPassesEasier` | `on`, `off` | Fast movements meet less resistance. |
| `edge.fastFrom` | 50 to 5000 | Speed in mm per second at which the resistance disappears. |
| `windows.seamless` | `on`, `off` | While a window is dragged across displays, show each part in the right size. |
| `windows.settle` | `on`, `off` | A window stays on the display where it is dropped, and shrinks when it does not fit there. |
| `windows.size` | `windows`, `real` | Size on another display: chosen by Windows, or the same real size in centimetres. |
| `windows.skipOld` | `on`, `off` | Do not resize old programs that Windows stretches as a picture. |
| `windows.restore` | `on`, `off` | Put windows back when a display that had gone returns. |
| `displays.wake` | `on`, `off` | Bring back a display that stays black after sleep. |
| `displays.restartDriver` | `on`, `off` | Restart the graphics driver when a display is lit but does not say what it is. |
| `displays.linkBrightness` | `on`, `off` | Change the brightness of all displays together. |
| `games.pauseForAntiCheat` | `on`, `off` | Let go of the mouse completely while an anti-cheat runs. **Only the user can change it.** |
| `games.pauseForFullScreen` | `on`, `off` | Let go of the mouse while a game owns the whole screen. |
| `games.workInBorderless` | `on`, `off` | Keep crossing straight over borderless full screen windows. |
| `lockScreen.allDisplays` | `on`, `off` | While the computer is locked, show the wallpaper on the other displays too. Windows asks for permission once. Needs an installation for everyone. |
| `lockScreen.mainToo` | `on`, `off` | Use the matching part of the wallpaper as the lock screen picture of the main display. |
| `sound.keep` | `on`, `off` | When a display wakes up and Windows or SteelSeries Sonar moved its sound to another display, bring it back. |
| `games.alsoAntiCheat` | names separated by commas | More programs that count as an anti-cheat, separated by commas. **Only the user can change it.** |
| `keys.toggle` | such as `Ctrl+Alt+M`, or `off` | Shortcut that turns the program on and off. |
| `keys.findCursor` | such as `Ctrl+Alt+M`, or `off` | Shortcut that brings the cursor to the middle of the main display. |
| `keys.nextDisplay` | such as `Ctrl+Alt+M`, or `off` | Shortcut that sends the active window to the next display. |
| `keys.wake` | such as `Ctrl+Alt+M`, or `off` | Shortcut that wakes a display that stayed black. |
| `app.startWithWindows` | `on`, `off` | Start after signing in. **Only the user can change it.** |
| `app.asAdministrator` | `on`, `off` | Start with administrator rights, needed to work over programs that have them. **Only the user can change it.** |
| `app.trayIcon` | `on`, `off` | Icon next to the clock. |
| `app.language` | `auto`, `en`, `cs`, `de`, `pl`, `tr` | Language of the window. |
| `app.look` | `auto`, `light`, `dark` | Light or dark window, or whatever Windows uses. |
| `app.patience` | `on`, `off` | Let Windows wait up to a second for the program on a busy computer. Takes effect after signing in again. |
| `app.detailedLog` | `on`, `off` | Write more into the log. |
