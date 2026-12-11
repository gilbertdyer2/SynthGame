#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor tools for the tutorial: stills of each of its rooms (for looking at layouts without
// playing) and the far city backdrop as PNGs.
public static class TutorialTools
{
    const string ScenePath = "Assets/Scenes/City_Demo.unity";

    static string Arg(string name, string fallback = null) {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
    }

    // tools/unity.sh screenshot-style run without a scene argument:
    //   Unity -executeMethod TutorialTools.CaptureRooms -tutorialOut <folder> [-tutorialTime dusk] [-tutorialTall 560] [-tutorialRooms 0,4]
    // Writes room0.png .. room8.png: each room of the tutorial framed from above its middle, wider
    // than the game's view so the whole room and what stands round it shows.
    [MenuItem("SynthGame/Tutorial/Capture Room Stills")]
    public static void CaptureRooms() {
        string folder = Arg("-tutorialOut", "Logs/tutorial-stills");
        int tall = int.Parse(Arg("-tutorialTall", "560"));
        string only = Arg("-tutorialRooms");
        Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Camera cam = Camera.main;
        var pixelView = cam.GetComponent<PixelView>();
        typeof(PixelView).GetField("wideHeight", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pixelView, tall);
        cam.farClipPlane = 400f;

        StretchSettings settings = TutorialStretch.Settings();
        string time = Arg("-tutorialTime");
        if (!string.IsNullOrEmpty(time)) settings.time = time;
        Stretch stretch = StretchGenerator.Generate(settings, RoomCatalog.Default, TutorialStretch.Seed);
        StretchWorld world = StretchWorld.Build(stretch, new Vector3(0f, 1600f, 0f));
        TutorialSet set = TutorialSet.Build(world);
        foreach (string note in stretch.notes) Debug.Log("SymphonyCI: tutorial note: " + note);
        for (int n = 0; n < stretch.chain.Count; n++) {
            if (only != null && !only.Split(',').Contains(n.ToString())) continue;
            StretchRoom room = stretch.rooms[stretch.chain[n]];
            Vector2 focus = world.ToGround(room.Rect.Cx, room.Rect.Cy);
            world.Preview(focus, room.z);
            if (room.indoor) world.PreviewOpen(room.index);
            cam.transform.position = new Vector3(focus.x, focus.y, -room.z) - View.CameraForward * 120f;
            UnityEngine.Rendering.SortingGroup.UpdateAllSortingGroups();
            Texture2D tex = pixelView.Capture(1280, 720);
            File.WriteAllBytes(Path.Combine(folder, "room" + n + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log($"SymphonyCI: tutorial room {n} {room.type} [{room.x0:0.0},{room.y0:0.0}..{room.x1:0.0},{room.y1:0.0}] z{room.z:0.0} axis {room.axis} open " +
                      string.Join(",", room.open.Select(o => $"{o.edge}:{o.a0:0.0}-{o.a1:0.0}")) + " | " + room.feature);
        }
        Debug.Log($"SymphonyCI: tutorial: {stretch.rooms.Count} rooms, {stretch.props.Count} props, {stretch.doors.Count} doors, {stretch.spawns.Count} spawns");
    }

    // tools/unity.sh method TutorialTools.FarCityPng -tutorialOut <folder>: the far city backdrop
    // at every time of day, as PNGs (to look at the painter's work on its own)
    public static void FarCityPng() {
        string[] args = System.Environment.GetCommandLineArgs();
        string folder = "Logs/far";
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-tutorialOut") folder = args[i + 1];
        }
        System.IO.Directory.CreateDirectory(folder);
        var go = new GameObject("Far City (png)");
        FarCity far = FarCity.Create(go.transform, CityKit.Default);
        foreach (string time in new[] { "morning", "dusk", "night", "overcast" }) {
            far.Paint(time);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "far-" + time + ".png"), far.Texture.EncodeToPNG());
        }
        UnityEngine.Object.DestroyImmediate(go);
        Debug.Log("SymphonyCI: far city written to " + folder);
    }
}
#endif
