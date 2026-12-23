"""Only for the phone build on GitHub: NOMI City with 512 pixel textures, compressed meshes and no tangents.
Changes the .meta files of the checkout before Unity imports them; the project itself stays as it is."""
import os, re, sys
root = sys.argv[1] if len(sys.argv) > 1 else "Assets/NOMI City"
size = 512; tex = mesh = 0
for d, _, fs in os.walk(root):
    for f in fs:
        p = os.path.join(d, f)
        if not f.endswith(".meta"): continue
        s = o = open(p, encoding="utf-8", newline="").read()
        if "TextureImporter:" in s:
            s = re.sub(r"maxTextureSize: (\d+)", lambda m: "maxTextureSize: %d" % min(size, int(m.group(1))), s); tex += s != o
        elif "ModelImporter:" in s:
            s = re.sub(r"meshCompression: 0", "meshCompression: 2", s)
            if "insan" not in f.lower(): s = re.sub(r"tangentImportMode: \d", "tangentImportMode: 2", s)
            mesh += s != o
        if s != o: open(p, "w", encoding="utf-8", newline="").write(s)
print("hafifletildi:", tex, "resim,", mesh, "model"); assert tex > 20 and mesh > 100
