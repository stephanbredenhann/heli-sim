#!/usr/bin/env bash
# Every helicopter flies every scripted demo, and both drones the race course, in the real game, without a display. Only "crash" may crash.
# TIER=1 picks the graphics tier; SECS=12 the length.
cd "$(dirname "$0")/.."; source tools/env.sh; w=$(mktemp -d /tmp/helisim-demos.XXXXXXXX)
one() { n=$1-$2; X=$(mktemp -d "$3/d.XXXX"); export XDG_DATA_HOME=$X XDG_CONFIG_HOME=$X XDG_CACHE_HOME=$X
  timeout 100 "$GODOT" --headless --path . --fixed-fps 60 --audio-driver Dummy -- --heli=$1 --demo=$2 --tier=${TIER:-1} --time=${SECS:-12} --noradio --shot="$3/$n.png" > "$3/$n.log" 2>&1; r=$?
  c=$(grep -o 'crashed=[A-Za-z]*' "$3/$n.log" | tail -1); want=crashed=False; [ $2 = crash ] && want=crashed=True
  if [ $r = 0 ] && [ "$c" = $want ] && ! grep -Eq '^(SCRIPT )?ERROR|Exception' "$3/$n.log"; then echo "ok   $n"; else echo "FAIL $n exit=$r $c $(grep -E '^(SCRIPT )?ERROR|Exception' "$3/$n.log" | head -1)"; fi; }
export -f one; export GODOT
{ for h in trex250 trex450 trex500 trex600 trex700 trex800; do for d in hover circuit flips crash; do echo "$h $d $w"; done; done; echo "quad250 race $w"; echo "quad180 race $w"; } |
  flock /tmp/helisim.lock xargs -P 4 -L 1 bash -c 'one "$@"' _ | sort | tee "$w/all"
grep -q FAIL "$w/all" && { echo "logs in $w"; exit 1; }; echo "ALL PASS"; rm -r "$w"
