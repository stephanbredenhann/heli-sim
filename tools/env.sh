# source this: puts the portable toolchain on PATH
HS="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
export DOTNET_ROOT="$HS/tools/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export PATH="$DOTNET_ROOT:$PATH"
export GODOT="$(ls "$HS"/tools/godot/*/Godot_v*_mono_linux.x86_64 | head -1)"
export BLENDER="$(ls "$HS"/tools/blender/blender-*/blender | head -1)"
export UseSharedCompilation=false MSBUILDDISABLENODEREUSE=1   # no compiler left running after a build: it would keep /tmp/helisim.lock
