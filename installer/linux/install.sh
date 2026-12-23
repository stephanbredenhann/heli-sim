#!/bin/sh
# Installs Heli Sim on any 64-bit Linux desktop.
#   ./install.sh              for you only, no password (in ~/.local)
#   sudo ./install.sh         for everyone (in /usr/local)
#   ./install.sh --uninstall  removes it again; your settings stay
# PREFIX=/some/folder overrides where it goes.
set -eu
here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
say() { printf '%s\n' "$*"; }
if [ -z "${PREFIX:-}" ]; then if [ "$(id -u)" = 0 ]; then PREFIX=/usr/local; else PREFIX=$HOME/.local; fi; fi
lib=$PREFIX/lib/heli-sim; bin=$PREFIX/bin/heli-sim; app=$PREFIX/share/applications/heli-sim.desktop; icons=$PREFIX/share/icons/hicolor
refresh() { command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q "$PREFIX/share/applications" 2>/dev/null || true
  command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -qtf "$icons" 2>/dev/null || true; }
case "${1:-}" in
  --uninstall)
    rm -f "$lib/HeliSim.x86_64" "$lib/README.md" "$lib/licenses/BarlowCondensed-OFL.txt" "$lib/licenses/EdgeTX.md" "$lib/licenses/field.md" "$lib/licenses/GPL-2.0-only.txt" \
      "$bin" "$app" "$icons/256x256/apps/heli-sim.png" "$icons/scalable/apps/heli-sim.svg"
    rmdir "$lib/licenses" "$lib" 2>/dev/null || true
    rm -rf "${XDG_CACHE_HOME:-$HOME/.cache}/data_HeliSim_linuxbsd_x86_64" # program files the game unpacks for itself
    refresh; say "Heli Sim is removed. Your settings are still in ~/.local/share/godot/app_userdata/Heli Sim."; exit 0 ;;
  "") ;;
  *) sed -n '2,6s/^# \{0,1\}//p' "$0"; exit 1 ;;
esac
[ "$(uname -m)" = x86_64 ] || { say "Heli Sim needs a 64-bit Intel or AMD processor. This one is $(uname -m)."; exit 1; }
mkdir -p "$lib/licenses" "$PREFIX/bin" "$PREFIX/share/applications" "$icons/256x256/apps" "$icons/scalable/apps"
# written beside the old file and then swapped, so updating works while the game is open
cp "$here/HeliSim.x86_64" "$lib/.new"; chmod 755 "$lib/.new"; mv -f "$lib/.new" "$lib/HeliSim.x86_64"
cp "$here/README.md" "$lib/"; cp "$here"/licenses/* "$lib/licenses/"
cp "$here/heli-sim.png" "$icons/256x256/apps/"; cp "$here/heli-sim.svg" "$icons/scalable/apps/"
rm -f "$bin"; printf '#!/bin/sh\nexec "%s/HeliSim.x86_64" "$@"\n' "$lib" > "$bin"; chmod 755 "$bin"
sed "s|^Exec=.*|Exec=\"$bin\"|" "$here/heli-sim.desktop" > "$app"; chmod 644 "$app"
refresh; missing=
for l in libX11.so.6 libXcursor.so.1 libXrandr.so.2 libXi.so.6 libGL.so.1 libfontconfig.so.1; do { ldconfig -p 2>/dev/null || /sbin/ldconfig -p; } | grep -q "$l" || missing="$missing $l"; done
say "Heli Sim is installed. Start it from your applications menu, or run: heli-sim"
[ -z "$missing" ] || say "These system libraries seem to be missing; install them with your package manager:$missing"
case ":$PATH:" in *":$PREFIX/bin:"*) ;; *) say "($PREFIX/bin is not on your PATH, so in a terminal use the full path: $bin)";; esac
