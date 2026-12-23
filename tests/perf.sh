#!/usr/bin/env bash
# performance table on this machine:  tests/perf.sh ["0 1 2 3 4"] ["hover circuit"] [pilot|close|chase] [seconds]
# vsync off, automatic resolution off (scale stays 1), 1280x720 unless WIN is set. Potato runs on OpenGL.
cd "$(dirname "$0")"; export SHOTS=${SHOTS:-/tmp/helisim-shots} LINES_MAX=30; v=${3:-pilot}
printf '%-8s %-8s %8s %8s %8s %6s %9s %7s %7s %8s %s\n' tier demo median p99 gpu draws prims vram ram start hitches
for t in ${1:-0 1 2 3 4}; do for d in ${2:-hover circuit}; do
  C=; [ "$t" = 0 ] && C=1
  o=$(COMPAT=$C ./fly.sh perf_${t}_${d}_$v -- --demo=$d --tier=$t --time=${4:-7} --view=$v --novsync --fixedscale); g() { grep -oE "(^| )$1=[^ ]+" <<<"$o" | grep -v AMD | head -1 | cut -d= -f2; }
  printf '%-8s %-8s %8s %8s %8s %6s %9s %7s %7s %8s %s\n' "$(g tier)" $d "$(g median)" "$(g p99)" "$(g gpu)" "$(g draws)" "$(g prims)" "$(g vram)" "$(g ram)" "$(g firstframe)" "$(grep -oE 'hitches=.*' <<<"$o" | cut -d= -f2 | cut -c1-60)"
  grep -E 'Exception|SCRIPT|crashed=True' <<<"$o" | cut -c1-200
done; done
