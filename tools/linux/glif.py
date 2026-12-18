# Oyundaki her karakter paketlenen yazı tiplerinden birinde var mı? Eksikleri yazar.
import glob
from fontTools.ttLib import TTFont
have = set()
for f in glob.glob("Assets/Resources/Fonts/*.[to]tf"):
    c = set(TTFont(f).getBestCmap()); have |= c; print(f, len(c))
used = {}
for p in glob.glob("Assets/Scripts/**/*.cs", recursive=True):
    for ch in open(p, encoding="utf-8-sig").read():
        if ord(ch) > 126: used.setdefault(ch, p)
miss = [c for c in used if ord(c) not in have and ord(c) not in (0xFE0F, 0x200D)]
print("kullanılan", len(used), "eksik", len(miss))
for c in miss: print(hex(ord(c)), c, used[c])
