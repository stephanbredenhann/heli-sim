#!/usr/bin/env bash
# Run the UI and game integration checks on an imported checkout, without a display.
set -e
cd "$(dirname "$0")/.."
source tools/env.sh
work=$(mktemp -d /tmp/helisim-tests.XXXXXXXX)
export XDG_DATA_HOME="$work/data" XDG_CONFIG_HOME="$work/config" XDG_CACHE_HOME="$work/cache"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"
echo "Headless logs in $work"
flock /tmp/helisim.lock dotnet build
for scene in UI/ui UI/edge UI/fbl Game/game Drone/drone; do
    log="$work/${scene##*/}.log"
    if ! flock /tmp/helisim.lock timeout 50 "$GODOT" --headless --path . --fixed-fps 60 \
        --resolution 1280x720 --audio-driver Dummy "res://src/${scene}_test.tscn" -- --tier=1 --noradio >"$log" 2>&1 ||
        ! grep -q 'ALL PASS' "$log" || grep -Eq '^ERROR|^SCRIPT ERROR|Exception' "$log"; then
        cat "$log"
        exit 1
    fi
    grep 'ALL PASS' "$log"
done
