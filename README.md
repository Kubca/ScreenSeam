# ScreenSeam

**You bought good displays. Windows still acts as if they had never met.**

The cursor jumps when it crosses. Windows blow up or shrink on the edge. One display sleeps in and everything piles up on another one. The wallpaper does not line up. Lock the computer and half of the desk goes black. It has been like this for years, so ScreenSeam fixes it instead of waiting.

![Three different displays with one picture and one window running across them](docs/pictures/one-desk.webp)

Free, open source, for Windows 10 and 11. No account, no ads, nothing sent anywhere. And if you cannot be bothered to set it up, [your AI agent can do it](#let-your-ai-agent-set-it-up).

**[Download ScreenSeam](../../releases/latest)**

## What drives you mad, and what it does about it

| Windows | ScreenSeam |
|---|---|
| The cursor jumps up or down between a 4K and a Full HD display | It crosses at the height of your hand |
| The cursor gets stuck in a corner where the next display is shorter | It slips around |
| A dragged window is huge on one display and tiny on the other | One size on both, all the way across |
| A big window hangs over the edge or jumps back after you drop it | It stays where you dropped it and shrinks to fit |
| Displays wake up and all windows are in one pile | Every window goes back to its place |
| A display stays black after sleep, or comes back in 1024 x 768 | It is restarted within seconds |
| One wallpaper over different displays never lines up | It is cut by their real size, so the lines meet |
| The lock screen leaves the other displays black | Your wallpaper is on all of them |
| Sound moves to another display after sleep | It comes back |

## Why Windows gets it wrong

Windows knows displays only as rectangles of pixels. Put a 32-inch 4K display next to a 24-inch Full HD one: on the desk it is about a third taller, but it has twice as many rows. Everything that crosses between them is calculated in pixels, so nothing fits.

ScreenSeam knows how large each display is and where it stands. It works in millimetres and only turns them back into pixels at the end.

### The cursor jumps between monitors

![The cursor crosses at the height of the hand, Windows alone would put it 11 cm off](docs/pictures/cursor.webp)

- Crosses to the next display at the same height on the desk, along the line your hand made.
- Slips around corners where the next display is a little shorter.
- Optional: the same speed everywhere, going around the outer edges, resistance at all edges or just one.

### Windows change size between 4K and 1080p

![A window has the same size on both sides of the edge](docs/pictures/window.webp)

- A window dragged across the edge has one size on both displays while you drag it.
- It stays on the display where you drop it, and shrinks when it would not fit there.
- Keeps equally readable text, or the same real size in centimetres.
- Windows return to their places when a display falls asleep and comes back.
- The start menu of Windows 10 does not stay tiny or huge after a display dropped out.

![A window too large for the smaller display shrinks to its size](docs/pictures/drop.webp)

### One wallpaper across different monitors

![One picture runs over three different displays, Windows alone repeats it on each](docs/pictures/wallpaper.webp)

- One picture across all displays, cut by their real size and place.
- Match it by eye on the displays themselves, by tenths of a millimetre.
- It is cut again when the displays change. Another wallpaper chosen in Windows is left alone.

### A monitor stays black after sleep

- A display that woke up too slowly is restarted within seconds, also when it woke up in a wrong, small resolution.
- Tells you when a display runs below the refresh rate or resolution it can do.
- Keeps a history: which display left, when it came back and what was repaired.
- Brightness of the displays themselves, one by one or together.

![The ScreenSeam window with three displays drawn to scale](docs/pictures/app.webp)

## Let your AI agent set it up

![A request in plain words and the commands an assistant runs](docs/pictures/script.webp)

Everything the window can do, the `seam` command can do too, with JSON for programs. Claude Code, Codex, Cursor, Copilot or anything else that can run a command on your computer can install ScreenSeam, arrange the displays, set the wallpaper and check the result. Paste this:

```text
Set up ScreenSeam on this computer for me: https://github.com/Kubca/ScreenSeam

1. If it is missing, download ScreenSeam-setup.exe from the latest release and run it
   with /VERYSILENT /ALLUSERS. seam.exe is then in C:\Program Files\ScreenSeam.
2. Run "seam start", then "seam commands --json" to see what it can do
   and "seam displays --json" to see what I have.
3. Save the current state with "seam export before.json".
4. Ask me how the displays stand: which is where, and by how many centimetres
   one is higher or lower than the main one. You cannot see my desk.
   Place them with "seam move".
5. Ask me which picture I want over all displays, and whether I want
   the add-ons lockScreen.allDisplays and sound.keep.
6. Read everything back and tell me what you changed.

Exit code 4 means only I may change that. Tell me where to click, do not go around it.
```

There are things an assistant cannot do for you, on purpose: starting with Windows, administrator rights and the pause for anti-cheats are changed only by a person in the window. Windows itself asks before an installation for everyone and before the lock screen add-on. All commands and settings: [docs/CLI.md](docs/CLI.md).

## Add-ons

![The page with add-ons, each with one button to install it](docs/pictures/extras.webp)

They come with the program and do nothing until you press **Install**. Nothing is downloaded, and turning one off removes what it added to Windows.

**Wallpaper on every display when locked.** Windows shows a picture on the main display and leaves the others black. This fills them in. It starts when the computer is locked, ends when you unlock it and never touches the display with your password. It needs ScreenSeam installed for everyone on the computer.

![Three locked displays with one picture, Windows alone leaves two of them black](docs/pictures/lock.webp)

**Sound stays on its display.** When displays fall asleep, Windows and SteelSeries Sonar like to move the sound to another one. This brings it back once the display is awake. Headphones and speakers you choose yourself are left alone.

## Games

- Lets go of the mouse completely while a game with a known anti-cheat runs, already when its launcher starts. Only you can change this, scripts cannot.
- Steps aside for full-screen games and for borderless ones that hold the mouse. Over other borderless windows it keeps working.
- Has rules for single programs.

Nobody can promise how an anti-cheat will judge a program that listens to the mouse. That is why ScreenSeam lets go of it.

## Download

From the [latest release](../../releases/latest):

- `ScreenSeam-setup.exe` installs it, for you or for everyone on the computer
- `ScreenSeam-portable-win-x64.zip` runs from any folder

Nothing else is needed, .NET is inside. The files are not signed, so Windows may show **Windows protected your PC** on the first start. Choose **More info** and **Run anyway**, or build it yourself.

Requires Windows 10 version 2004 or newer, 64-bit. English, Czech, German, Polish and Turkish. Light and dark.

## Start

1. Run ScreenSeam.
2. Arrange the displays the way they stand on your desk. Sizes come from the displays themselves, 264 brands are recognised.
3. For the last millimetre choose **Fine-tune with lines** and pull the displays until the lines meet, or do the same with your wallpaper.

It does not start with Windows until you turn that on. **Run as administrator** is only needed to work over programs that run as administrator, such as Task Manager. Install it for everyone before you turn it on.

## Questions

**Does Windows 11 fix this on its own?** Partly. It can remember windows of a display that was disconnected and it eases the cursor over some edges. It still knows nothing about the real size of displays, so the jump, the changing window and the wallpaper stay.

**Is it a driver? Does it inject anything?** No. It is an ordinary program that listens to the mouse. How it works is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

**How much does it eat?** The part that runs all the time takes under 20 MB of its own memory, with no window loaded.

**Does it send anything?** No. The only connection it can make is to SteelSeries Sonar on the same computer, and only with the sound add-on installed.

**Can I use it together with another program that moves the cursor?** They get in each other's way. ScreenSeam names the other one, so you can keep just one.

## Good to know

- Windows draws a window at one scale at a time. While you drag it, ScreenSeam shows a live picture on both displays; once dropped, a window has to belong to one of them.
- The picture during a drag relies on parts of Windows that are not documented. Where they are missing, dragging works the way Windows does it.
- If the program is killed in the middle of a drag, the dragged window stays invisible until ScreenSeam starts again.
- Used every day on Windows 10 22H2 with displays of different sizes, resolutions and scales. On Windows 11 it was tried in a virtual machine.

## Build

```powershell
./build/publish.ps1
```

Needs the .NET 8 SDK. See [CONTRIBUTING.md](CONTRIBUTING.md) and [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Licence

Made by Kubca, because nobody else was going to. MIT, see [LICENSE](LICENSE). Logos belong to their owners and only show which display is which, see [assets/brands/SOURCES.md](assets/brands/SOURCES.md).
