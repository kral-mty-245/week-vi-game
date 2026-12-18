#!/bin/bash
# Hazır paketleri gerçek bir Linux'ta açar, ekran görüntüsü alır (GitHub Actions).
# dene.sh menu <oyun klasörü> <çıktı klasörü>   /   dene.sh fat32 <USB klasörü> <çıktı klasörü>
set -u
K="$1"; G="$2"; O="$3"; mkdir -p "$O"
export LIBGL_ALWAYS_SOFTWARE=1 DISPLAY=:99
Xvfb :99 -screen 0 1920x1080x24 >/dev/null 2>&1 & X=$!
trap 'kill $X 2>/dev/null' EXIT
sleep 2
W="-screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -vcNoOnline -vcNoUpdate -vcNoIntro"
tik() { xdotool mousemove "$1" "$2"; sleep 0.3; xdotool mousedown 1; sleep 0.3; xdotool mouseup 1; sleep 0.4; }
if [ "$K" = menu ]; then
  L="$O/menu.log"; rm -f "$L"
  timeout 900 sh "$G/oyna.sh" $W -vcOsk -vcOskWait=20 -vcMenuShot="$O/menu.png" -logFile "$L" & P=$!
  for i in $(seq 400); do grep -q "QA\] keyboard open=True" "$L" 2>/dev/null && break; kill -0 $P 2>/dev/null || break; sleep 1; done
  # ekran klavyesine fareyle dokun: s, e, l, a, m  ->  Selam
  tik 400 843; tik 470 751; tik 1380 843; tik 260 843; tik 1240 935
  tik 1635 1027   # TAMAM
  wait $P; C=$?; echo "cikis $C"; pgrep -a Xvfb
  find "$HOME/.config/unity3d" -type f | while read -r F; do echo "--- $F"; head -c 1500 "$F"; echo; done
  grep -q "typed=\[Selam\]" "$L" || { echo "KLAVYE OLMADI"; tail -40 "$L"; exit 1; }
else
  L="$O/fat32.log"; rm -f "$L"
  timeout 600 sh "$G/oyna.sh" $W -vcMenuShot="$O/fat32.png" -logFile "$L"; echo "cikis $?"
  echo "--- veri"; find "$G/veri" -maxdepth 6 | head -12
  echo "--- gecici kalan:"; ls -d /tmp/weekvii.* /dev/shm/weekvii.* 2>/dev/null && exit 1
  echo "--- ev:"; find "$HOME/.config/unity3d" 2>/dev/null | head
fi
grep -nE "\[QA\]|\[Font\]|\[USB\]|Exception|GfxDevice|Renderer:|Version:|rror" "$L" | head -60
[ -s "$O/$K.png" ] || { echo "GORUNTU YOK"; exit 1; }
