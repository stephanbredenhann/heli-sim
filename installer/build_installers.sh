#!/usr/bin/env bash
# Packs the builds in build/ into dist/: Windows wizard, .deb, Arch package, and a tarball with an install script.
# Run ./build.sh first. usage: installer/build_installers.sh [windows] [linux]
set -euo pipefail; cd "$(dirname "$0")/.."; R=$PWD; V=${VERSION:-1.0.0}; mkdir -p dist; T=$(mktemp -d "$R/dist/.work.XXXX"); trap 'rm -r "$T"' EXIT; what=${*:-windows linux}

windows() {
  mkdir "$T/art"; sed 's/$/\r/' README.md > "$T/art/README.txt"
  magick -size 164x314 gradient:'#2f7fc4-#cfe6f2' \( -size 164x70 gradient:'#6d9c45-#3f6b2a' \) -gravity south -composite \( installer/icon.png -resize 118x118 \) -gravity center -geometry +0-30 -composite -type truecolor "BMP3:$T/art/side.bmp"
  magick -size 150x57 xc:white \( installer/icon.png -resize 48x48 \) -gravity east -geometry +6+0 -composite -type truecolor "BMP3:$T/art/head.bmp"
  NSISDIR=$R/tools/nsis/usr/share/nsis NSISCONFDIR=$R/tools/nsis/etc tools/nsis/usr/bin/makensis -V2 -DVERSION=$V -DROOT="$R" -DART="$T/art" -DOUT="$R/dist/HeliSim-$V-Windows-Setup.exe" installer/heli-sim.nsi
}
tree() { # the files as they lie on a distribution, under $1
  install -Dm755 build/linux/HeliSim.x86_64 "$1/usr/lib/heli-sim/HeliSim.x86_64"
  install -d "$1/usr/bin"; printf '#!/bin/sh\nexec /usr/lib/heli-sim/HeliSim.x86_64 "$@"\n' > "$1/usr/bin/heli-sim"; chmod 755 "$1/usr/bin/heli-sim"
  install -Dm644 installer/linux/heli-sim.desktop "$1/usr/share/applications/heli-sim.desktop"
  install -Dm644 installer/icon.png "$1/usr/share/icons/hicolor/256x256/apps/heli-sim.png"; install -Dm644 installer/icon.svg "$1/usr/share/icons/hicolor/scalable/apps/heli-sim.svg"
  install -Dm644 README.md "$1/usr/share/doc/heli-sim/README.md"; install -Dm644 -t "$1/$2" assets/licenses/*
}
deb() {
  d=$T/deb; tree "$d" usr/share/doc/heli-sim/licenses; mkdir "$d/DEBIAN"
  cat > "$d/DEBIAN/control" <<C
Package: heli-sim
Version: $V
Architecture: amd64
Maintainer: Heli Sim <heli-sim@localhost>
Installed-Size: $(du -sk "$d/usr" | cut -f1)
Section: games
Priority: optional
Depends: libc6 (>= 2.28), libx11-6, libxcursor1, libxinerama1, libxrandr2, libxi6, libxext6, libxrender1, libxkbcommon0, libgl1, libfontconfig1, libudev1, libdbus-1-3
Recommends: libvulkan1, mesa-vulkan-drivers, libpulse0, libwayland-client0, libdecor-0-0
Description: Flight simulator for model helicopters and FPV racing drones
 Six T-Rex helicopters and two racing drones, with keyboard or RadioMaster
 and other EdgeTX radios over USB.
C
  rm -f "$d/md5sums"; (cd "$d"; find usr -type f -print0 | sort -z | xargs -0 md5sum > DEBIAN/md5sums); chmod -R u=rwX,go=rX "$d"
  # a .deb is an ar archive of three members, so no Debian tools are needed
  o=(--owner=0 --group=0 --numeric-owner --sort=name); (cd "$d/DEBIAN"; tar "${o[@]}" -cJf "$T/control.tar.xz" ./control ./md5sums); (cd "$d"; tar "${o[@]}" -cf - ./usr | xz -T2 -3 > "$T/data.tar.xz"); echo 2.0 > "$T/debian-binary"
  f=$R/dist/heli-sim_${V}_amd64.deb; rm -f "$f"; (cd "$T"; ar rcD "$f" debian-binary control.tar.xz data.tar.xz)
}
arch() {
  mkdir "$T/arch"; tree "$T/arch/tree" usr/share/licenses/heli-sim; cp installer/linux/PKGBUILD "$T/arch/"; (cd "$T/arch"; VERSION=$V PKGDEST=$R/dist PKGEXT=.pkg.tar.zst PACKAGER="Heli Sim <heli-sim@localhost>" makepkg -fdc --noconfirm --nocheck > log 2>&1 || { cat log; exit 1; })
}
tarball() {
  n=heli-sim-$V-linux-x86_64; d=$T/$n; mkdir -p "$d/licenses"; cp build/linux/HeliSim.x86_64 README.md installer/linux/install.sh installer/linux/heli-sim.desktop "$d/"; cp installer/icon.png "$d/heli-sim.png"; cp installer/icon.svg "$d/heli-sim.svg"; cp assets/licenses/* "$d/licenses/"; chmod 755 "$d/install.sh"
  tar --owner=0 --group=0 --numeric-owner -C "$T" -cf - "$n" | gzip -6 > "$R/dist/$n.tar.gz"
}
for w in $what; do case $w in windows) windows;; linux) deb; arch; tarball;; deb|arch|tarball) $w;; *) echo "unknown: $w"; exit 1;; esac; done
(cd dist; sha256sum HeliSim-* heli-sim* > SHA256SUMS); ls -la dist
