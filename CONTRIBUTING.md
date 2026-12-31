# Working on ScreenSeam

Windows 10 and 11, .NET 8, no packages outside the tests except `System.Drawing.Common`. How the parts fit together and why some of them look the way they do: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Commands

| What | How |
|---|---|
| All tests, a few seconds | `dotnet test tests/ScreenSeam.Tests -c Release` |
| Portable folder and zip in `artifacts\` | `./build/publish.ps1` |
| Installer, needs Inno Setup 6 | `ISCC.exe build/installer/ScreenSeam.iss` |
| Install, start, remove and look for leftovers | `./build/check_installer.ps1 artifacts/ScreenSeam-setup.exe` |
| Pictures in `docs/pictures` | open `docs/pictures/source/pictures.html#1` to `#9` at 1600 x 1000, `#share` at 1280 x 640 |
| `docs/CLI.md` after a change of commands or settings, ScreenSeam has to be running | `python build/cli_docs.py <seam.exe>` |
| The shader after a change of `glass.hlsl` | `python build/compile_shader.py` |

Set `SCREENSEAM_FOLDER` to an empty folder to try a build without touching the settings of the installed one. A tag like `v1.2.0` makes a release with both downloads.

## Rules

- Do not copy code from other cursor tools, their licences and this one would mix.
- What can be decided without Windows belongs to `ScreenSeam.Core`, with a test.
- `ScreenSeam.exe` stays without WPF. It runs all the time and has to stay small.
- Every setting is in `SettingList` and every command in `CommandList`. The window, the command line and the docs follow them.
- Names say what happens: a verb and an object for a function. Reasons go to `docs/ARCHITECTURE.md`, not into the code.
- Texts go to all five files in `assets/words`. Tests fail when one is missing or unused.
- Settings that add rights or switch off the pause for anti-cheats keep `OnlyPerson`. Scripts and assistants must not change them.
- Settings and logs can hold serial numbers of displays, they are part of the display key. Keep them out of the repository and out of issues.
- One accent colour, one shadow for floating things only, no decoration. Colours and sizes come from `src/ScreenSeam.Window/Theme`.
