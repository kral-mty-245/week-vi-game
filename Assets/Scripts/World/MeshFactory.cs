using System;
using UnityEngine;

namespace ViceCity
{
    public static class MeshFactory
    {
        /// <summary>A copy of the mesh for a collider, with edges longer than max cut in half (PhysX is inexact on huge triangles). The same mesh when nothing is long.</summary>
        public static Mesh Fine(Mesh m, float max = 440f)
        {
            Vector3[] v = m.vertices; int[] t = m.triangles; float q = max * max; bool any = false; for (int i = 0; i < t.Length && !any; i += 3) for (int k = 0; k < 3; k++) if ((v[t[i + k]] - v[t[i + (k + 1) % 3]]).sqrMagnitude > q) { any = true; break; } if (!any) return m;
            System.Collections.Generic.List<Vector3> nv = new System.Collections.Generic.List<Vector3>(v); System.Collections.Generic.List<int> o = new System.Collections.Generic.List<int>(); System.Collections.Generic.Dictionary<long, int> mid = new System.Collections.Generic.Dictionary<long, int>(); System.Collections.Generic.Stack<int> w = new System.Collections.Generic.Stack<int>(t);
            while (w.Count > 0)
            {
                int c = w.Pop(), b = w.Pop(), a = w.Pop(); float ab = (nv[a] - nv[b]).sqrMagnitude, bc = (nv[b] - nv[c]).sqrMagnitude, ca = (nv[c] - nv[a]).sqrMagnitude, l = Mathf.Max(ab, Mathf.Max(bc, ca)); if (l <= q) { o.Add(a); o.Add(b); o.Add(c); continue; }
                if (l == bc) { int x = a; a = b; b = c; c = x; } else if (l == ca) { int x = c; c = b; b = a; a = x; }
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; int h; if (!mid.TryGetValue(key, out h)) { h = nv.Count; nv.Add((nv[a] + nv[b]) * 0.5f); mid[key] = h; }
                w.Push(a); w.Push(h); w.Push(c); w.Push(h); w.Push(b); w.Push(c);
            }
            Mesh r = new Mesh { name = m.name + "_carpisma", indexFormat = nv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; r.SetVertices(nv); r.SetTriangles(o, 0); r.RecalculateBounds(); return r;
        }

        static Material signTextMat;

        /// <summary>
        /// The font material draws with ZTest Always, so signs showed through buildings (the Malibu Club sign floated over
        /// the motel). A copy with a normal depth test hides text behind walls.
        /// </summary>
        public static Material SignTextMaterial(Font font)
        {
            if (signTextMat == null && font != null && font.material != null)
            {
                Shader own = Resources.Load<Shader>("SignText");   // 5.0: a real depth test (and no mirrored back side)
                if (own != null && own.isSupported)
                {
                    signTextMat = new Material(own) { name = "SignTextDepth", mainTexture = font.material.mainTexture };
                    Font.textureRebuilt += f => { if (signTextMat != null && f == font) signTextMat.mainTexture = f.material.mainTexture; };
                    return signTextMat;
                }
                signTextMat = new Material(font.material) { name = "SignTextDepth" };
                signTextMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                signTextMat.renderQueue = 3000;
            }
            return signTextMat != null ? signTextMat : font.material;
        }

        public static GameObject Empty(Transform parent, string name, Vector3 localPos = default(Vector3))
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = shadows;
            if (!collider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.Destroy(c);
            }
            return go;
        }

        static Material doorFrameMat, doorLeafMat, doorGlassMat, doorBarMat;
        /// <summary>A closed double exit door filling a doorway (bottom centre at pos, local to parent): frame, two leaves with
        /// frosted windows and push bars, so the opening no longer shows the empty sky behind the interior.</summary>
        public static GameObject ExitDoor(Transform parent, Vector3 pos, float width, float height)
        {
            if (doorFrameMat == null)
            {
                doorFrameMat = MaterialLibrary.Cloth(new Color(0.16f, 0.17f, 0.19f));
                doorLeafMat = MaterialLibrary.Cloth(new Color(0.42f, 0.45f, 0.5f));
                doorGlassMat = MaterialLibrary.Cloth(new Color(0.72f, 0.82f, 0.88f));
                doorBarMat = MaterialLibrary.Metal;
            }
            GameObject root = new GameObject("ExitDoor");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            Transform t = root.transform;
            float fw = 0.12f;
            Box(t, "FrameL", new Vector3(-width / 2f + fw / 2f, height / 2f, 0f), new Vector3(fw, height, 0.14f), doorFrameMat);
            Box(t, "FrameR", new Vector3(width / 2f - fw / 2f, height / 2f, 0f), new Vector3(fw, height, 0.14f), doorFrameMat);
            Box(t, "FrameTop", new Vector3(0f, height - fw / 2f, 0f), new Vector3(width, fw, 0.14f), doorFrameMat);
            float lw = (width - fw * 2f) / 2f, lh = height - fw;
            for (int i = 0; i < 2; i++)
            {
                float cx = (i == 0 ? -1f : 1f) * lw / 2f;
                Box(t, "Leaf" + i, new Vector3(cx, lh / 2f, 0f), new Vector3(lw - 0.02f, lh, 0.06f), doorLeafMat);
                Box(t, "Window" + i, new Vector3(cx, lh * 0.62f, 0.035f), new Vector3(lw * 0.62f, lh * 0.5f, 0.01f), doorGlassMat, false, false);
                Box(t, "Bar" + i, new Vector3(cx, 1.05f, 0.07f), new Vector3(lw * 0.7f, 0.06f, 0.05f), doorBarMat, false, false);
            }
            return root;
        }

