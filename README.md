# City Game

A single-player 3D city builder for Windows. You zone land, build roads and run transit; demand, traffic and money come from equations. The cars and people on screen illustrate the results.

**4.6** improves freeway queues, traffic loading during fast camera moves, lane markings and map coverage at intersections. Use the junction tool to edit freeway paths. The [Windows download](https://github.com/carchiav/city-game/releases/tag/v4.6) includes the executable and player instructions. Extract both files and open `CityGame.exe`. Existing 4.5 saves remain compatible.

## Setup

You need:

- Godot 4.8 **.NET** edition (the standard edition cannot run C#)
- .NET 10 SDK
- For exporting: the Godot 4.8 .NET export templates

From the repository root, with `godot` standing for your Godot console executable:

```powershell
dotnet build CityGame.sln
godot --headless --path . --import
godot --path .
```

The first import takes a while. You can also open `project.godot` in the editor and press Play. If your Godot installation is outside the portable workspace, set `godot-local` in `nuget.config` to its `GodotSharp/Tools/nupkgs` folder.

## Testing

Each test is a scene in `tests/`. Arguments for the test go after `--`.

```powershell
# Without a window
godot --headless --path . res://tests/SimTest.tscn

# With a window: needs a graphics card
godot --path . res://tests/Street.tscn -- --only roundabout --why 1
```

- **Read the log.** `BAD` or `PROBLEMS` means a failed check, even when the exit code is 0.
- **Protect your saves.** Run directly like this, a test uses the game's normal user folder, `%APPDATA%\City Game`. Back up your saves first. The maintainer's helper scripts give each run its own folder; they are not in this repository.
- `Street` and `LabelTest` need a window. Measure speed with only one game running.
- Tests that take `--city <file>` need a saved city. Saves are not in this repository.

Good first checks: `SimTest` (six years of growth), `HoodTest` (neighborhoods), `LineTest` (transit), `Joins` (road connections), `Street` (cars up close). Some tests have known complaints; the full list of tests and complaints is in `docs/CLAUDE.md`.

## Layout

| Folder | Contents |
|---|---|
| `src/` | Game code: `Core` is the simulation, `Life` the cars and people |
| `tests/` | Test scenes |
| `assets/`, `shaders/` | Textures and shaders |
| `docs/` | Copies of the project notes |

## Notes

- [How the game is built](docs/CLAUDE.md)
- [Open requests and known faults](<docs/OPEN REQUESTS.md>)
- [History](docs/HISTORY.md)

Keep saves, logs, caches and exported games out of commits.
