// Batchmode entry points for tools/unity.sh (build, screenshot) and a home for scripted
// scene/prefab edits. Agents must change scenes, prefabs and serialized assets through editor
// code like this (run with `tools/unity.sh method Class.Method`), never by editing YAML.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SymphonyCI
{
    static string Arg(string name, string fallback = null)
    {
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
    }

    static void Log(string msg) => Debug.Log($"SymphonyCI: {msg}");

    static void Fail(string msg)
    {
        Debug.LogError($"SymphonyCI: {msg}");
        EditorApplication.Exit(1);
    }

    /// tools/unity.sh build [target]
    public static void Build()
    {
        var output = Arg("-symphonyOut", "Builds/Default");
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) { Fail("no enabled scenes in Build Settings"); return; }
        var target = EditorUserBuildSettings.activeBuildTarget;
        var path = target == BuildTarget.StandaloneOSX ? Path.Combine(output, $"{PlayerSettings.productName}.app")
                 : target == BuildTarget.StandaloneWindows64 ? Path.Combine(output, $"{PlayerSettings.productName}.exe")
                 : output;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = path,
            target = target,
            options = BuildOptions.None,
        });
        var s = report.summary;
        Log($"build {s.result} target={target} size={s.totalSize} errors={s.totalErrors} warnings={s.totalWarnings} time={s.totalTime}");
        if (s.result != BuildResult.Succeeded) Fail("build failed");
    }

    /// tools/unity.sh screenshot <scene> <out.png> [WxH]
    public static void CaptureScene()
    {
        var scenePath = Arg("-symphonyScene");
        var outPath = Arg("-symphonyOut");
        var size = (Arg("-symphonySize", "1280x720") ?? "1280x720").Split('x');
        if (string.IsNullOrEmpty(scenePath) || string.IsNullOrEmpty(outPath)) { Fail("need -symphonyScene and -symphonyOut"); return; }
        int w = int.Parse(size[0]), h = int.Parse(size[1]);

        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
#if UNITY_2022_2_OR_NEWER
        var cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
#else
        var cameras = UnityEngine.Object.FindObjectsOfType<Camera>();
#endif
        var cam = Camera.main ?? cameras.FirstOrDefault();
        if (cam == null) { Fail($"no camera in {scenePath}"); return; }

        var rt = new RenderTexture(w, h, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = prev;
        RenderTexture.active = null;

        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        Log($"captured {scenePath} -> {outPath} ({w}x{h})");
    }

    // Example scripted edit. Copy this pattern for scene/prefab changes:
    //   tools/unity.sh method SymphonyCI.ExampleAddComponentToPrefab -symphonyPrefab Assets/Prefabs/Player.prefab
    public static void ExampleAddComponentToPrefab()
    {
        var prefabPath = Arg("-symphonyPrefab");
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            if (root.GetComponent<AudioSource>() == null) root.AddComponent<AudioSource>();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Log($"updated {prefabPath}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
#endif
