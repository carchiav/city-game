# City Game on a Mac: for Claude

You have the finished game, not the source. The source and its notes are at github.com/carchiav/city-game (`docs/CLAUDE.md` first). The game carries its own tests; you start them from the terminal. None of them touches the player's saves or settings: every test gets a folder of its own.

Rules: ask before you install or download anything. Do not change files in `~/Library/Application Support/City Game`, where the player's cities are. Do not start tests while the player plays. Say plainly what you could not check.

## Start

The game is not signed by Apple. The player opens it once themself: right-click the app, Open; or System Settings, Privacy & Security, Open Anyway. That is their decision, so leave it to them.

```sh
G="/path/to/City Game.app/Contents/MacOS/City Game"      # put the real path here
"$G" --headless -- --list 1                              # all tests with what they check
"$G" --headless -- --suite quick --out ~/citygame-test   # about 2 to 5 minutes, no window
```

- `--suite quick` no window. `multi` playing together, with three real games connected on this Mac. `windows` pictures, menus, clicks. `full` everything. Several at once: `--suite quick,multi`. Single ones by name: `--suite Together,Joins`.
- With `--headless` the tests that need a window are left out. Add `--windows 1` to run them too: `"$G" --headless -- --suite full --windows 1 --out ~/citygame-test`.
- `--jobs 3` how many at once (by itself a third of the processor's threads). `--slow 2` twice the time before a test counts as stuck.
- `Play` moves the mouse pointer itself: nobody should use the Mac meanwhile.

## What you get

In the `--out` folder: `status.json` while it runs, then `report.json` (for you), `report.md` (to read), `logs/` with everything each test said, `pictures/` and `menus/` to look at. Look at the pictures: a test does not notice an ugly screen. The program ends with 0 when nothing is wrong.

Results: `good`; `bad` (read its log, lines with BAD); `late` (stuck or too slow, try `--slow 3`); `known` (complains without a new fault, the note says why); `skipped`.

One test alone, with all it says: `"$G" --headless -- --test Together --city ~/citygame-test/town.city --part build`.

## Play it yourself

```sh
D=~/citygame-play; mkdir -p "$D"
"$G" -- --play "$D" > "$D/log.txt" 2>&1 &
step() { rm -f "$D"/seen*; printf '%s\n' "$@" > "$D/do.tmp"; mv "$D/do.tmp" "$D/do.txt"; until ls "$D"/seen*.txt >/dev/null 2>&1; do sleep 0.3; done; cat "$D"/seen*.txt; ls "$D"/seen*.jpg; }
step 'click 140 327'         # then look at the picture it names
```

Wait for `seen 1.jpg` before the first step. Pixels count in the picture. Steps: `click x y`, `rclick x y`, `double x y`, `move x y`, `drag x y x y`, `wheel x y n`, `key Name [ctrl|shift]`, `hold Name secs`, `type text`, `wait secs`, `quit`. In metres, through the same tools as the mouse: `look x z dist [pitch yaw]`, `road Kind x z x z [curve|free|grid|ring]`, `zone Zone x z x z`, `place Look x z`, `line Bus x z x z`, `raze x z`, `days n`, `map` (writes `map.txt`).

## Mac and Windows in one city

Both need the same version. The files and the network are the same on both systems; GitHub checks that for each release with the finished games, but only through files. A real connection between two computers has to be tried by you and the player:

1. The player opens a city on one computer: Menu, Play together, Open this city to others, and tells you the address shown there. The best city for this is a copy, not their favorite.
2. On the Mac: `"$G" -- --test JoinCheck --at 192.168.1.20 --secs 60 --out ~/citygame-join`. The player lets "Claude" in. It watches for a minute and says whether the cities stay the same, how fast it runs, and takes pictures.
3. Only if the player agrees, add `--build 1`: it builds one street and takes it back.
4. Without `--at` it only looks whether a city shows up in the network by itself.

macOS may ask whether the game (or the terminal) may find devices on the local network. The player has to allow that, or nothing is found and joining fails.

Then the other way round: `"$G" -- --test JoinCheck --host ~/citygame-test/town.city --secs 120 --out ~/citygame-host`. It prints the Mac's address, lets everybody in who asks, and says who came and what they built. The player joins from the other computer with that address.

If joining fails: same version? same network? port 27520 (TCP) blocked by a firewall?

## Known on the Mac

- Built and tested on a Mac at GitHub, without a player and with weak graphics. Speed, looks, trackpad and sound on a real Mac are unchecked: that is the most useful thing you can report.
- Cmd+Z and Cmd+S work, and Ctrl too. PgUp and PgDn are Fn+Up and Fn+Down. Two fingers zoom, a two-finger click and drag turns the view.

## Reporting

Write down: Mac and macOS version, the result line, each `bad` with the lines from its log, what you saw in the pictures, and what you did not check. The player passes it on, or, if they ask you to, put it at github.com/carchiav/city-game/issues without anything personal.