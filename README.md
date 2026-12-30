# City Game

A 3D city builder for Windows, Mac and Linux, alone or with up to two friends in one city. You zone land, build roads and run transit; demand, traffic and money come from equations. The cars and people on screen illustrate the results.

**Version 6** adds rooms on a server (play with friends anywhere, nobody opens a port at home), updates from inside the game, chat, and a version for Linux. **6.1** has a How to play that looks at your city, a password for the room server, and updates straight from the releases here. **6.1.1** lets you watch along with a friend, says clearly who has to update when versions differ, and shows builders' one-time fees in the balance. **6.1.2** lets more than three play in one city (the room server sets the number, up to eight), scrolls the chat, and gives players who come back their color. **6.1.3** makes the traffic on the map and in the streets agree, lets cars out of full merge lanes, and gives busy roads better green waves. **7** has unique buildings, exact building types and rush-hour lanes. **7.1** brings the real San Diego (as land to build on, and as a finished city of its own on the release), its landmarks, a tutorial, side goals, city centers of any shape, and very big cities that run smoothly. **7.2** makes cars turn into lots from the right lane, and intersections share out their lanes better. **8** has one Draw tool for every road, freeways of up to six lanes that part and join lane by lane, transit lines drawn from stop to stop, earthquakes and wildfires, and many more places in San Diego. **6.0.1** halves the wait when joining a big city and shows what the other players have selected. The [releases](https://github.com/carchiav/city-game/releases) hold one zip for each system with the player instructions, and Harbor Mesa as a city to try things in. Older saves still open. Everybody in a shared city needs the same version.

| System | Start |
|---|---|
| Windows | `CityGame.exe` |
| Mac (Apple and Intel) | right-click City Game, Open; it is not signed by Apple |
| Linux (64 bits, Vulkan) | `CityGame.x86_64` |
## Setup

You need:

- Godot 4.8 **.NET** edition (the standard edition cannot run C#)
- .NET 10 SDK
- For exporting: the Godot 4.8 .NET export templates. GitHub builds the Mac and Linux games (`.github/workflows/mac.yml`)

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
- Tests that take `--city <file>` need a saved city. Saves are not in this repository; Harbor Mesa is on the release.
- The finished game carries most tests too: `CityGame.exe --headless -- --suite quick --out <folder>`. They never touch the player's folder.

Good first checks: `SimTest` (six years of growth), `HoodTest` (neighborhoods), `LineTest` (transit), `Joins` (road connections), `Street` (cars up close), `Together` (three players in one city), `RoomTest` (rooms and updates). Some tests have known complaints; the full list of tests and complaints is in `docs/CLAUDE.md`.

## Layout

| Folder | Contents |
|---|---|
| `src/` | Game code: `Core` is the simulation, `Life` the cars and people, `Multi` playing together |
| `server/` | The room server, a small program of its own |
| `tests/` | Test scenes |
| `assets/`, `shaders/` | Textures and shaders |
| `docs/` | Copies of the project notes |

## Notes

- [How the game is built](docs/CLAUDE.md)
- [The room server: setting it up](server/README.md)
- [Player guide](<docs/Player guide.txt>)
- [For Claude on a Mac](<docs/CLAUDE ON MAC.md>)
- [Open requests and known faults](<docs/OPEN REQUESTS.md>)
- [History](docs/HISTORY.md)

Keep saves, logs, caches and exported games out of commits.
