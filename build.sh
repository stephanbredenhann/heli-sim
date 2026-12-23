#!/usr/bin/env bash
# export release builds for Linux and Windows into build/
set -e; cd "$(dirname "$0")"; source tools/env.sh; mkdir -p build/linux build/windows tools/templates
T=tools/dl/Godot_v4.8-stable_mono_export_templates.tpz
[ -f tools/templates/linux_release.x86_64 ] && [ -f tools/templates/windows_release_x86_64.exe ] || unzip -joq "$T" templates/linux_release.x86_64 templates/windows_release_x86_64.exe -d tools/templates
timeout 55 "$GODOT" --headless --import
timeout 55 "$GODOT" --headless --export-release Linux build/linux/HeliSim.x86_64
timeout 55 "$GODOT" --headless --export-release Windows build/windows/HeliSim.exe
ls -la build/linux build/windows
