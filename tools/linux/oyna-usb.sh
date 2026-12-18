#!/bin/sh
# WeeK VII'yi USB'den başlatır. Kayıtlar, ayarlar ve log bu klasördeki "veri"de kalır.
# Görüntü bozuk ya da siyah kalırsa: sh oyna.sh -force-vulkan
D="$(cd "$(dirname "$0")" && pwd)"
[ -n "$XAUTHORITY" ] || export XAUTHORITY="$HOME/.Xauthority"
unset WK_REALCFG
export HOME="$D/veri" XDG_CONFIG_HOME="$D/veri/.config" XDG_CACHE_HOME="$D/veri/.cache" XDG_DATA_HOME="$D/veri/.local/share" WK_PORTABLE=1
mkdir -p "$HOME"
cd "$D" || exit 1
if [ -x ./WeeK-VI.x86_64 ]; then exec ./WeeK-VI.x86_64 "$@"; fi

# FAT32 USB: buradaki dosyalar çalıştırılamaz. Küçük başlatıcıyı geçici bir klasöre al,
# oyunun geri kalanı USB'den okunur. Oyun kapanınca geçici klasör silinir.
T=""
for B in /tmp "$XDG_RUNTIME_DIR" /dev/shm; do
  [ -n "$B" ] && [ -d "$B" ] || continue
  C="$(mktemp -d "$B/weekvii.XXXXXX" 2>/dev/null)" || continue
  printf '#!/bin/sh\nexit 0\n' > "$C/dene"; chmod +x "$C/dene"
  if "$C/dene" 2>/dev/null; then rm -f "$C/dene"; T="$C"; break; fi
  rm -rf "$C"
done
[ -n "$T" ] || { echo "Çalıştırılabilir geçici klasör bulunamadı."; exit 1; }
trap 'rm -rf "$T"' EXIT
trap 'exit 1' INT TERM HUP
cp ./WeeK-VI.x86_64 "$T/" && chmod +x "$T/WeeK-VI.x86_64" || exit 1
for F in "$D"/*; do
  N="$(basename "$F")"
  case "$N" in WeeK-VI.x86_64|oyna.sh|veri) ;; *) ln -s "$F" "$T/$N" || exit 1 ;; esac
done
"$T/WeeK-VI.x86_64" "$@"
R=$?
# KONTROL değişince oyun kendini yeniden açar: o kopya da kapanana kadar bekle
while sleep 3; do
  A=0
  for P in /proc/[0-9]*/exe; do
    case "$(readlink "$P" 2>/dev/null)" in "$T"/*) A=1; break ;; esac
  done
  [ $A = 1 ] || break
done
exit $R
