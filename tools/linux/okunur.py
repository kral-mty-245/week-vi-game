"""Only for the Linux copy: the smart board joins the houses of NOMI City while loading, so their meshes have to be readable."""
import os, re, sys
root = sys.argv[1] if len(sys.argv) > 1 else "Assets/NOMI City/Models"; n = 0
for part in ("Binalar", "Sokak", "Sahil", "Harita", "Doga"):
    for d, _, fs in os.walk(os.path.join(root, part)):
        for f in fs:
            if not f.endswith((".fbx.meta", ".asset")): continue
            p = os.path.join(d, f); raw = open(p, "rb").read()
            if f.endswith(".asset"): new = re.sub(rb"m_IsReadable: 0", b"m_IsReadable: 1", raw)
            else: new = re.sub(rb"isReadable: 0", b"isReadable: 1", raw)
            if new != raw: open(p, "wb").write(new); n += 1
print("okunur yapildi:", n)