        public static GameObject BoxNoScale(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false)
        {
            return Box(parent, name, pos, size, mat, collider);
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 pos, float radius, float height, Material mat, int segments = 12, bool collider = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Mesh mesh = CylinderMesh(radius, height, segments);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (collider)
            {
                CapsuleCollider cc = go.AddComponent<CapsuleCollider>();
                cc.radius = radius; cc.height = height; cc.direction = 1;
            }
            return go;
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static Mesh CylinderMesh(float radius, float height, int segments)
        {
            Mesh m = new Mesh();
            m.name = "Cylinder";
            Vector3[] v = new Vector3[segments * 2 + 2];
            Vector3[] n = new Vector3[v.Length];
            Vector2[] uv = new Vector2[v.Length];
            int[] tris = new int[segments * 12];
            float half = height * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * radius;
                float z = Mathf.Sin(a) * radius;
                v[i * 2] = new Vector3(x, -half, z);
                v[i * 2 + 1] = new Vector3(x, half, z);
                n[i * 2] = new Vector3(x, 0, z).normalized;
                n[i * 2 + 1] = n[i * 2];
                uv[i * 2] = new Vector2((float)i / segments, 0);
                uv[i * 2 + 1] = new Vector2((float)i / segments, 1);
            }
            v[segments * 2] = new Vector3(0, -half, 0); n[segments * 2] = Vector3.down; uv[segments * 2] = new Vector2(0.5f, 0.5f);
            v[segments * 2 + 1] = new Vector3(0, half, 0); n[segments * 2 + 1] = Vector3.up; uv[segments * 2 + 1] = new Vector2(0.5f, 0.5f);
            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int a = i * 2, b = next * 2, c = next * 2 + 1, d = i * 2 + 1;
                // clockwise seen from outside = front face (the previous order made every cylinder inside-out)
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = a; tris[t++] = d; tris[t++] = c;
                tris[t++] = segments * 2; tris[t++] = a; tris[t++] = b;
                tris[t++] = segments * 2 + 1; tris[t++] = c; tris[t++] = d;
            }
            m.vertices = v; m.normals = n; m.uv = uv; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        public static GameObject Building(Transform parent, string name, Vector3 basePos, float width, float depth, float height,
            Material facade, Material roof, bool collider = true)
        {
            Mesh mesh = BuildingShellMesh(width, depth, height);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = basePos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = facade;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;

            GameObject roofGo = new GameObject("Roof");
            roofGo.transform.SetParent(go.transform, false);
            roofGo.transform.localPosition = new Vector3(0, height + 0.02f, 0);
            MeshFilter rf = roofGo.AddComponent<MeshFilter>();
            rf.sharedMesh = PlaneMesh(width + 0.4f, depth + 0.4f, width / 5f, depth / 5f, false);
            MeshRenderer rr = roofGo.AddComponent<MeshRenderer>();
            rr.sharedMaterial = roof;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            rr.receiveShadows = true;

            if (collider)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(width, height, depth);
                bc.center = new Vector3(0, height * 0.5f, 0);
            }
            LaLook.Reg(go, width, depth, height, facade);
            return go;
        }

        public static GameObject BuildingCylindrical(Transform parent, string name, Vector3 basePos, float radius, float height, Material facade, Material roof)
        {
            GameObject go = Cylinder(parent, name, basePos + Vector3.up * height * 0.5f, radius, height, facade, 18, false);
            GameObject roofGo = Cylinder(go.transform, "Roof", new Vector3(0, 0.5f, 0), radius * 1.02f, 0.1f, roof, 18, false);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(radius * 1.6f, height, radius * 1.6f);
            bc.center = Vector3.zero;
            return go;
        }

