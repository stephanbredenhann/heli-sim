#!/usr/bin/env bash
# rebuild the sounds, render test flights offline, draw spectrograms. usage: check.sh [output dir]
cd "$(dirname "$0")"; source ../tools/env.sh 2>/dev/null; out="${1:-$(mktemp -d)}"
python3 make_audio.py ../assets/audio || exit 1
b=$(dotnet build MixTest -c Release -v q 2>&1) || { grep -E ' error ' <<<"$b" | sort -u; exit 1; }
dotnet MixTest/bin/Release/net10.0/MixTest.dll ../assets/audio "$out"; r=$?
for h in trex250 trex450 trex500 trex600 trex700 trex800; do ffmpeg -v error -y -i $out/${h}_spoolup.wav -i $out/${h}_hover.wav -i $out/${h}_punch.wav -i $out/${h}_autorotation.wav -i $out/${h}_vortexring.wav -filter_complex "[0][1][2][3][4]concat=n=5:v=0:a=1,showspectrumpic=s=1500x480:legend=1:scale=log:fscale=log:stop=12000:drange=80" $out/$h.png & done; wait
echo "output in $out"; exit $r
