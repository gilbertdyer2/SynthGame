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

    /// tools/unity.sh screenshot <scene> <out.png> [WxH] [-symphonyRoom N] [-symphonyOffset x,y] [-symphonyZoom 1] [-symphonyEnemies list]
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

        // Sorting groups are normally refreshed by the player loop; do it before rendering
        UnityEngine.Rendering.SortingGroup.UpdateAllSortingGroups();

        // -symphonyRoom N frames the Nth city room instead of the scene's start
        var roomIndex = int.Parse(Arg("-symphonyRoom", "-1"));

        // -symphonyStretch "seed[:area[:flow[:open[:time[:weather]]]]]" builds a generated city stretch and
        // frames its room N (-symphonyRoom); open = an indoor room or alley id (1000 + connector) shown
        // cut away (empty = none); time / weather override the area's (e.g. 4:terraces:fork::night:rain)
        // -symphonyTutorial "[time[:weather]]" builds the tutorial's stretch and frames its Nth room in walking
        // order (-symphonyRoom); -symphonyOpen N shows that indoor room cut away
        var tutorialArg = Arg("-symphonyTutorial");
        if (tutorialArg != null)
        {
            var f = tutorialArg.Split(':');
            var settings = TutorialStretch.Settings();
            if (f.Length > 0 && f[0].Length > 0 && f[0] != "1") settings.time = f[0];
            if (f.Length > 1) settings.weather = f[1];
            var stretch = StretchGenerator.Generate(settings, RoomCatalog.Default, TutorialStretch.Seed);
            var world = StretchWorld.Build(stretch, new Vector3(0f, 1600f, 0f));
            var room = stretch.rooms[stretch.chain[Mathf.Clamp(roomIndex, 0, stretch.chain.Count - 1)]];
            Vector2 focus = world.ToGround(room.Rect.Cx, room.Rect.Cy);
            var shift = Arg("-symphonyOffset");
            if (shift != null) { var o = shift.Split(','); focus += new Vector2(float.Parse(o[0]), float.Parse(o[1])); }
            world.Preview(focus, room.z);
            if (room.indoor) world.PreviewOpen(room.index);
            cam.transform.position = new Vector3(focus.x, focus.y, -room.z) - View.CameraForward * 60f;
            Log($"tutorial: framed {room.type} (room {room.index}, z {room.z:0.0}); " + string.Join(" | ", stretch.chain.Select(i => stretch.rooms[i]).Select(r =>
                $"{r.type} [{r.x0:0.0},{r.y0:0.0}..{r.x1:0.0},{r.y1:0.0}] z{r.z:0.0} axis {r.axis} open " + string.Join(",", r.open.Select(o => $"{o.edge}:{o.a0:0.0}-{o.a1:0.0}")))));
            foreach (var note in stretch.notes) Log("tutorial note: " + note);
            Log($"tutorial: {stretch.props.Count} props, {stretch.doors.Count} doors, {stretch.spawns.Count} spawns");
            roomIndex = -1;
        }
        var stretchArg = Arg("-symphonyStretch");
        if (stretchArg != null)
        {
            var f = stretchArg.Split(':');
            var settings = new StretchSettings { seed = int.Parse(f[0]), area = f.Length > 1 ? f[1] : "low", flow = f.Length > 2 ? f[2] : "breathing",
                time = f.Length > 4 ? f[4] : "", weather = f.Length > 5 ? f[5] : "" };
            var stretch = StretchGenerator.Generate(settings);
            var world = StretchWorld.Build(stretch, new Vector3(0f, 1600f, 0f));
            var room = stretch.rooms[Mathf.Clamp(roomIndex, 0, stretch.rooms.Count - 1)];
            Vector2 focus = world.ToGround(room.Rect.Cx, room.Rect.Cy);
            var shift = Arg("-symphonyOffset");
            if (shift != null) { var o = shift.Split(','); focus += new Vector2(float.Parse(o[0]), float.Parse(o[1])); }
            world.Preview(focus, room.z);
            if (f.Length > 3 && f[3].Length > 0) world.PreviewOpen(int.Parse(f[3]));
            cam.transform.position = new Vector3(focus.x, focus.y, -room.z) - View.CameraForward * 60f;
            Log($"stretch seed {settings.seed} {settings.area} {settings.flow}: {stretch.rooms.Count} rooms, framed room {room.index} ({room.type}, z {room.z:0.0}); " +
                string.Join(", ", stretch.rooms.Select(r => r.index + ":" + r.type)));
            roomIndex = -1;
        }
        var rooms = UnityEngine.Object.FindObjectsOfType<VoxelRoom>().OrderBy(r => r.transform.position.x).ToArray();
        if (roomIndex >= 0 && roomIndex < rooms.Length)
        {
            var room = rooms[roomIndex];
            room.Activate();
            var focus = (Vector2)room.transform.position + room.Layout.playerStart;
            var shift = Arg("-symphonyOffset");
            if (shift != null) { var o = shift.Split(','); focus += new Vector2(float.Parse(o[0]), float.Parse(o[1])); }
            cam.transform.position = (Vector3)focus - View.CameraForward * 60f;
        }

        // -symphonyEnemies "Grunt:-5:0,Stomper:2:0:20:2,Player:-2:0" stands enemy prefabs (and
        // optionally the scene's player) round the framed point for a look at the models:
        // name : metres right on screen : metres up on screen [: degrees turned [: damage stage]]
        var lineup = Arg("-symphonyEnemies");
        if (lineup != null)
        {
            CityLighting.ApplyFallback();
            Vector2 centre = View.GroundPoint(new Ray(cam.transform.position, cam.transform.forward));
            foreach (var entry in lineup.Split(','))
            {
                var f = entry.Split(':');
                Vector2 at = centre + View.ScreenRight2D * float.Parse(f[1]) + View.ScreenUp2D * float.Parse(f[2]);
                // Facing the camera and a little to screen-right, as on the concept sheet
                float turn = f.Length > 3 ? float.Parse(f[3]) : 0f;
                Vector2 facing = Quaternion.Euler(0f, 0f, turn) * (View.ScreenRight2D * 0.39f - View.ScreenUp2D * 0.92f);
                if (f[0] == "Player")
                {
                    var player = GameObject.Find("Player");
                    if (player != null) player.transform.position = at;
                    var playerRig = player != null ? player.GetComponent<ActorRig>() : null;
                    if (playerRig != null) playerRig.PoseInEditor(facing, 0);
                    continue;
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyPrefabBuilder.PrefabFolder}/{f[0]}.prefab");
                if (prefab == null) { Fail($"no enemy prefab {f[0]}"); return; }
                var enemy = UnityEngine.Object.Instantiate(prefab, at, Quaternion.identity);
                enemy.GetComponent<ActorRig>().PoseInEditor(facing, f.Length > 4 ? int.Parse(f[4]) : 0);
            }
        }

        Texture2D tex;
        var pixelView = cam.GetComponent<PixelView>();
        if (pixelView != null && pixelView.isActiveAndEnabled)
        {
            // The pixel view composes its own frame (low-res world, upscale, overlay)
            if (Arg("-symphonyZoom") != null) pixelView.Zoomed = true;
            tex = pixelView.Capture(w, h);
        }
        else
        {
            var rt = new RenderTexture(w, h, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            // URP's first frame after opening a scene renders before lights and material data
            // are uploaded (flat ambient, no albedo); render once to warm up, then capture
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            rt.Release();
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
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
