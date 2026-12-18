#!/bin/sh
# WeeK VII: masaüstüne ve uygulama menüsüne kısayol koyar. Çift tıkla ya da terminalde: sh kur.sh
D="$(cd "$(dirname "$0")" && pwd)"
chmod +x "$D/WeeK-VI.x86_64" "$D/oyna.sh" 2>/dev/null
F="[Desktop Entry]
Type=Application
Name=WeeK VII
Comment=WeeK VII oyunu
Exec=\"$D/oyna.sh\"
Path=$D
Icon=$D/weekvii.png
Terminal=false
Categories=Game;"
mkdir -p "$HOME/.local/share/applications"
printf '%s\n' "$F" > "$HOME/.local/share/applications/weekvii.desktop"
for M in "$HOME/Masaüstü" "$HOME/Desktop" "$(xdg-user-dir DESKTOP 2>/dev/null)"; do
  [ -n "$M" ] && [ -d "$M" ] && printf '%s\n' "$F" > "$M/WeeK VII.desktop" && chmod +x "$M/WeeK VII.desktop" && (gio set "$M/WeeK VII.desktop" metadata::trusted true 2>/dev/null || true)
done
echo "Kısayol eklendi: masaüstü ve uygulama menüsü (WeeK VII)."
