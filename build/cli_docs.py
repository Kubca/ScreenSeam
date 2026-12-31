import json, pathlib, subprocess, sys

root = pathlib.Path(__file__).resolve().parent.parent
answer = subprocess.run([sys.argv[1], "commands", "--json"], capture_output=True, encoding="utf-8", check=True)
book = json.loads(answer.stdout)["data"]


def cell(text):
    return str(text).replace("|", "\\|")


def allowed(setting):
    if setting.get("choices"):
        return ", ".join(f"`{c}`" for c in setting["choices"])
    if setting["kind"] == "number":
        return f"{setting['min']:g} to {setting['max']:g}"
    return {"switch": "`on`, `off`", "shortcut": "such as `Ctrl+Alt+M`, or `off`", "list": "names separated by commas"}.get(setting["kind"], "")


commands = "\n".join(f"| `{cell(c['usage'])}` | {cell(c['meaning'])} |" for c in book["commands"])
settings = "\n".join(
    f"| `{s['key']}` | {allowed(s)} | {cell(s['meaning'])}{' **Only the user can change it.**' if s.get('onlyPerson') else ''} |"
    for s in book["settings"])

(root / "docs" / "CLI.md").write_text(f"""# seam, the command line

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
{{ "ok": true, "data": {{ }} }}
{{ "ok": false, "error": "There is no setting 'x'. Run 'seam get' for the list.", "code": 2 }}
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
{commands}

## Settings

| Setting | Values | Meaning |
|---|---|---|
{settings}
""", encoding="utf-8", newline="\n")
