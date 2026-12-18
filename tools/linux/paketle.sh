#!/bin/bash
# paketle.sh <ham oyun klasörü>  ->  WeeK-VI-Linux.tar.gz (normal) ve WeeK-VI-Linux-USB.tar.gz (akıllı tahta)
set -euo pipefail
H="$1"; L=tools/linux; P=paket; rm -rf $P; mkdir $P
D="$P/WeeK VI"; U="$P/WeeK VII USB"
cp -a "$H" "$D"; rm -rf "$D"/*_BurstDebugInformation_DoNotShip
# eski sistemler (Pardus 19/21) için: Debian 12'nin glibc'si ve onu kullanan başlatıcı
E="$D/eski"; rm -rf "$E"; mkdir -p "$E/lib"
docker run --rm debian:12-slim tar -C /lib/x86_64-linux-gnu -ch ld-linux-x86-64.so.2 libc.so.6 libm.so.6 libpthread.so.0 libdl.so.2 librt.so.1 libresolv.so.2 libutil.so.1 libanl.so.1 | tar -x -C "$E/lib"
docker run --rm debian:12-slim cat /usr/share/doc/libc6/copyright > "$E/lib/glibc-LICENSE.txt"
cp "$D/WeeK-VI.x86_64" "$E/"
patchelf --set-interpreter ./eski-lib/ld-linux-x86-64.so.2 "$E/WeeK-VI.x86_64"
patchelf --force-rpath --set-rpath '$ORIGIN:$ORIGIN/eski-lib' "$E/WeeK-VI.x86_64"
for S in libutil.so.1 libresolv.so.2 librt.so.1 libdl.so.2 libpthread.so.0 libm.so.6; do patchelf --add-needed $S "$E/WeeK-VI.x86_64"; done
readelf -ld "$E/WeeK-VI.x86_64" | grep -E "interpreter|NEEDED|RPATH|RUNPATH"; readelf -d "$D/UnityPlayer.so" | grep -E "NEEDED|RPATH|RUNPATH"
cp -a "$D" "$U"
cp $L/kur.sh $L/oyna.sh $L/BENIOKU.txt $L/weekvii.png "$D/"
rm -f "$U/kur.sh"; cp $L/oyna.sh $L/weekvii.png "$U/"; cp $L/BENIOKU-USB.txt "$U/BENIOKU.txt"; echo "WeeK VII USB paketi" > "$U/usb.txt"
chmod +x "$D/WeeK-VI.x86_64" "$D/kur.sh" "$D/oyna.sh" "$U/WeeK-VI.x86_64" "$U/oyna.sh"
tar -C $P -czf WeeK-VI-Linux.tar.gz "WeeK VI" & A=$!
tar -C $P -czf WeeK-VI-Linux-USB.tar.gz "WeeK VII USB"; wait $A
ls -la WeeK-VI-Linux*.tar.gz
