#!/bin/bash
# 書き出した render_* の master を Unity の Audio フォルダへ置く
cd "$(dirname "$0")"; for d in render_*/master; do for f in "$d"/*.wav; do n=$(basename "$f" .wav); cp "$f" "../../Assets/Hanabi/Audio/$(echo "$n" | sed -E 's/_0*([0-9]+)$/_v\1/').wav"; done; done
