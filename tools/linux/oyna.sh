#!/bin/sh
# WeeK VII'yi başlatır. Görüntü bozuk ya da siyah kalırsa: sh oyna.sh -force-vulkan
# USB paketinde (usb.txt varsa) kayıtlar, ayarlar ve log bu klasördeki "veri"de kalır.
D="$(cd "$(dirname "$0")" && pwd)"
cd "$D" || exit 1
if [ -f usb.txt ]; then
  [ -n "$XAUTHORITY" ] || export XAUTHORITY="$HOME/.Xauthority"
  unset WK_REALCFG
  export HOME="$D/veri" XDG_CONFIG_HOME="$D/veri/.config" XDG_CACHE_HOME="$D/veri/.cache" XDG_DATA_HOME="$D/veri/.local/share" WK_PORTABLE=1
  mkdir -p "$HOME"
fi

# Oyun glibc 2.35 ister. Pardus 19 ve 21'de daha eskisi var: o zaman paketteki "eski" klasörü kullanılır.
ESKI=0
V="$(getconf GNU_LIBC_VERSION 2>/dev/null)"; V="${V##* }"
case "$V" in 2.*) M="${V#2.}"; M="${M%%.*}"; [ "$M" -lt 35 ] 2>/dev/null && [ -d eski ] && ESKI=1 ;; esac
if [ $ESKI = 0 ] && [ -x ./WeeK-VI.x86_64 ]; then exec ./WeeK-VI.x86_64 "$@"; fi

# FAT32 USB'de dosyalar çalıştırılamaz, eski sistemde de başka başlatıcı gerekir: küçük başlatıcıyı
# geçici bir klasöre al, oyunun geri kalanı yerinden okunur. Oyun kapanınca geçici klasör silinir.
T=""
for B in /tmp "$XDG_RUNTIME_DIR" /dev/shm; do
  [ -n "$B" ] && [ -d "$B" ] || continue
  C="$(mktemp -d "$B/weekvii.XXXXXX" 2>/dev/null)" || continue
  printf '#!/bin/sh\nexit 0\n' > "$C/dene"; chmod +x "$C/dene"
  if "$C/dene" 2>/dev/null; then rm -f "$C/dene"; T="$C"; break; fi
  rm -rf "$C"
done
[ -n "$T" ] || { echo "Çalıştırılabilir geçici klasör bulunamadı."; exit 1; }
trap 'cd /; rm -rf "$T"' EXIT
trap 'exit 1' INT TERM HUP
if [ $ESKI = 1 ]; then
  cp eski/WeeK-VI.x86_64 "$T/" && cp -r eski/lib "$T/eski-lib" && chmod +x "$T"/eski-lib/ld-linux* || exit 1
else
  cp WeeK-VI.x86_64 "$T/" || exit 1
fi
chmod +x "$T/WeeK-VI.x86_64" || exit 1
for F in "$D"/*; do
  N="$(basename "$F")"
  case "$N" in WeeK-VI.x86_64|oyna.sh|kur.sh|veri|eski) ;; *) ln -s "$F" "$T/$N" || exit 1 ;; esac
done
cd "$T" || exit 1
./WeeK-VI.x86_64 "$@"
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
