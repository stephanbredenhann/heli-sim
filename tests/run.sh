#!/usr/bin/env bash
# headless flight tests, every helicopter, four at a time
cd "$(dirname "$0")/PhysicsTests"; source ../../tools/env.sh 2>/dev/null
if ! out=$(dotnet build -c Release -v q 2>&1); then grep -E ' error ' <<<"$out" | sort -u; exit 1; fi
t=$(mktemp -d); r=0; printf '%s\n' ${HELIS:-trex250 trex450 trex500 trex600 trex700 trex800} | xargs -P 4 -I{} bash -c 'dotnet bin/Release/net10.0/PhysicsTests.dll "$1" "${@:3}" > "$2/$1"' _ {} "$t" "$@" || r=1; cat $t/*; rm -r "$t"; exit $r
