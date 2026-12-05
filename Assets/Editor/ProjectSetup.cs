using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ViceCity.EditorTools
{
    /// <summary>
    /// The whole city is generated at runtime and looks shaders up with Shader.Find,
    /// so the build must be told to keep them. Without this the player renders
    /// nothing (Material ctor throws: "shader is null").
    /// </summary>
    public static class ProjectSetup
    {
        static readonly string[] RequiredShaders =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Particles/Unlit",
            "Universal Render Pipeline/Terrain/Lit",
            "ViceCity/Sky",
            "Skybox/Procedural",
            "Sprites/Default"
        };

        [MenuItem("Vice City/Apply Project Setup")]
        public static void Apply()
        {
            EnsureAlwaysIncludedShaders();
            EnsureUrpAssets();
            EnsureSsao();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Proje ayarları uygulandı.");
        }

        public static void EnsureAlwaysIncludedShaders()
        {
            Object gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            SerializedObject so = new SerializedObject(gs);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null)
            {
                Debug.LogWarning("[Setup] m_AlwaysIncludedShaders bulunamadı.");
                return;
            }

            List<Object> found = new List<Object>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                Object o = arr.GetArrayElementAtIndex(i).objectReferenceValue;
                if (o != null) found.Add(o);
            }

            int added = 0;
            foreach (string name in RequiredShaders)
            {
                Shader shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.LogWarning("[Setup] Shader bulunamadı: " + name);
                    continue;
                }
                if (found.Contains(shader)) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
                found.Add(shader);
                added++;
            }
            so.ApplyModifiedProperties();
            Debug.Log("[Setup] Always included shaders: +" + added + " (toplam " + arr.arraySize + ")");
        }

        /// <summary>Adds URP's Screen Space Ambient Occlusion to the PC renderer (contact shadows in corners, under cars and eaves).</summary>
        static void EnsureSsao()
        {
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (data == null) return;
            foreach (var f in data.rendererFeatures)
                if (f is UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion) return;

            var ssao = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>();
            ssao.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(ssao, data);
            string guid; long id;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out guid, out id);
            SerializedObject so = new SerializedObject(data);
            SerializedProperty feats = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            int n = feats.arraySize;
            feats.arraySize = n + 1;
            feats.GetArrayElementAtIndex(n).objectReferenceValue = ssao;
            map.arraySize = n + 1;
            map.GetArrayElementAtIndex(n).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] SSAO render feature added.");
        }

        static void EnsureUrpAssets()
        {
            Object gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            SerializedObject so = new SerializedObject(gs);
            SerializedProperty rp = so.FindProperty("m_CustomRenderPipeline");
            if (rp == null || rp.objectReferenceValue == null)
            {
                Object urp = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/PC_RPAsset.asset");
                if (urp != null && rp != null)
                {
                    rp.objectReferenceValue = urp;
                    so.ApplyModifiedProperties();
                    Debug.Log("[Setup] URP asset atandı.");
                }
            }

            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (QualitySettings.renderPipeline == null)
                {
                    Object urp = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/PC_RPAsset.asset");
                    if (urp != null) QualitySettings.renderPipeline = urp as UnityEngine.Rendering.RenderPipelineAsset;
                }
            }
            QualitySettings.SetQualityLevel(current, false);
        }
    }
}