        public static Mesh BuildingShellMesh(float w, float d, float h)
        {
            int faces = 4;
            Vector3[] verts = new Vector3[faces * 4];
            Vector3[] normals = new Vector3[faces * 4];
            Vector2[] uvs = new Vector2[faces * 4];
            int[] tris = new int[faces * 6];
            float x0 = -w * 0.5f, x1 = w * 0.5f, z0 = -d * 0.5f, z1 = d * 0.5f;
            // front (-z)
            SetQuad(verts, normals, uvs, 0, new Vector3(x1, 0, z0), new Vector3(x0, 0, z0), new Vector3(x0, h, z0), new Vector3(x1, h, z0), Vector3.back, w, h);
            // back (+z)
            SetQuad(verts, normals, uvs, 4, new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x0, h, z1), Vector3.forward, w, h);
            // left (-x)
            SetQuad(verts, normals, uvs, 8, new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x0, h, z1), new Vector3(x0, h, z0), Vector3.left, d, h);
            // right (+x)
            SetQuad(verts, normals, uvs, 12, new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), new Vector3(x1, h, z0), new Vector3(x1, h, z1), Vector3.right, d, h);
            for (int f = 0; f < faces; f++)
            {
                int vi = f * 4;
                int ti = f * 6;
                // Unity treats clockwise (seen from outside) as the front face. The old order (0,2,1 / 0,3,2) was
                // counter-clockwise, so every building was inside-out: its outer walls were culled and you saw
                // the inside of the far walls instead ("walls missing", towers looking see-through).
                tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
                tris[ti + 3] = vi; tris[ti + 4] = vi + 2; tris[ti + 5] = vi + 3;
            }
            Mesh m = new Mesh();
            m.name = "BuildingShell";
            m.vertices = verts; m.normals = normals; m.uv = uvs; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static void SetQuad(Vector3[] v, Vector3[] n, Vector2[] uv, int start, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float w, float h)
        {
            v[start] = a; v[start + 1] = b; v[start + 2] = c; v[start + 3] = d;
            n[start] = normal; n[start + 1] = normal; n[start + 2] = normal; n[start + 3] = normal;
            float u = Mathf.Max(1f, w / 12f);
            float vv = Mathf.Max(1f, h / 14f);
            uv[start] = new Vector2(0, 0);
            uv[start + 1] = new Vector2(u, 0);
            uv[start + 2] = new Vector2(u, vv);
            uv[start + 3] = new Vector2(0, vv);
        }

        /// <summary>
        /// Horizontal plane, double sided: roofs and the ground must be visible from
        /// above (front face up) and from below. The single-sided version was wound
        /// the wrong way, which is why roofs read as holes and the streets disappeared.
        /// </summary>
        public static Mesh PlaneMesh(float width, float depth, float uvX, float uvY, bool up = true)
        {
            Mesh m = new Mesh();
            m.name = "Plane";
            float x0 = -width * 0.5f, x1 = width * 0.5f, z0 = -depth * 0.5f, z1 = depth * 0.5f;
            Vector3[] v =
            {
                new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0),
                new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1)
            };
            Vector3[] n =
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.down, Vector3.down, Vector3.down, Vector3.down
            };
            Vector2[] uv =
            {
                new Vector2(0, 0), new Vector2(0, uvY), new Vector2(uvX, uvY), new Vector2(uvX, 0),
                new Vector2(0, 0), new Vector2(uvX, 0), new Vector2(uvX, uvY), new Vector2(0, uvY)
            };
            int[] tris = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            m.vertices = v; m.normals = n; m.uv = uv;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        public static GameObject Ground(Transform parent, string name, Vector3 pos, float width, float depth, float uvX, float uvY, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = PlaneMesh(width, depth, uvX, uvY);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        public static GameObject Road(Transform parent, string name, Vector3 pos, float width, float length, bool alongZ, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Mesh m = alongZ ? PlaneMesh(width, length, 1f, length / 12f) : PlaneMesh(length, width, 1f, length / 12f);
            if (!alongZ)
            {
                // rotate texture 90 degrees by swapping UV axes
                Vector2[] uv = m.uv;
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].y / Mathf.Max(1f, length / 12f), uv[i].x);
                m.uv = uv;
            }
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>7.11: every palm of the city, for the storm that bends them.</summary>
        public static readonly System.Collections.Generic.List<Transform> Palms = new System.Collections.Generic.List<Transform>();
        public static GameObject Palm(Transform parent, Vector3 pos, float scale, int seed)
        {
            System.Random r = new System.Random(seed);
            GameObject root = Empty(parent, "Palm", pos); if (Application.isPlaying) Palms.Add(root.transform);
            float h = (5.2f + (float)r.NextDouble() * 3f) * scale;
            float lean = (float)(r.NextDouble() * 0.5 - 0.25);
            GameObject trunk = Cylinder(root.transform, "Trunk", new Vector3(0, h * 0.5f, 0), 0.22f * scale, h, MaterialLibrary.PalmTrunk, 7);
            trunk.transform.rotation = Quaternion.Euler(lean * 12f, (float)r.NextDouble() * 360f, lean * 8f);
            Vector3 top = trunk.transform.position + trunk.transform.up * (h * 0.48f);
            int leaves = 8;
            for (int i = 0; i < leaves; i++)
            {
                float ang = i * 360f / leaves + (float)r.NextDouble() * 15f;
                GameObject leaf = Box(root.transform, "Leaf", top, new Vector3(1.9f * scale, 0.06f * scale, 0.5f * scale), MaterialLibrary.PalmLeaf);
                leaf.transform.localRotation = Quaternion.Euler(18f + (float)r.NextDouble() * 18f, ang, 0);
                leaf.transform.localPosition = top + leaf.transform.rotation * new Vector3(1.0f * scale, 0, 0);
                Sway s = leaf.AddComponent<Sway>();
                s.amplitude = 3f + (float)r.NextDouble() * 4f;
                s.speed = 0.7f + (float)r.NextDouble() * 0.5f;
                s.phase = (float)r.NextDouble() * 6f;
            }
            for (int i = 0; i < 3; i++)
            {
                Sphere(root.transform, "Coconut", top + new Vector3((float)r.NextDouble() * 0.4f - 0.2f, -0.15f, (float)r.NextDouble() * 0.4f - 0.2f), Vector3.one * 0.18f * scale, MaterialLibrary.Wood);
            }
            if (ModelLibrary.DressProp(root, "palm", h * 1.1f)) { Transform m = root.transform.Find("Model_palm"); if (m != null) m.localRotation = Quaternion.Euler(0, (float)r.NextDouble() * 360f, 0); }
            return root;
        }

        /// <summary>World positions of every street lamp (used by NightLights to place real light pools around the player).</summary>
        public static readonly System.Collections.Generic.List<Vector3> StreetLamps = new System.Collections.Generic.List<Vector3>();

        public static GameObject StreetLight(Transform parent, Vector3 pos, float rotationY = 0, bool solid = false)
        {
            GameObject root = Empty(parent, "StreetLight", pos);
            root.transform.rotation = Quaternion.Euler(0, rotationY, 0);
            Cylinder(root.transform, "Pole", new Vector3(0, 2.7f, 0), 0.09f, 5.4f, MaterialLibrary.Metal, 6, solid);
            Box(root.transform, "Arm", new Vector3(0.65f, 5.25f, 0), new Vector3(1.3f, 0.08f, 0.08f), MaterialLibrary.Metal);
            Box(root.transform, "Lamp", new Vector3(1.25f, 5.17f, 0), new Vector3(0.55f, 0.12f, 0.28f), MaterialLibrary.LampWarm);
            StreetLamps.Add(pos + Quaternion.Euler(0, rotationY, 0) * new Vector3(1.25f, 5.0f, 0));
            if (ModelLibrary.DressProp(root, "lamp", new Vector3(0f, 6.2f, 0f), 0f, 0.03f, Vector3.zero, 2))
            {
                // the glowing lamp box moves to the end of the model's arm (it used to float where the box arm was)
                Bounds mb = ModelLibrary.ModelBounds(root);
                Transform lamp = root.transform.Find("Lamp");
                if (lamp != null && mb.size.y > 0.1f) lamp.localPosition = new Vector3(mb.max.x - 0.3f, mb.max.y - 0.25f, mb.center.z);
            }
            BreakableProp.Attach(root, BreakableProp.Kind.Lamp, () => StreetLight(parent, pos, rotationY, solid));
            return root;
        }

        public static GameObject NeonSign(Transform parent, string name, string text, Color color, Vector3 pos, float width, float height, float rotationY = 0)
        {
            GameObject root = Empty(parent, name, pos);
            root.transform.rotation = Quaternion.Euler(0, rotationY, 0);
            Box(root.transform, "Back", new Vector3(0, 0, 0.08f), new Vector3(width, height, 0.12f), MaterialLibrary.Plastic);
            Material neonMat = MaterialLibrary.Neon(color, "sign_" + ColorUtility.ToHtmlStringRGB(color));
            Box(root.transform, "NeonBarTop", new Vector3(0, height * 0.5f, -0.02f), new Vector3(width, 0.06f, 0.03f), neonMat);
            Box(root.transform, "NeonBarBottom", new Vector3(0, -height * 0.5f, -0.02f), new Vector3(width, 0.06f, 0.03f), neonMat);
            Box(root.transform, "NeonBarLeft", new Vector3(-width * 0.5f, 0, -0.02f), new Vector3(0.06f, height, 0.03f), neonMat);
            Box(root.transform, "NeonBarRight", new Vector3(width * 0.5f, 0, -0.02f), new Vector3(0.06f, height, 0.03f), neonMat);

            if (!string.IsNullOrEmpty(text) && UITheme.Display != null)
            {
                GameObject tg = new GameObject("Text");
                tg.transform.SetParent(root.transform, false);
                tg.transform.localPosition = new Vector3(0, 0, -0.09f);
                TextMesh tm = tg.AddComponent<TextMesh>();
                tm.font = UITheme.Display;
                // Large atlas size keeps the glyphs crisp up close, the fitter
                // then scales the finished text down into the sign frame.
                tm.fontSize = 128;
                tm.characterSize = 1f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.Lerp(color, Color.white, 0.42f);
                tm.text = text;
                MeshRenderer mr = tg.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = SignTextMaterial(tm.font);
                WorldTextFit fit = tg.AddComponent<WorldTextFit>();
                fit.Target = new Vector2(width * 0.84f, height * 0.62f);
            }
            return root;
        }

        public static GameObject Beacon(Transform parent, string name, Color color, float radius, float height)
        {
            GameObject root = Empty(parent, name, Vector3.zero);
            Material mat = MaterialLibrary.Neon(color, "beacon_" + ColorUtility.ToHtmlStringRGB(color));
            Cylinder(root.transform, "Beam", new Vector3(0, height * 0.5f, 0), radius * 0.12f, height, mat, 10);
            Cylinder(root.transform, "Ring", new Vector3(0, 0.06f, 0), radius, 0.06f, mat, 28);
            GameObject diamond = Box(root.transform, "Diamond", new Vector3(0, height + 0.5f, 0), Vector3.one * 0.65f, mat);
            diamond.transform.rotation = Quaternion.Euler(45, 45, 0);
            Spin spin = diamond.AddComponent<Spin>();
            spin.speed = new Vector3(0, 110, 0);
            return root;
        }

        public static GameObject Container(Transform parent, Vector3 pos, Color color, float rotY)
        {
            GameObject root = Empty(parent, "Container", pos);
            root.transform.rotation = Quaternion.Euler(0, rotY, 0);
            Box(root.transform, "Body", new Vector3(0, 1.3f, 0), new Vector3(7f, 2.6f, 2.6f), MaterialLibrary.CarPaint(color), true);
            for (int i = 0; i < 6; i++)
            {
                Box(root.transform, "Rib", new Vector3(-2.4f + i * 0.95f, 1.3f, 0), new Vector3(0.1f, 2.55f, 2.62f), MaterialLibrary.Metal);
            }
            ModelLibrary.DressProp(root, "container", new Vector3(7f, 2.7f, 2.7f), 0f);
            return root;
        }

        public static GameObject TrafficLight(Transform parent, Vector3 pos, float rotY)
        {
            GameObject root = Empty(parent, "TrafficLight", pos);
            root.transform.rotation = Quaternion.Euler(0, rotY, 0);
            Cylinder(root.transform, "Pole", new Vector3(0, 2.6f, 0), 0.11f, 5.2f, MaterialLibrary.Metal, 8);
            Box(root.transform, "Arm", new Vector3(1.5f, 5.05f, 0), new Vector3(3f, 0.12f, 0.12f), MaterialLibrary.Metal);
            Box(root.transform, "Head", new Vector3(2.75f, 4.6f, 0), new Vector3(0.42f, 1.15f, 0.42f), MaterialLibrary.Plastic);
            MeshFactory.Sphere(root.transform, "Red", new Vector3(2.75f, 4.95f, -0.23f), new Vector3(0.24f, 0.24f, 0.1f), MaterialLibrary.LampRed);
            MeshFactory.Sphere(root.transform, "Amber", new Vector3(2.75f, 4.6f, -0.23f), new Vector3(0.24f, 0.24f, 0.1f), MaterialLibrary.LampWarm);
            MeshFactory.Sphere(root.transform, "Green", new Vector3(2.75f, 4.25f, -0.23f), new Vector3(0.24f, 0.24f, 0.1f), MaterialLibrary.Neon(new Color(0.2f, 1f, 0.42f)));
            Box(root.transform, "Visor", new Vector3(2.75f, 5.12f, -0.32f), new Vector3(0.5f, 0.06f, 0.24f), MaterialLibrary.Plastic);
            // the model replaces pole/arm/head; the coloured lamps stay (they blink with the signal)
            if (ModelLibrary.DressProp(root, "trafficlight", new Vector3(0f, 6.0f, 0f), 0f, 0.03f, Vector3.zero, 2))
            {
                // the three signal lamps (TrafficRail switches them) sit on the model's signal head at the arm's end
                Bounds mb = ModelLibrary.ModelBounds(root);
                float x = mb.max.x - 0.25f, top = mb.max.y - 0.35f, z = mb.min.z - 0.03f;
                string[] names = { "Red", "Amber", "Green" };
                for (int i = 0; i < 3; i++)
                {
                    Transform t = root.transform.Find(names[i]);
                    if (t != null) { t.localPosition = new Vector3(x, top - i * 0.36f, z); t.localScale = new Vector3(0.26f, 0.26f, 0.08f); }
                }
                Transform visor = root.transform.Find("Visor");
                if (visor != null) visor.localScale = Vector3.zero;
            }
            BreakableProp.Attach(root, BreakableProp.Kind.TrafficLight, () => TrafficLight(parent, pos, rotY));
            return root;
        }

        public static GameObject Hydrant(Transform parent, Vector3 pos)
        {
            GameObject root = Empty(parent, "Hydrant", pos);
            Cylinder(root.transform, "Body", new Vector3(0, 0.35f, 0), 0.16f, 0.7f, MaterialLibrary.LampRed, 10);
            Cylinder(root.transform, "Cap", new Vector3(0, 0.74f, 0), 0.19f, 0.1f, MaterialLibrary.LampRed, 10);
            Box(root.transform, "NozzleL", new Vector3(-0.22f, 0.5f, 0), new Vector3(0.12f, 0.12f, 0.22f), MaterialLibrary.LampRed);
            Box(root.transform, "NozzleR", new Vector3(0.22f, 0.5f, 0), new Vector3(0.12f, 0.12f, 0.22f), MaterialLibrary.LampRed);
            ModelLibrary.DressProp(root, "hydrant", new Vector3(0.55f, 0.85f, 0.55f), 0f, 0.012f);
            BreakableProp.Attach(root, BreakableProp.Kind.Hydrant, () => Hydrant(parent, pos));
            return root;
        }

        public static GameObject TrashBin(Transform parent, Vector3 pos)
        {
            GameObject root = Empty(parent, "TrashBin", pos);
            Cylinder(root.transform, "Body", new Vector3(0, 0.5f, 0), 0.3f, 1f, MaterialLibrary.Metal, 10);
            Cylinder(root.transform, "Lid", new Vector3(0, 1.03f, 0), 0.33f, 0.08f, MaterialLibrary.Plastic, 10);
            ModelLibrary.DressProp(root, "trashbin", new Vector3(0.7f, 1.1f, 0.7f), 0f, 0.012f);
            BreakableProp.Attach(root, BreakableProp.Kind.Bin, () => TrashBin(parent, pos));
            return root;
        }

        public static GameObject Planter(Transform parent, Vector3 pos, int seed)
        {
            System.Random r = new System.Random(seed);
            GameObject root = Empty(parent, "Planter", pos);
            Box(root.transform, "Box", new Vector3(0, 0.3f, 0), new Vector3(1.5f, 0.6f, 1.5f), MaterialLibrary.Concrete);
            Box(root.transform, "Soil", new Vector3(0, 0.61f, 0), new Vector3(1.34f, 0.06f, 1.34f), MaterialLibrary.Wood);
            int leaves = 3 + r.Next(3);
            for (int i = 0; i < leaves; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                float rad = (float)r.NextDouble() * 0.45f;
                GameObject bush = Sphere(root.transform, "Bush", new Vector3(Mathf.Cos(a) * rad, 0.75f + (float)r.NextDouble() * 0.25f, Mathf.Sin(a) * rad),
                    Vector3.one * (0.5f + (float)r.NextDouble() * 0.4f), MaterialLibrary.Grass);
                bush.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            ModelLibrary.DressProp(root, "planter", new Vector3(1.55f, 1.7f, 1.55f), (float)r.NextDouble() * 360f, 0.015f);
            return root;
        }

        public static GameObject BusStop(Transform parent, Vector3 pos, float rotY)
        {
            GameObject root = Empty(parent, "BusStop", pos);
            StreetSpots.AddBusStop(pos, rotY);
            root.transform.rotation = Quaternion.Euler(0, rotY, 0);
            Box(root.transform, "Roof", new Vector3(0, 2.5f, 0), new Vector3(4.4f, 0.14f, 1.7f), MaterialLibrary.Metal);
            Box(root.transform, "Glass", new Vector3(0, 1.3f, 0.75f), new Vector3(4.2f, 2.2f, 0.08f), MaterialLibrary.Glass("BusGlass", new Color(0.4f, 0.7f, 0.8f, 0.35f), 0.95f));
            Box(root.transform, "Panel", new Vector3(-1.85f, 1.3f, 0), new Vector3(0.14f, 2.2f, 1.4f), MaterialLibrary.Metal);
            Box(root.transform, "Bench", new Vector3(0, 0.55f, 0.2f), new Vector3(3.2f, 0.12f, 0.5f), MaterialLibrary.Wood);
            Box(root.transform, "LegL", new Vector3(-1.4f, 0.28f, 0.2f), new Vector3(0.1f, 0.55f, 0.45f), MaterialLibrary.Metal);
            Box(root.transform, "LegR", new Vector3(1.4f, 0.28f, 0.2f), new Vector3(0.1f, 0.55f, 0.45f), MaterialLibrary.Metal);
            ModelLibrary.DressProp(root, "busstop", new Vector3(4.4f, 2.7f, 1.8f), 180f, 0.03f, Vector3.zero, 1);
            return root;
        }

        public static GameObject RooftopAC(Transform parent, Vector3 pos)
        {
            GameObject root = Empty(parent, "AC", pos);
            Box(root.transform, "Unit", new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.9f, 1.1f), MaterialLibrary.Metal);
            Cylinder(root.transform, "Fan", new Vector3(0, 0.92f, 0), 0.38f, 0.08f, MaterialLibrary.Plastic, 10);
            Box(root.transform, "Pipe", new Vector3(0.7f, 0.2f, 0.4f), new Vector3(0.18f, 0.4f, 0.18f), MaterialLibrary.Metal);
            return root;
        }

        public static GameObject WaterTank(Transform parent, Vector3 pos)
        {
            GameObject root = Empty(parent, "WaterTank", pos);
            Cylinder(root.transform, "Tank", new Vector3(0, 2.2f, 0), 1.15f, 2.1f, MaterialLibrary.Metal, 12);
            Cylinder(root.transform, "Cap", new Vector3(0, 3.3f, 0), 1.2f, 0.22f, MaterialLibrary.Roof, 12);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Box(root.transform, "Leg", new Vector3(Mathf.Cos(a) * 0.85f, 0.55f, Mathf.Sin(a) * 0.85f), new Vector3(0.12f, 1.1f, 0.12f), MaterialLibrary.Wood);
            }
            Box(root.transform, "Ladder", new Vector3(0f, 1.5f, -1.2f), new Vector3(0.5f, 2.6f, 0.06f), MaterialLibrary.Metal);
            return root;
        }

        public static GameObject Billboard(Transform parent, Vector3 pos, float rotY, Color color, string text)
        {
            GameObject root = Empty(parent, "Billboard", pos);
            root.transform.rotation = Quaternion.Euler(0, rotY, 0);
            Box(root.transform, "Frame", new Vector3(0, 6.5f, 0), new Vector3(9f, 4.6f, 0.28f), MaterialLibrary.Metal);
            Box(root.transform, "Ad", new Vector3(0, 6.5f, -0.17f), new Vector3(8.6f, 4.2f, 0.06f), MaterialLibrary.Neon(color * 0.55f));
            Box(root.transform, "Legend", new Vector3(0, 3.85f, -0.18f), new Vector3(8.6f, 0.9f, 0.05f), MaterialLibrary.Plastic);
            Box(root.transform, "PostL", new Vector3(-3.2f, 2.2f, 0f), new Vector3(0.22f, 4.4f, 0.22f), MaterialLibrary.Metal);
            Box(root.transform, "PostR", new Vector3(3.2f, 2.2f, 0f), new Vector3(0.22f, 4.4f, 0.22f), MaterialLibrary.Metal);
            if (!string.IsNullOrEmpty(text) && UITheme.Display != null)
            {
                GameObject tg = new GameObject("Text");
                tg.transform.SetParent(root.transform, false);
                tg.transform.localPosition = new Vector3(0, 3.85f, -0.24f);
                TextMesh tm = tg.AddComponent<TextMesh>();
                tm.font = UITheme.Display;
                tm.fontSize = 128;
                tm.characterSize = 1f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = Color.Lerp(color, Color.white, 0.5f);
                tm.text = text;
                MeshRenderer mr = tg.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = SignTextMaterial(tm.font);
                WorldTextFit fit = tg.AddComponent<WorldTextFit>();
                fit.Target = new Vector2(8f, 0.7f);
            }
            return root;
        }

        public static GameObject Awning(Transform parent, string name, Vector3 pos, float width, Color color)
        {
            GameObject root = Empty(parent, name, pos);
            Box(root.transform, "Fabric", new Vector3(0, 0, 0), new Vector3(width, 0.12f, 2.2f), MaterialLibrary.Cloth(color));
            Box(root.transform, "Trim", new Vector3(0, -0.12f, -1.05f), new Vector3(width, 0.28f, 0.08f), MaterialLibrary.Cloth(color * 0.7f));
            return root;
        }

        public static GameObject Bench(Transform parent, Vector3 pos, float rotY)
        {
            GameObject root = Empty(parent, "Bench", pos);
            StreetSpots.AddBench(pos, rotY);
            root.transform.rotation = Quaternion.Euler(0, rotY, 0);
            Box(root.transform, "Seat", new Vector3(0, 0.5f, 0), new Vector3(2f, 0.12f, 0.6f), MaterialLibrary.Wood);
            Box(root.transform, "Back", new Vector3(0, 0.85f, 0.28f), new Vector3(2f, 0.6f, 0.1f), MaterialLibrary.Wood);
            Box(root.transform, "LegL", new Vector3(-0.8f, 0.25f, 0), new Vector3(0.12f, 0.5f, 0.5f), MaterialLibrary.Metal);
            Box(root.transform, "LegR", new Vector3(0.8f, 0.25f, 0), new Vector3(0.12f, 0.5f, 0.5f), MaterialLibrary.Metal);
            ModelLibrary.DressProp(root, "bench", new Vector3(2.0f, 1.0f, 0.7f), 180f, 0.015f, Vector3.zero, 1);
            BreakableProp.Attach(root, BreakableProp.Kind.Bench, () => Bench(parent, pos, rotY));
            return root;
        }

        public static GameObject Pool(Transform parent, Vector3 pos, Vector3 size)
        {
            GameObject root = Empty(parent, "Pool", pos);
            MeshFactory.Ground(root.transform, "Water", new Vector3(0, 0.04f, 0), size.x, size.z, size.x / 4f, size.z / 4f, MaterialLibrary.Water);
            float h = 0.35f;
            MeshFactory.Box(root.transform, "EdgeN", new Vector3(0, 0.12f, size.z * 0.5f), new Vector3(size.x + 0.8f, h, 0.5f), MaterialLibrary.Concrete);
            MeshFactory.Box(root.transform, "EdgeS", new Vector3(0, 0.12f, -size.z * 0.5f), new Vector3(size.x + 0.8f, h, 0.5f), MaterialLibrary.Concrete);
            MeshFactory.Box(root.transform, "EdgeE", new Vector3(size.x * 0.5f, 0.12f, 0), new Vector3(0.5f, h, size.z), MaterialLibrary.Concrete);
            MeshFactory.Box(root.transform, "EdgeW", new Vector3(-size.x * 0.5f, 0.12f, 0), new Vector3(0.5f, h, size.z), MaterialLibrary.Concrete);
            WaterAnimator wa = root.AddComponent<WaterAnimator>();
            wa.Material = MaterialLibrary.Water;
            return root;
        }

        public static GameObject Umbrella(Transform parent, Vector3 pos, Color color)
        {
            GameObject root = Empty(parent, "Umbrella", pos);
            Cylinder(root.transform, "Pole", new Vector3(0, 1.1f, 0), 0.05f, 2.2f, MaterialLibrary.Metal, 6);
            GameObject top = Cylinder(root.transform, "Top", new Vector3(0, 2.3f, 0), 1.35f, 0.2f, MaterialLibrary.Cloth(color), 12);
            top.transform.localScale = new Vector3(1f, 1f, 1f);
            ModelLibrary.DressProp(root, "umbrella", new Vector3(2.8f, 2.6f, 2.8f), 0f, 0.015f);
            return root;
        }
    }

    /// <summary>A leaf that moves in the wind. There are thousands of them, so they have no Update of their own: one driver moves only those near the camera.</summary>
    public class Sway : MonoBehaviour
    {
        public float amplitude = 4f;
        public float speed = 1f;
        public float phase;
        Quaternion baseRot; bool ready, close; int at = -1;
        static readonly System.Collections.Generic.List<Sway> all = new System.Collections.Generic.List<Sway>(), near = new System.Collections.Generic.List<Sway>();
        static int scan; static SwayDriver driver;

        void Start() { baseRot = transform.localRotation; ready = true; }
        void OnEnable() { at = all.Count; all.Add(this); if (driver == null) driver = new GameObject("SwayDriver").AddComponent<SwayDriver>(); }
        void OnDisable() { int n = all.Count - 1; if (at >= 0 && at <= n && all[at] == this) { Sway z = all[n]; all[at] = z; z.at = at; all.RemoveAt(n); } at = -1; if (close) { close = false; near.Remove(this); } }

        class SwayDriver : MonoBehaviour
        {
            void Update()
            {
                Camera c = Camera.main; if (c == null || all.Count == 0) return; Vector3 eye = c.transform.position;
                for (int k = Mathf.Min(all.Count, 160); k > 0; k--) { scan = scan + 1 < all.Count ? scan + 1 : 0; Sway s = all[scan]; if (!s.close && (s.transform.position - eye).sqrMagnitude < 80f * 80f) { s.close = true; near.Add(s); } }
                float now = Time.time;
                for (int i = near.Count - 1; i >= 0; i--)
                {
                    Sway s = near[i]; if (!s.ready) continue; Transform tr = s.transform; if ((tr.position - eye).sqrMagnitude > 95f * 95f) { s.close = false; near[i] = near[near.Count - 1]; near.RemoveAt(near.Count - 1); continue; }
                    float t = now * s.speed; tr.localRotation = s.baseRot * Quaternion.Euler(Mathf.Sin(t + s.phase) * s.amplitude, 0, Mathf.Cos(t * 0.7f + s.phase) * s.amplitude * 0.4f);
                }
            }
        }
    }

    public class Spin : MonoBehaviour
    {
        public Vector3 speed = new Vector3(0, 60, 0);
        void Update() { transform.Rotate(speed * Time.deltaTime, Space.Self); }
    }

    /// <summary>
    /// Fits a TextMesh inside a fixed world-space box. TextMesh sizing depends on the
    /// font atlas, so the only reliable way is to measure the generated mesh once and
    /// scale it down. Without this a 15 m sign renders glyphs the size of a building.
    /// </summary>
    public class WorldTextFit : MonoBehaviour
    {
        public Vector2 Target = new Vector2(8f, 1.4f);
        public float Padding = 0.94f;

        private Renderer rend;
        private Vector3 baseSize;
        private int frames;
        private bool measured;

        void Awake() { rend = GetComponent<Renderer>(); }
        void OnEnable() { frames = 0; measured = false; }

        void LateUpdate()
        {
            if (rend == null) rend = GetComponent<Renderer>();
            if (rend == null) return;
            if (!measured)
            {
                frames++;
                // the text's own box: a world box is wrong as soon as the sign is turned against its parent
                Vector3 size = Vector3.Scale(rend.localBounds.size, transform.localScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 0f);
                if (size.x > 0.02f && size.y > 0.01f)
                {
                    baseSize = size;
                    measured = true;
                    Apply();
                    enabled = false;
                }
                else if (frames > 10)
                {
                    enabled = false;
                }
            }
        }

        void Apply()
        {
            if (baseSize.x < 0.0001f || baseSize.y < 0.0001f) return;
            float s = Mathf.Min(Target.x / baseSize.x, Target.y / baseSize.y) * Padding;
            transform.localScale = Vector3.one * s;
        }

        /// <summary>Re-measures after the text changed (used by animated labels).</summary>
        public void Refit()
        {
            measured = false;
            frames = 0;
            transform.localScale = Vector3.one;
            enabled = true;
        }
    }

    public class Bob : MonoBehaviour
    {
        public float amplitude = 0.15f;
        public float speed = 1f;
        private Vector3 basePos;
        private float t;
        void Start() { basePos = transform.localPosition; }
        void Update()
        {
            t += Time.deltaTime * speed;
            transform.localPosition = basePos + Vector3.up * Mathf.Sin(t) * amplitude;
        }
    }
}
