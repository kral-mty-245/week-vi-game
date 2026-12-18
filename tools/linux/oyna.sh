#!/bin/sh
# WeeK VII'yi başlatır. Görüntü bozuk ya da siyah kalırsa: sh oyna.sh -force-vulkan
D="$(cd "$(dirname "$0")" && pwd)"
cd "$D" && exec "./WeeK-VI.x86_64" "$@"
