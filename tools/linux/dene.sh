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
# ekran kartı yok, her şey işlemciyle çiziliyor: parmağı kare hızına göre yavaşlat
export GALLIUM_HUD=fps GALLIUM_HUD_VISIBLE=false GALLIUM_HUD_DUMP_DIR=/tmp/hud; mkdir -p /tmp/hud
B=0.4
hiz() { F=$(tail -n 6 /tmp/hud/* 2>/dev/null | grep -oE '[0-9.]+$' | sort -n | head -1); B=$(awk -v f="${F:-1}" 'BEGIN{ if (f<0.2) f=0.2; b=2.5/f; if (b<0.3) b=0.3; if (b>6) b=6; print b }'); echo "FPS en az=${F:-?} bekleme=$B  ($(tail -qn 8 /tmp/hud/* 2>/dev/null | tr '\n' ' '))"; }
tik() { xdotool mousemove "$1" "$2"; sleep $B; xdotool mousedown 1; sleep $B; xdotool mouseup 1; sleep $B; }
foto() { xwd -root -silent -display :99 | gzip > "$O/$1.xwd.gz"; }
odak() { xdotool search --onlyvisible --name "WeeK" windowfocus 2>/dev/null; sleep 1; }
donma() {   # oyun takıldıysa nerede?
  for p in /proc/[0-9]*/exe; do case "$(readlink $p)" in */WeeK-VI.x86_64) q=${p#/proc/}; q=${q%/exe}
    echo "== DONMA $q"; top -b -H -n1 -w200 | head -25
    command -v gdb >/dev/null && timeout 60 gdb -p $q -batch -ex "thread apply all bt 14" 2>/dev/null | grep -E "^Thread|^#" | head -260 > "$O/donma-$1.txt"
    ls -la "$O/donma-$1.txt"; sed -n '/^Thread 1 /,$p' "$O/donma-$1.txt" | head -30 ;; esac; done; uptime; tail -5 "$L"; }
bekle() { for i in $(seq "$1"); do grep -q "$2" "$3" 2>/dev/null && return 0; [ $i = 45 ] && donma 45; sleep 1; done; echo "BEKLENEN GELMEDI: $2"; donma son; return 1; }
if [ "$K" = menu ]; then
  # gerçek ilk açılış: isme dokun, yaz, giriş yap, DOKUNMATİK seç, oyun kendini yeniden açsın
  # (ek komut verme: -screen-width / -logFile ile Unity ayarları "unknown" klasörüne yazıyor)
  K1="$HOME/.config/unity3d/WeeK/WeeK VI"; L="$K1/Player.log"
  sh "$G/oyna.sh" & P=$!
  bekle 300 "Menü açıldı" "$L"; sleep 4; odak; foto menu
  # ilk karelerde gölgelendiriciler derlenir: kare hızı oturana kadar bekle
  for i in $(seq 60); do N=$(tail -qn 3 /tmp/hud/* 2>/dev/null | awk '$1>4{n++} END{print n+0}'); [ "$N" = 3 ] && break; sleep 1; done; hiz
  tik 960 474; sleep 1; foto klavye
  tik 400 843; tik 470 751; tik 1380 843; tik 260 843; tik 1240 935; tik 1520 843; hiz; foto yazdi   # Selamş
  tik 1635 1027; sleep 1; foto tamam
  tik 800 725; sleep 2; foto kontrol; hiz
  U="$HOME/.config/unity3d"; dok() { for f in "$U/WeeK/WeeK VI/prefs" "$U/unknown/unknown/prefs"; do echo "PREFS $1 $(stat -c '%s %y' "$f" 2>&1) $(grep -c '<pref ' "$f" 2>/dev/null) $(grep -oE 'name="(wk_touch|[^"]*[Pp]rofile[^"]*)"' "$f" 2>/dev/null | tr '\n' ' ') $f"; done; }
  dok secimden-once
  tik 725 610
  for i in 1 2 3; do dok "secim+$i"; sleep 1; done
  bekle 60 "Menü açıldı" "$K1/Player-prev.log"; bekle 120 "Menü açıldı" "$L"; sleep 6; cp "$K1/Player-prev.log" "$O/menu.log"; cp "$L" "$O/menu2.log"; foto dokunmatik; dok ikinci-acilis; hiz
  find "$HOME/.config/unity3d" -type f | while read -r F; do echo "--- $F"; done
  F="$HOME/.config/unity3d/WeeK/WeeK VI/prefs"; tr '\n' ' ' < "$F" | head -c 3000; echo
  grep -q 'wk_touch" type="int">1<' "$F"; A=$?
  ISIM=$(grep -oE 'type="string">[^<]+' "$F" | cut -d'>' -f2 | while read -r X; do echo "$X" | base64 -d 2>/dev/null; echo; done | tr '\n' '|'); echo "yazilar: $ISIM"
  ls -d /tmp/weekvii.* 2>/dev/null
  for p in /proc/[0-9]*/exe; do case "$(readlink $p)" in */WeeK-VI.x86_64) q=${p#/proc/}; kill ${q%/exe} ;; esac; done
  wait $P; echo "cikis $?"; dok kapandi
  rm -f "$L"; sh "$G/oyna.sh" & P=$!; bekle 300 "Menü açıldı" "$L"; sleep 4; cp "$L" "$O/menu3.log"; foto ucuncu; dok ucuncu-acilis
  pkill -f WeeK-VI.x86_64; wait $P; grep -n "layer.\?[Pp]refs" "$O"/menu*.log; ls -d /tmp/weekvii.* 2>/dev/null && { echo "GECICI KLASOR KALDI"; exit 1; }
  grep -n "Exception" "$O"/menu*.log | head
  [ $A = 0 ] || { echo "AYAR KAYDEDILMEDI"; exit 1; }
  case "$ISIM" in *Selamş*) echo "klavye ve ayar TAMAM"; exit 0 ;; *) echo "KLAVYE OLMADI"; exit 1 ;; esac
else
  L="$O/fat32.log"; rm -f "$L"
  timeout 600 sh "$G/oyna.sh" $W -vcMenuShot="$O/fat32.png" -logFile "$L"; echo "cikis $?"
  echo "--- veri"; find "$G/veri" -maxdepth 6 | head -12
  echo "--- gecici kalan:"; ls -d /tmp/weekvii.* /dev/shm/weekvii.* 2>/dev/null && exit 1
  echo "--- ev:"; find "$HOME/.config/unity3d" 2>/dev/null | head
fi
grep -nE "\[QA\]|\[Font\]|\[USB\]|Exception|GfxDevice|Renderer:|Version:|rror" "$L" | head -60
[ -s "$O/$K.png" ] || { echo "GORUNTU YOK"; exit 1; }
