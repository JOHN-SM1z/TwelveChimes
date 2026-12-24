using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.EditorTools
{
    // Phase 10: the three quality levels the player can choose (Core/PictureSettings). High is the picture as it was made; the
    // other two are copies of it with less of what costs the most, written again at every build so they never fall behind.
    public static partial class Stage1GreyboxBuilder
    {
        private const string HighPipelinePath = "Assets/Settings/PC_RPAsset.asset", HighRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string QualityDir = SettingsDir + "/Quality";
        private const string ShadeFeature = "ScreenSpaceAmbientOcclusion";

        private static void SetUpQuality()
        {
            if (!AssetDatabase.IsValidFolder(QualityDir)) AssetDatabase.CreateFolder(SettingsDir, "Quality");
            var high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighPipelinePath);
            UniversalRenderPipelineAsset medium = Cheaper(high, "Medium", so =>
            {
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
                so.FindProperty("m_ShadowCascadeCount").intValue = 2;
                so.FindProperty("m_Cascade2Split").floatValue = 0.25f;
                so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 1024;
                so.FindProperty("m_SoftShadowQuality").intValue = 1;
            });
            UniversalRenderPipelineAsset low = Cheaper(high, "Low", so =>
            {
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
                so.FindProperty("m_ShadowCascadeCount").intValue = 1;
                so.FindProperty("m_ShadowDistance").floatValue = 50f;
                so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 512;
                so.FindProperty("m_SoftShadowsSupported").boolValue = false;
                so.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = PlainRenderer();
            });

            var project = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = project.FindProperty("m_QualitySettings");
            int from = Level(levels, "High");
            if (from < 0) from = Level(levels, "PC"); // Unity's own name for it
            if (from < 0) { Debug.LogError("Quality levels: neither 'High' nor 'PC' is there (Edit > Project Settings > Quality)."); return; }
            levels.GetArrayElementAtIndex(from).FindPropertyRelative("name").stringValue = "High";
            foreach (var (name, pipeline, smaller) in new[] { ("Medium", medium, 0), ("Low", low, 1) })
            {
                int at = Level(levels, name);
                if (at < 0)
                {
                    levels.InsertArrayElementAtIndex(from); // a copy of High, right behind it
                    at = from + 1;
                    levels.GetArrayElementAtIndex(at).FindPropertyRelative("name").stringValue = name;
                    if (at < levels.arraySize - 1) levels.MoveArrayElement(at, levels.arraySize - 1);
                    at = levels.arraySize - 1;
                }
                SerializedProperty level = levels.GetArrayElementAtIndex(at);
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = pipeline;
                level.FindPropertyRelative("globalTextureMipmapLimit").intValue = smaller; // half as big pictures on the walls and dresses
                level.FindPropertyRelative("realtimeReflectionProbes").boolValue = true;   // or glass shows Unity's blue sky
            }
            project.ApplyModifiedPropertiesWithoutUndo();
        }

        private static int Level(SerializedProperty levels, string name)
        {
            for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name) return i;
            return -1;
        }

        private static UniversalRenderPipelineAsset Cheaper(UniversalRenderPipelineAsset high, string name, System.Action<SerializedObject> change)
        {
            string path = $"{QualityDir}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                AssetDatabase.CopyAsset(HighPipelinePath, path);
                asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            }
            else EditorUtility.CopySerialized(high, asset);
            asset.name = name;
            var so = new SerializedObject(asset);
            change(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // Low: without the soft shade in corners.
        private static ScriptableRendererData PlainRenderer()
        {
            string path = QualityDir + "/LowRenderer.asset";
            if (AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path) == null) AssetDatabase.CopyAsset(HighRendererPath, path);
            var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures.Where(f => f != null && f.name == ShadeFeature)) feature.SetActive(false);
            EditorUtility.SetDirty(renderer);
            return renderer;
        }
    }
}
