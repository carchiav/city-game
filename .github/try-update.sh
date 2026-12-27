#!/bin/bash
# Tries a whole update as a player has it: a game that calls itself 5.9 finds the new one on a room server, fetches it, puts it in its own place and starts it.
# Signs with a key made here for this once, which only that older game and that server believe. Changes the source: run it only on a computer of GitHub's.
#   try-update.sh City-Game-6.0-Linux.zip
set -e
zip="$PWD/$1"; [ "$(uname)" = Darwin ] && sys=Mac || sys=Linux; new=$(sed -n 's/^config\/version="0\.\([0-9.]*\)".*$/\1/p' project.godot); t=$(mktemp -d); mkdir -p "$t/files" "$t/old" "$t/play"; port=27541
openssl ecparam -name prime256v1 -genkey -noout -out "$t/key.pem"; pub=$(openssl ec -in "$t/key.pem" -pubout -outform DER 2>/dev/null | base64 | tr -d '\n')
file="City-Game-$new-$sys.zip"; cp "$zip" "$t/files/$file"; sha=$(openssl dgst -sha256 -r "$zip" | cut -d' ' -f1); size=$(wc -c < "$zip" | tr -d ' ')
printf 'CityGame update 1\nversion %s\n%s %s %s %s\n' "$new" "$sys" "$file" "$size" "$sha" > "$t/text"; openssl dgst -sha256 -sign "$t/key.pem" -out "$t/der" "$t/text"
cat > "$t/raw.py" <<'END'
import sys, base64
d = open(sys.argv[1], "rb").read(); n = d[3]
r = int.from_bytes(d[4:4 + n], "big"); s = int.from_bytes(d[6 + n:], "big")
print(base64.b64encode(r.to_bytes(32, "big") + s.to_bytes(32, "big")).decode())
END
{ cat "$t/text"; echo "signature $(python3 "$t/raw.py" "$t/der")"; } > "$t/files/update.txt"

echo "== the older game"
PUB="$pub" perl -pi -e 's/(public static string Key = ")[^"]*/$1.$ENV{PUB}/e' src/Multi/UpdateNote.cs; perl -pi -e 's/^config\/version=.*/config\/version="0.5.9"/' project.godot
if [ $sys = Mac ]; then exe="$t/old/City Game.app"; bin="$exe/Contents/MacOS/City Game"; preset=macOS; else exe="$t/old/CityGame.x86_64"; bin="$exe"; preset=Linux; fi
dotnet build CityGame.csproj -c Debug -v q 2>&1 | tail -3; "$GD" --headless --path . --export-release $preset "$exe" 2>&1 | tail -3
if [ $sys = Mac ]; then codesign --force --deep --sign - --entitlements /tmp/e.plist "$exe"; fi
[ -e "$bin" ] || { echo "BAD  no older game to try it with"; exit 1; }
says() { rm -rf "$t/rep"; "$bin" --headless -- --suite ToolTest --out "$t/rep" > /dev/null 2>&1 || true; head -1 "$t/rep/report.md"; }
echo "before: $(says)"

echo "== the server"
[ $sys = Mac ] && rid=osx-arm64 || rid=linux-x64; cp nuget.config server/; dotnet publish server/CityRooms.csproj -c Release -r $rid -v q -o "$t/server" 2>&1 | tail -3
"$t/server/CityRooms" --home --port $port --files "$t/files" --check "$pub" > "$t/server.txt" 2>&1 & srv=$!
for i in $(seq 30); do grep -q offering "$t/server.txt" 2>/dev/null && break; sleep 2; done; cat "$t/server.txt"

echo "== the update"
"$bin" --headless -- --play "$t/play" --name Updater --rooms 127.0.0.1:$port > "$t/game.txt" 2>&1 & game=$!
for i in $(seq 120); do [ -f "$t/play/seen 1.txt" ] && break; sleep 1; done
echo update > "$t/play/do.tmp"; mv "$t/play/do.tmp" "$t/play/do.txt"
for i in $(seq 240); do kill -0 $game 2>/dev/null || break; sleep 1; done; cat "$t/play/seen 2.txt" 2>/dev/null || true; tail -3 "$t/game.txt"
for i in $(seq 40); do [ -e "$exe.old" ] && break; sleep 1; done; sleep 3
for i in $(seq 150); do [ -e "$exe.old" ] || break; sleep 1; done # the new game takes the old one away once its title screen is there
bad=0; if [ -e "$exe.old" ]; then echo "BAD  the new game has not reached its title screen"; bad=1; fi
pgrep -fl "$t/old" || { echo "BAD  the new game does not run"; bad=1; }; pkill -f "$t/old" || true; sleep 2
got="$(says)"; echo "after: $got"; case "$got" in *"0.$new"*) ;; *) echo "BAD  it is not version $new"; bad=1 ;; esac
kill $srv 2>/dev/null || true; [ $bad = 0 ] && echo "UPDATE GOOD"; exit $bad
