#!/usr/bin/env bash
# scripted flight in the real game:  tests/fly.sh NAME [godot args] -- [sim args]   (screenshot + summary, errors deduplicated)
# Runs with throwaway user data, so your own settings are never touched. PRE="taskset -c 0" or env vars go in front of the engine;
# COMPAT=1 starts on the OpenGL renderer; WIN=1920x1080 sets the size (the window is fixed-size, so tiling desktops float it).
cd "$(dirname "$0")/.."; source tools/env.sh; n=$1; shift; S=${SHOTS:-/tmp/helisim-shots}; mkdir -p "$S"
g=(); while [ $# -gt 0 ] && [ "$1" != -- ]; do g+=("$1"); shift; done; shift
X=${DATA:-$(mktemp -d)}; U="$X/godot/app_userdata/Heli Sim"; W=${WIN:-1280x720}; mkdir -p "$U"
if [ ! -f "$U/renderer.cfg" ]; then { echo "[display]"; echo "window/size/resizable=false"; echo "window/size/window_width_override=${W%x*}"; echo "window/size/window_height_override=${W#*x}"; [ -n "$COMPAT" ] && printf '[rendering]\nrenderer/rendering_method="gl_compatibility"\n'; } > "$U/renderer.cfg"; fi
shot=(--shot="$S/$n.png"); [ -n "$NOSHOT" ] && shot=()
XDG_DATA_HOME="$X" flock -w 100 /tmp/helisim.lock ${PRE:-env} timeout ${LIMIT:-45} "$GODOT" --path . --audio-driver Dummy "${g[@]}" -- "${shot[@]}" "$@" > "$S/$n.log" 2>&1
echo "== $n exit $?"; grep -E '^(ERROR|WARNING|SCRIPT ERROR|USER)|Exception|^(gpu|tier|RESULT|PACE|auto|renderer)' "$S/$n.log" | sort | uniq -c | sort -rn | cut -c1-460 | head -${LINES_MAX:-12}
[ -n "$DATA" ] || rm -r "$X"
