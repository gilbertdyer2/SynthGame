using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneBuildKit;

// Builds Assets/Scenes/City_Demo.unity: a run through the rooms listed in the CityKit (the
// eight lookbook areas, river to summit, plus any rooms added to the list), and the generated city
// (RunManager.StartGenerated builds a stretch at runtime from the launch menu's City run). Each room is just
// a Room + VoxelRoom pointing at its RoomLayout; the room itself is built from the layout when
// the scene loads, so layout edits don't need a rebuild, only changes to the room list do.
// Also builds a one-room scene for trying a layout from the Room Editor. The city demo opens
// on a launch menu: the run, or a training room (open floor, dummies) outside the run.
public static class CitySceneBuilder
{
    public const string ScenePath = "Assets/Scenes/City_Demo.unity";
    public const string PlaytestPath = "Assets/Scenes/Room_Playtest.unity";
    // Far enough apart that one room's towers and backdrop never show in the next
    const float RoomSpacing = 400f;
    public const string TrainingLayoutPath = "Assets/Game/City/Rooms/Training.asset";
    // Takes its look and blocks from this lookbook room
    const string TrainingTemplate = "Assets/Game/City/Rooms/07_DawnConcourse.asset";
    static readonly Vector2 TrainingHalfSize = new Vector2(14f, 9f);
    static readonly Vector2 TrainingStart = new Vector2(-9f, 0f);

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

        Room training = null;
        if (only == null) {
            RoomLayout trainingLayout = EnsureTrainingLayout(kit);
            var go = new GameObject("Training Room");
            go.transform.SetParent(roomsRoot, false);
            go.transform.position = new Vector3(-RoomSpacing, 0f, 0f);
            training = go.AddComponent<Room>();
            var voxels = go.AddComponent<VoxelRoom>();
            SetField(voxels, "layout", trainingLayout);
            SetField(voxels, "kit", kit);
            CreateTrainingDummies((Vector2)go.transform.position);
        }

        Vector2 start = (Vector2)rooms[0].transform.position + layouts[0].playerStart;
        GameObject player = CreatePlayer(start, tuning, out EnvelopeWeapon weapon);
        Camera camera = CreateCamera(player.transform);

        CreateHUD(weapon, only != null ? "ROOM TEST" : "THE LAST HUB", new[] {
            "City run: walk into a room to start its fight; red veils seal it until it is cleared",
            "Z: zoom the view in / out",
            "T / Y: cycle time of day / weather (or Esc > time, weather)",
            "K: (debug) defeat all enemies in the room",
            "M: launch menu (city run, its settings, lookbook rooms, training room)",
        });
        new GameObject("Atmosphere").AddComponent<Atmosphere>();

