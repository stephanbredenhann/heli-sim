#!/usr/bin/env bash
# build and start the sim from source;  ./run.sh -- --demo=hover --perf  for a scripted flight
cd "$(dirname "$0")"; source tools/env.sh
(flock 9; dotnet build -v q --nologo 2>&1 | grep -E ' error ' | sort -u; [ -d .godot/imported ] || "$GODOT" --headless --import >/dev/null 2>&1) 9>/tmp/helisim.lock
exec "$GODOT" --path . "$@"
