#!/bin/bash
# debian:10/11/12 kutusunun içinde: gerekenleri kurar, hiç yazı tipi olmadan oyunu dener. debian.sh <sürüm>
P="xvfb xdotool x11-apps gdb libgl1 libglx-mesa0 libgl1-mesa-dri libxcursor1 libxrandr2 libxinerama1 libxi6 libasound2 libudev1 procps"
case "$1" in 10) K=buster; G=buster/updates ;; 11) K=bullseye; G=bullseye-security ;; *) K=bookworm; G=bookworm-security ;; esac
rm -rf /etc/apt/sources.list.d/*
for A in http://deb.debian.org http://archive.debian.org; do
  for S in 1 0; do
    echo "deb $A/debian $K main" > /etc/apt/sources.list
    [ $S = 1 ] && echo "deb $A/debian-security $G main" >> /etc/apt/sources.list
    if apt-get -o Acquire::Check-Valid-Until=false update -qq 2>/dev/null && apt-get install -y -qq --no-install-recommends --allow-downgrades $P >/dev/null 2>&1; then
      echo "kaynak: $A guvenlik=$S"; getconf GNU_LIBC_VERSION; fc-list 2>/dev/null | wc -l
      exec bash /w/tools/linux/dene.sh menu "/w/WeeK VI" /w/cikti
    fi
  done
done
echo "paketler kurulamadı"; exit 1