        var run = new GameObject("RunManager").AddComponent<RunManager>();
        SetField(run, "player", player.GetComponent<PlayerController>());
        SetField(run, "followCamera", camera.GetComponent<FollowCamera>());
        SetField(run, "rooms", rooms.ToArray());
        if (training != null) {
            SetField(run, "trainingRoom", training);
            var menu = new GameObject("Launch Menu").AddComponent<LaunchMenu>();
            SetField(menu, "run", run);
            SetField(menu, "playerInput", player.GetComponent<SynthPlayerInput>());
        }
        var hud = new GameObject("RunHUD").AddComponent<RunHUD>();
        SetField(hud, "run", run);
        SetField(hud, "player", player.GetComponent<PlayerController>());

        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.SaveAssets();
        Debug.Log("City scene built at " + path + " (" + layouts.Count + " rooms)");
    }

    // ---------------------------------------------------------------- training room

    // An open walled floor with the template room's look; rewritten on every build
    static RoomLayout EnsureTrainingLayout(CityKit kit) {
        var template = AssetDatabase.LoadAssetAtPath<RoomLayout>(TrainingTemplate);
        if (template == null && kit.runRooms.Count > 0)
            template = kit.runRooms[0];
        var layout = AssetDatabase.LoadAssetAtPath<RoomLayout>(TrainingLayoutPath);
        if (layout == null) {
            layout = ScriptableObject.CreateInstance<RoomLayout>();
            AssetDatabase.CreateAsset(layout, TrainingLayoutPath);
        }

        int floorBlock = 1, wallBlock = 1;
        if (template != null) {
            VoxelGrid source = template.LoadGrid();
            floorBlock = MostCommonBlock(source, -1, -1, floorBlock);
            wallBlock = MostCommonBlock(source, 0, 3, floorBlock);
            layout.look = JsonUtility.FromJson<TierLook>(JsonUtility.ToJson(template.look));
            layout.tier = template.tier;
        }

        int hx = Mathf.RoundToInt(TrainingHalfSize.x / VoxelGrid.Size), hy = Mathf.RoundToInt(TrainingHalfSize.y / VoxelGrid.Size);
        var grid = new VoxelGrid();
        grid.Fill(new Vector3Int(-hx - 1, -hy - 1, -1), new Vector3Int(hx + 1, hy + 1, 0), VoxelGrid.Make(floorBlock));
        ushort wall = VoxelGrid.Make(wallBlock);
        grid.Fill(new Vector3Int(-hx - 1, -hy - 1, 0), new Vector3Int(hx + 1, -hy, 3), wall);
        grid.Fill(new Vector3Int(-hx - 1, hy, 0), new Vector3Int(hx + 1, hy + 1, 3), wall);
        grid.Fill(new Vector3Int(-hx - 1, -hy, 0), new Vector3Int(-hx, hy, 3), wall);
        grid.Fill(new Vector3Int(hx, -hy, 0), new Vector3Int(hx + 1, hy, 3), wall);
        layout.SaveGrid(grid);

        layout.displayName = "Training Room";
        layout.boxes.Clear();
        layout.props.Clear();
        layout.wires.Clear();
        layout.spawns.Clear();
        layout.lights.Clear();
        layout.lights.Add(new RoomLayout.PointLight { position = new Vector3(-6f, 0f, 3f), intensity = 1.4f, radius = 6f });
        layout.lights.Add(new RoomLayout.PointLight { position = new Vector3(6f, 0f, 3f), intensity = 1.4f, radius = 6f });
        layout.playerStart = TrainingStart;
        layout.noExit = true;
        EditorUtility.SetDirty(layout);
        AssetDatabase.SaveAssets();
        return layout;
    }

    static int MostCommonBlock(VoxelGrid grid, int zFrom, int zTo, int fallback) {
        var counts = new Dictionary<int, int>();
        for (int x = grid.Min.x; x < grid.Max.x; x++) {
            for (int y = grid.Min.y; y < grid.Max.y; y++) {
                for (int z = zFrom; z <= zTo; z++) {
                    int block = grid.Block(x, y, z);
                    if (block != 0)
                        counts[block] = counts.TryGetValue(block, out int n) ? n + 1 : 1;
                }
            }
        }
        int best = fallback, bestCount = 0;
        foreach (var pair in counts) {
            if (pair.Value > bestCount) {
                best = pair.Key;
                bestCount = pair.Value;
            }
        }
        return best;
    }

    // Dummies at set distances from the start, a pack to try spread and pools on, and a row for pierce
    static void CreateTrainingDummies(Vector2 roomOrigin) {
        var root = new GameObject("Training Dummies").transform;
        Vector2 start = roomOrigin + TrainingStart;
        CreateDummy("Dummy (4 m)", start + Polar(4f, 0f), new Vector2(1f, 1.4f), "4 m", root);
        CreateDummy("Dummy (7 m)", start + Polar(7f, 20f), new Vector2(1f, 1.4f), "7 m", root);
        CreateDummy("Dummy (9 m)", start + Polar(9f, -20f), new Vector2(1f, 1.4f), "9 m", root);
        Vector2 pack = roomOrigin + new Vector2(5f, 0.5f);
        for (int i = 0; i < 6; i++)
            CreateDummy("Pack Dummy " + (i + 1), pack + Polar(i == 0 ? 0f : 1.6f, i * 72f), new Vector2(0.8f, 1.1f), i == 0 ? "pack" : "", root);
        for (int i = 0; i < 4; i++)
            CreateDummy("Row Dummy " + (i + 1), roomOrigin + new Vector2(-3f + i * 1.5f, 6f), new Vector2(0.7f, 1f), i == 1 ? "pierce row" : "", root);
    }
}
