#!/bin/bash
# Plays City Game by text, for Claude on a Mac or on Linux. The guide is CLAUDE ON MAC.md.
#   ./play.sh start [--window] [name]     starts the game (no window, unless asked) and waits until it is ready
#   ./play.sh 'step' 'step' ...           does these steps and prints what happened; './play.sh help' lists them
#   ./play.sh stop
# CITYGAME = path of the app (on Linux of the program) if it is not beside this file. PLAYDIR = folder for this game (one for each game you run), ~/citygame-play by itself.
here="$(cd "$(dirname "$0")" && pwd)"; if [ "$(uname)" = Darwin ]; then app="${CITYGAME:-$here/City Game.app}"; bin="$app/Contents/MacOS/City Game"; else bin="${CITYGAME:-$here/CityGame.x86_64}"; fi; dir="${PLAYDIR:-$HOME/citygame-play}"; mkdir -p "$dir"
last() { ls "$dir" 2>/dev/null | sed -n 's/^seen \([0-9]*\)\.txt$/\1/p' | sort -n | tail -1; }
wait_for() { local n="$1" t=0; while [ ! -f "$dir/seen $n.txt" ]; do sleep 0.05; t=$((t+1)); if [ -f "$dir/pid" ] && ! kill -0 "$(cat "$dir/pid")" 2>/dev/null; then echo "The game has ended. Its last words:"; tail -5 "$dir/log.txt"; return 1; fi; if [ $t -gt "${PATIENCE:-4000}" ]; then echo "NO ANSWER yet; see $dir/log.txt"; return 1; fi; done; cat "$dir/seen $n.txt"; echo; [ -f "$dir/seen $n.jpg" ] && echo "picture: $dir/seen $n.jpg"; return 0; }
case "$1" in
  start) shift; if [ -f "$dir/pid" ] && kill -0 "$(cat "$dir/pid")" 2>/dev/null; then echo "already running"; exit 0; fi
    rm -f "$dir"/seen\ *.txt "$dir"/seen\ *.jpg "$dir/do.txt" "$dir/do.tmp"; how=(--headless); if [ "$1" = "--window" ]; then how=(); shift; fi
    nohup "$bin" "${how[@]}" -- --play "$dir" --name "${1:-Claude}" > "$dir/log.txt" 2>&1 & echo $! > "$dir/pid"; wait_for 1 ;;
  stop) echo quit > "$dir/do.tmp" && mv "$dir/do.tmp" "$dir/do.txt"; sleep 2; [ -f "$dir/pid" ] && kill "$(cat "$dir/pid")" 2>/dev/null; rm -f "$dir/pid"; echo stopped ;;
  "") sed -n '2,6p' "$0" ;;
  *) n=$(( $(last) + 1 )); printf '%s\n' "$@" > "$dir/do.tmp"; mv "$dir/do.tmp" "$dir/do.txt"; wait_for "$n" ;;
esac