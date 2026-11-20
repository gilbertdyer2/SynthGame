using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneBuildKit;

// Builds Assets/Scenes/City_Demo.unity: a run through the rooms listed in the CityKit (the
// eight lookbook areas, river to summit, plus any rooms added to the list). Each room is just
// a Room + VoxelRoom pointing at its RoomLayout; the room itself is built from the layout when
// the scene loads, so layout edits don't need a rebuild, only changes to the room list do.
// Also builds a one-room scene for trying a layout from the Room Editor.
public static class CitySceneBuilder
{
    public const string ScenePath = "Assets/Scenes/City_Demo.unity";
    public const string PlaytestPath = "Assets/Scenes/Room_Playtest.unity";
    // Far enough apart that one room's towers and backdrop never show in the next
    const float RoomSpacing = 400f;

    [MenuItem("SynthGame/City/Build City Demo Scene")]
    public static void BuildFromMenu() {
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild city demo?",
                ScenePath + " will be regenerated. Any manual edits to it will be lost.", "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build(ScenePath, null);
    }

    // tools/unity.sh method CitySceneBuilder.BuildFromCommandLine
    public static void BuildFromCommandLine() => Build(ScenePath, null);

    // A scene with only `layout` in it (the Room Editor's Playtest button)
    public static void BuildPlaytest(RoomLayout layout) => Build(PlaytestPath, layout);

    static void Build(string path, RoomLayout only) {
        var kit = AssetDatabase.LoadAssetAtPath<CityKit>(CityMockImporter.KitPath);
        if (kit == null) {
            Debug.LogError("City scene: no CityKit at " + CityMockImporter.KitPath + "; run SynthGame > City > Import Lookbook Mock first");
            return;
        }
        var layouts = new List<RoomLayout>();
        if (only != null)
            layouts.Add(only);
        else {
            foreach (RoomLayout layout in kit.runRooms) {
                if (layout != null)
                    layouts.Add(layout);
            }
        }
        if (layouts.Count == 0) {
            Debug.LogError("City scene: the CityKit's run has no rooms");
            return;
        }

        LoadAssets();
        SynthTuning tuning = EnsureTuning();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateWwiseGlobal();
        CreateMusic();

        var roomsRoot = new GameObject("Rooms").transform;
        var rooms = new List<Room>();
        for (int i = 0; i < layouts.Count; i++) {
            var go = new GameObject("Room " + (i + 1) + " - " + layouts[i].displayName);
            go.transform.SetParent(roomsRoot, false);
            go.transform.position = new Vector3(i * RoomSpacing, 0f, 0f);
            var room = go.AddComponent<Room>();
            var voxels = go.AddComponent<VoxelRoom>();
            SetField(voxels, "layout", layouts[i]);
            SetField(voxels, "kit", kit);
            if (i == layouts.Count - 1)
                SetField(voxels, "exitText", "FINISH");
            rooms.Add(room);
        }

        Vector2 start = (Vector2)rooms[0].transform.position + layouts[0].playerStart;
        GameObject player = CreatePlayer(start, tuning, out EnvelopeWeapon weapon);
        Camera camera = CreateCamera(player.transform);

        CreateHUD(weapon, only != null ? "ROOM TEST" : "MOUNTAIN CITY", new[] {
            "Defeat every wave to unlock the exit",
            "Z: zoom the view in / out",
            "K: (debug) defeat all enemies in the room",
        });

        var run = new GameObject("RunManager").AddComponent<RunManager>();
        SetField(run, "player", player.GetComponent<PlayerController>());
        SetField(run, "followCamera", camera.GetComponent<FollowCamera>());
        SetField(run, "rooms", rooms.ToArray());
        var hud = new GameObject("RunHUD").AddComponent<RunHUD>();
        SetField(hud, "run", run);
        SetField(hud, "player", player.GetComponent<PlayerController>());

        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.SaveAssets();
        Debug.Log("City scene built at " + path + " (" + layouts.Count + " rooms)");
    }
}
