using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Creates the URP pipeline + renderer assets and makes them the project's render pipeline,
// so the rendering setup lives in code (agents can't hand-edit ProjectSettings or .asset files).
// Settings favour a crisp, cheap look: no HDR, no MSAA, one soft-shadow cascade.
public static class RenderSetup
{
    const string Folder = "Assets/Game/Data/Rendering";
    const string PipelinePath = Folder + "/URP_Pipeline.asset";
    const string RendererPath = Folder + "/URP_Renderer.asset";

    [MenuItem("SynthGame/Apply Render Setup (URP)")]
    public static void ApplyFromMenu() => Apply();

    // tools/unity.sh method RenderSetup.ApplyFromCommandLine
    public static void ApplyFromCommandLine() => Apply();

    static void Apply() {
        Directory.CreateDirectory(Folder);

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (rendererData == null) {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, RendererPath);
            ResourceReloader.ReloadAllNullIn(rendererData, UniversalRenderPipelineAsset.packagePath);
            EditorUtility.SetDirty(rendererData);
        }

        // Post-processing data (needed later for stylised effects: bloom, colour grading…)
        if (rendererData.postProcessData == null) {
            rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(rendererData);
        }

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null) {
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }

        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_SupportsHDR").boolValue = false;
        serialized.FindProperty("m_MSAA").intValue = 1;
        serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        // The camera sits 60 m back from the ground it frames and city rooms have tall towers
        serialized.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
        serialized.FindProperty("m_ShadowDistance").floatValue = 170f;
        serialized.FindProperty("m_ShadowCascadeCount").intValue = 1;
        serialized.FindProperty("m_SoftShadowsSupported").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);

        // Quality levels have no pipeline override, so they all use this default
        GraphicsSettings.defaultRenderPipeline = pipeline;

        AssetDatabase.SaveAssets();
        Debug.Log("Render setup: URP pipeline assigned (" + PipelinePath + ")");
    }
}
