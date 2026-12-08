using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ViceCity.EditorTools
{
    /// <summary>
    /// The Tripo GLBs carry one 2048² JPEG each, which the glTF importer keeps as an UNCOMPRESSED RGBA texture
    /// (≈17.5 MB per model, 630 MB in the APK, and a lot of GPU memory on phones). This bakes every GLB into a prefab
    /// with its own mesh/material assets and a normal, compressed texture (ASTC on Android, DXT on PC, max 512 px —
    /// 1024 for vehicles), moves the GLBs out of Resources (Assets/ModelSources) and saves the prefabs in their place,
    /// so ModelLibrary's Resources.Load("Models/x") picks up the baked version.
    /// Run: Unity -batchmode -projectPath ViceCityUnity -executeMethod ViceCity.EditorTools.BakeModels.Run
    /// </summary>
    public static class BakeModels
    {
        const string ResDir = "Assets/Resources/Models", SrcDir = "Assets/ModelSources", OutDir = "Assets/ModelBaked";
        static readonly HashSet<string> Big = new HashSet<string> { "sedan", "sport", "suv", "police", "truck", "motorcycle", "boat" };

        [MenuItem("WeeK VI/Bake GLB models")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(SrcDir)) AssetDatabase.CreateFolder("Assets", "ModelSources");
            if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets", "ModelBaked");
            // 1) GLBs out of Resources (keeps their GUIDs and import)
            foreach (string f in Directory.GetFiles(ResDir, "*.glb"))
            {
                string name = Path.GetFileName(f);
                string err = AssetDatabase.MoveAsset(ResDir + "/" + name, SrcDir + "/" + name);
                if (!string.IsNullOrEmpty(err)) Debug.LogError("[Bake] move " + name + ": " + err);
            }
            AssetDatabase.Refresh();
            int ok = 0;
            foreach (string f in Directory.GetFiles(SrcDir, "*.glb"))
            {
                try { if (Bake(Path.GetFileNameWithoutExtension(f))) ok++; }
                catch (System.Exception e) { Debug.LogError("[Bake] " + f + ": " + e); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Bake] done: " + ok + " models baked");
        }

        static bool Bake(string name)
        {
            string glbPath = SrcDir + "/" + name + ".glb";
            string dir = OutDir + "/" + name;
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(OutDir, name);

            // the base colour JPEG straight out of the GLB's binary chunk
            Texture2D baked = null;
            byte[] img = ExtractImage(File.ReadAllBytes(glbPath));
            if (img != null)
            {
                string texPath = dir + "/" + name + "_base.jpg";
                File.WriteAllBytes(texPath, img);
                AssetDatabase.ImportAsset(texPath);
                TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                int max = Big.Contains(name) || name.StartsWith("bld_") ? 1024 : 512;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = max;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = Mathf.Min(1024, max * 2), format = TextureImporterFormat.DXT1 });
                ti.SaveAndReimport();
                baked = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (src == null) { Debug.LogError("[Bake] cannot load " + glbPath); return false; }
            GameObject inst = Object.Instantiate(src);
            inst.name = name;
            Dictionary<Mesh, Mesh> meshes = new Dictionary<Mesh, Mesh>();
            Dictionary<Material, Material> mats = new Dictionary<Material, Material>();
            int n = 0;
            foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Mesh copy;
                if (!meshes.TryGetValue(mf.sharedMesh, out copy))
                {
                    copy = Object.Instantiate(mf.sharedMesh);
                    AssetDatabase.CreateAsset(copy, dir + "/" + name + "_mesh" + (n++) + ".asset");
                    meshes[mf.sharedMesh] = copy;
                }
                mf.sharedMesh = copy;
            }
            n = 0;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                Material[] list = r.sharedMaterials;
                for (int i = 0; i < list.Length; i++)
                {
                    Material m = list[i];
                    if (m == null) continue;
                    Material copy;
                    if (!mats.TryGetValue(m, out copy))
                    {
                        copy = new Material(m);
                        foreach (string p in copy.GetTexturePropertyNames())
                            if (copy.GetTexture(p) is Texture2D && baked != null) copy.SetTexture(p, baked);
                        AssetDatabase.CreateAsset(copy, dir + "/" + name + "_mat" + (n++) + ".mat");
                        mats[m] = copy;
                    }
                    list[i] = copy;
                }
                r.sharedMaterials = list;
            }
            PrefabUtility.SaveAsPrefabAsset(inst, ResDir + "/" + name + ".prefab");
            Object.DestroyImmediate(inst);
            Debug.Log("[Bake] " + name + " → prefab (" + meshes.Count + " meshes, " + mats.Count + " materials, texture " + (img != null ? (img.Length / 1024) + " KB jpg" : "none") + ")");
            return true;
        }

        /// <summary>GLB: 12-byte header, JSON chunk, BIN chunk. Returns the bytes of images[0] (embedded via a bufferView).</summary>
        static byte[] ExtractImage(byte[] glb)
        {
            if (glb.Length < 20) return null;
            int jsonLen = System.BitConverter.ToInt32(glb, 12);
            string json = System.Text.Encoding.UTF8.GetString(glb, 20, jsonLen);
            int binStart = 20 + jsonLen + 8;
            Match im = Regex.Match(json, "\"images\"\\s*:\\s*\\[\\s*\\{[^}]*\"bufferView\"\\s*:\\s*(\\d+)");
            if (!im.Success) return null;
            int view = int.Parse(im.Groups[1].Value);
            Match bvs = Regex.Match(json, "\"bufferViews\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!bvs.Success) return null;
            MatchCollection objs = Regex.Matches(bvs.Groups[1].Value, "\\{[^}]*\\}");
            if (view >= objs.Count) return null;
            string o = objs[view].Value;
            Match off = Regex.Match(o, "\"byteOffset\"\\s*:\\s*(\\d+)"), len = Regex.Match(o, "\"byteLength\"\\s*:\\s*(\\d+)");
            int start = binStart + (off.Success ? int.Parse(off.Groups[1].Value) : 0);
            int length = int.Parse(len.Groups[1].Value);
            if (start + length > glb.Length) return null;
            byte[] outBytes = new byte[length];
            System.Array.Copy(glb, start, outBytes, 0, length);
            return outBytes;
        }
    }
}
