#!/bin/sh
# WeeK VII'yi başlatır. Kayıtlar, ayarlar ve log bu klasördeki "veri"de kalır (USB'den oynamak için).
# Görüntü bozuk ya da siyah kalırsa: sh oyna.sh -force-vulkan
D="$(cd "$(dirname "$0")" && pwd)"
[ -n "$XAUTHORITY" ] || export XAUTHORITY="$HOME/.Xauthority"
export WK_REALCFG="${XDG_CONFIG_HOME:-$HOME/.config}"
export HOME="$D/veri" XDG_CONFIG_HOME="$D/veri/.config" XDG_CACHE_HOME="$D/veri/.cache" XDG_DATA_HOME="$D/veri/.local/share" WK_PORTABLE=1
mkdir -p "$HOME"
cd "$D" || exit 1
if [ -x ./WeeK-VI.x86_64 ]; then exec ./WeeK-VI.x86_64 "$@"; fi
# FAT32 USB: dosyalar çalıştırılabilir görünmez, oyunu sistemin yükleyicisiyle aç
exec /lib64/ld-linux-x86-64.so.2 ./WeeK-VI.x86_64 "$@"
