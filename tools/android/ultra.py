"""Only for the phone build: the full NOMI City materials for Vulkan and a second renderer (forward+, fog) in the phone pipeline.
NomiCity.CanUltra looks for that second renderer. Changes a build copy, the project itself stays as it is."""
import os, re, sys
A = sys.argv[1] if len(sys.argv) > 1 else "Assets"; d = os.path.join(A, "NOMI City", "Shaders"); n = 0
for f in os.listdir(d):
    if not f.endswith(".shader"): continue
    p = os.path.join(d, f); s = o = open(p, encoding="utf-8", newline="").read()
    s = re.sub(r"only_renderers d3d11\b(?! vulkan)", "only_renderers d3d11 vulkan", s).replace("#pragma target 5.0", "#pragma target 4.5")   # 5.0 asks for geometry shaders, many phones have none
    if s != o: open(p, "w", encoding="utf-8", newline="").write(s); n += 1
# its own renderer: the PC one without the corner shadows (SSAO). With SSAO in the file the build throws away the "lamps on, SSAO off" shaders
g = "7c1e5b0a94d24f6e8a3b2d1c0f9e8d71"; q = os.path.join(A, "Settings", "Telefon_Ultra_Renderer.asset"); r = open(os.path.join(A, "Settings", "PC_Renderer.asset"), encoding="utf-8").read()
r = r.replace("  - {fileID: 7833122117494664109}\n", ""); i = r.index("--- !u!114 &7833122117494664109"); j = r.find("--- !u!", i + 5); r = r[:i] + (r[j:] if j > 0 else "")
r = re.sub(r"m_RendererFeatureMap: \w+", "m_RendererFeatureMap: 6f9a7e4192473fa4", r).replace("m_Name: PC_Renderer", "m_Name: Telefon_Ultra_Renderer"); open(q, "w", encoding="utf-8", newline="\n").write(r)
m = open(os.path.join(A, "Settings", "PC_Renderer.asset.meta"), encoding="utf-8").read(); open(q + ".meta", "w", encoding="utf-8", newline="\n").write(re.sub(r"guid: \w+", "guid: " + g, m))
p = os.path.join(A, "Settings", "Mobile_RPAsset.asset"); s = open(p, encoding="utf-8", newline="").read()
if g not in s: s = re.sub(r"(m_RendererDataList:\r?\n(  - [^\n]*\n))", lambda m: m.group(1) + re.sub(r"guid: \w+", "guid: " + g, m.group(2)), s)
s = re.sub(r"m_ShadowCascadeCount: 1", "m_ShadowCascadeCount: 2", s); open(p, "w", encoding="utf-8", newline="").write(s)
print("ultra:", n, "malzeme,", s.count(g), "cizici"); assert s.count(g) == 1
