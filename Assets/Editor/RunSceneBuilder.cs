using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneBuildKit;
using Object = UnityEngine.Object;

// Builds the enemy prefabs (EnemyPrefabBuilder) and Assets/Scenes/Run_Demo.unity: a lobby with
// a warm-up dummy, then 7 linear combat rooms. Each room's exit unlocks once all its waves are
// defeated. Difficulty ramps through enemy variety, count, wave count and layout.
// Room layouts and waves are defined in Rooms() below; spawns can also be edited on each
// Room component afterwards (select a room to see its spawn points).
public static class RunSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Run_Demo.unity";
    const string PrefabFolder = EnemyPrefabBuilder.PrefabFolder;
    // Cornet swarmers come in packs: each G() below is this many of them round the point
    public const int SwarmSize = 3;
    static readonly Vector2[] SwarmOffsets = { Vector2.zero, new Vector2(0.9f, 0.6f), new Vector2(0.9f, -0.6f), new Vector2(-0.3f, 1.1f), new Vector2(-0.3f, -1.1f) };
    const float RoomSpacing = 70f;
    const float WallThickness = 1f;
    const float DoorWidth = 2.4f;

    class RoomSpec
    {
        public string name;
        public Vector2 size;
        public Color floor;
        // x, y = centre (room-local), width, height
        public Rect[] obstacles = new Rect[0];
        public List<(EnemyKind kind, Vector2 position)[]> waves = new List<(EnemyKind, Vector2)[]>();
    }

    static readonly Dictionary<EnemyKind, GameObject> prefabs = new Dictionary<EnemyKind, GameObject>();

    [MenuItem("SynthGame/Build Run Demo Scene (7 rooms)")]
    public static void BuildFromMenu() {
        if ((File.Exists(ScenePath) || Directory.Exists(PrefabFolder)) &&
            !EditorUtility.DisplayDialog("Rebuild run demo?",
                                         ScenePath + " and the enemy prefabs in " + PrefabFolder +
                                         " will be regenerated. Any manual edits to them will be lost.",
                                         "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build();
    }

    // Unity -batchmode -executeMethod RunSceneBuilder.BuildFromCommandLine -quit
    public static void BuildFromCommandLine() {
        Build();
    }

    static void Build() {
        LoadAssets();
        SynthTuning tuning = EnsureTuning();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildEnemyPrefabs();

        CreateWwiseGlobal();
        CreateMusic();
        List<RoomSpec> specs = Rooms();
        var roomsRoot = new GameObject("Rooms").transform;
        var rooms = new List<Room>();
        for (int i = 0; i < specs.Count; i++)
            rooms.Add(BuildRoom(i, specs[i], i == specs.Count - 1, roomsRoot));
        DecorateLobby(rooms[0]);

        GameObject player = CreatePlayer(rooms[0].EntryPosition, tuning, out EnvelopeWeapon weapon);
        Camera camera = CreateCamera(player.transform);

        CreateHUD(weapon, "SYNTH RUN", new[] {
            "Defeat every wave to unlock the exit",
            "K: (debug) defeat all enemies in the room",
        });

        var run = new GameObject("RunManager").AddComponent<RunManager>();
        SetField(run, "player", player.GetComponent<PlayerController>());
        SetField(run, "followCamera", camera.GetComponent<FollowCamera>());
        SetField(run, "rooms", rooms.ToArray());
        var hud = new GameObject("RunHUD").AddComponent<RunHUD>();
        SetField(hud, "run", run);
        SetField(hud, "player", player.GetComponent<PlayerController>());

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Run demo built at " + ScenePath);
    }

    // ---------------------------------------------------------------- room data

    // F = nyatiti flyer, St = sousaphone stomper, G = a pack of cornet swarmers,
    // Sh = bassoon shooter, Mb = the trombone mech (miniboss)
    static (EnemyKind, Vector2) F(float x, float y) => (EnemyKind.Flyer, new Vector2(x, y));
    static (EnemyKind, Vector2) St(float x, float y) => (EnemyKind.Stomper, new Vector2(x, y));
    static (EnemyKind, Vector2) G(float x, float y) => (EnemyKind.Grunt, new Vector2(x, y));
    static (EnemyKind, Vector2) Sh(float x, float y) => (EnemyKind.Shooter, new Vector2(x, y));
    static (EnemyKind, Vector2) Mb(float x, float y) => (EnemyKind.Mech, new Vector2(x, y));
    static Rect Block(float x, float y, float width, float height) => new Rect(x, y, width, height);

    // Enemy HP: flyer 40, shooter 60, cornet pack 3 x 34, stomper 260, mech 700 (weapons do
    // ~45 DPS; the numbers are in EnemyPrefabBuilder).
    // Total HP per room: 408, 466, 566, 904, 1170, 1428, 2574.
    static List<RoomSpec> Rooms() {
        return new List<RoomSpec> {
            new RoomSpec {
                name = "Lobby", size = new Vector2(18f, 12f), floor = new Color(0.07f, 0.09f, 0.1f),
            },
            new RoomSpec {
                // Grunts only: learn the melee telegraph
                name = "Open Floor", size = new Vector2(22f, 14f), floor = new Color(0.07f, 0.08f, 0.12f),
                waves = {
                    new[] { G(5f, 2.5f), G(5f, -2.5f) },
                    new[] { G(7f, 3f), G(7f, -3f) },
                },
            },
            new RoomSpec {
                // Flyers join; pillars to break their dash lines
                name = "Pillars", size = new Vector2(24f, 16f), floor = new Color(0.07f, 0.09f, 0.12f),
                obstacles = new[] { Block(-4f, 3.5f, 1.6f, 1.6f), Block(-4f, -3.5f, 1.6f, 1.6f), Block(4f, 3.5f, 1.6f, 1.6f), Block(4f, -3.5f, 1.6f, 1.6f) },
                waves = {
                    new[] { G(7f, 0f), F(6f, 5f), F(6f, -5f) },
                    new[] { G(9f, 3f), G(9f, -3f), F(1f, 6f), F(1f, -6f) },
                },
            },
            new RoomSpec {
                // Shooters join; low walls give cover from bullets (and block notes too)
                name = "Cover", size = new Vector2(26f, 16f), floor = new Color(0.08f, 0.09f, 0.11f),
                obstacles = new[] { Block(-1f, 3.5f, 4f, 0.8f), Block(-1f, -3.5f, 4f, 0.8f), Block(5f, 0f, 1f, 3f) },
                waves = {
                    new[] { Sh(10f, 4f), Sh(10f, -4f), G(2f, 0f) },
                    new[] { Sh(11f, 0f), G(8f, 5.5f), G(8f, -5.5f), F(1f, 6.2f), F(1f, -6.2f) },
                },
            },
            new RoomSpec {
                // Stompers join; a long hall split by pillars
                name = "Long Hall", size = new Vector2(32f, 12f), floor = new Color(0.09f, 0.08f, 0.11f),
                obstacles = new[] { Block(-6f, 0f, 1.2f, 1.2f), Block(0f, 0f, 1.2f, 1.2f), Block(6f, 0f, 1.2f, 1.2f) },
                waves = {
                    new[] { St(10f, 0f), G(7f, 3.5f), G(7f, -3.5f) },
                    new[] { St(13f, 2.5f), Sh(14f, -3.5f), F(3f, 4f), F(3f, -4f), F(10f, 4f) },
                },
            },
            new RoomSpec {
                // Plus-shaped arena (solid corners), three waves of everything
                name = "Crossroads", size = new Vector2(26f, 20f), floor = new Color(0.1f, 0.08f, 0.1f),
                obstacles = new[] { Block(-10f, 7.5f, 6f, 5f), Block(-10f, -7.5f, 6f, 5f), Block(10f, 7.5f, 6f, 5f), Block(10f, -7.5f, 6f, 5f) },
                waves = {
                    new[] { G(4f, 3f), G(4f, -3f), G(8f, 0f), Sh(0f, 8f), Sh(0f, -8f) },
                    new[] { F(5.5f, 6f), F(5.5f, -6f), F(-2f, 7f), F(-2f, -7f), Sh(10f, 3f), Sh(10f, -3f) },
                    new[] { St(8f, 0f), G(2f, 6f), G(2f, -6f) },
                },
            },
            new RoomSpec {
                // A ring around a central block: enemies come at you from both sides
                name = "Ring", size = new Vector2(28f, 20f), floor = new Color(0.11f, 0.07f, 0.09f),
                obstacles = new[] { Block(1f, 0f, 6f, 4f), Block(-6f, 5f, 1.2f, 1.2f), Block(-6f, -5f, 1.2f, 1.2f), Block(8f, 5f, 1.2f, 1.2f), Block(8f, -5f, 1.2f, 1.2f) },
                waves = {
                    new[] { St(10f, 0f), St(1f, 6.5f), Sh(11f, 7f), Sh(11f, -7f) },
                    new[] { F(0f, -6.5f), F(4f, 7.5f), F(4f, -7.5f), F(-3f, 7.5f), F(-3f, -7.5f), G(10f, 3f), G(10f, -3f) },
                    new[] { Sh(12f, 5f), Sh(12f, -5f), Sh(1f, -7.5f), G(6f, 3f), G(6f, -3f) },
                },
            },
            new RoomSpec {
                // Final arena: big, scattered pillars, a large last wave
                name = "Arena", size = new Vector2(30f, 22f), floor = new Color(0.12f, 0.06f, 0.07f),
                obstacles = new[] {
                    Block(-5f, 5f, 1.4f, 1.4f), Block(-5f, -5f, 1.4f, 1.4f), Block(3f, 6f, 1.4f, 1.4f), Block(3f, -6f, 1.4f, 1.4f),
                    Block(3f, 0f, 1.4f, 1.4f), Block(9f, 3f, 1.4f, 1.4f), Block(9f, -3f, 1.4f, 1.4f),
                },
                waves = {
                    new[] { G(7f, 0f), G(0f, 3f), G(0f, -3f), G(12f, 6f), F(12f, -6f), F(6f, 8f), F(6f, -8f) },
                    new[] { St(12f, 0f), St(0f, 8f), Sh(13f, 8f), Sh(13f, -8f), Sh(-2f, -8f) },
                    new[] {
                        Mb(12f, 0f), G(7f, 6f), G(7f, -6f), G(0f, 0f),
                        Sh(13f, 9f), Sh(13f, -9f), Sh(-6f, 0f),
                        F(8f, 9f), F(8f, -9f), F(-3f, 9f), F(-3f, -9f),
                    },
                },
            },
        };
    }

    // ---------------------------------------------------------------- rooms

    static Room BuildRoom(int index, RoomSpec spec, bool last, Transform parent) {
        Vector2 origin = new Vector2(index * RoomSpacing, 0f);
        Vector2 half = spec.size * 0.5f;
        var root = new GameObject(index == 0 ? "Room 0 - Lobby" : "Room " + index + " - " + spec.name);
        root.transform.SetParent(parent, false);
        root.transform.position = origin;
        var room = root.AddComponent<Room>();

        var geometry = new GameObject("Geometry").transform;
        geometry.SetParent(root.transform, false);
        CreateFloor("Floor", origin, spec.size, spec.floor, geometry);

        Color wallColor = new Color(0.22f, 0.22f, 0.3f);
        float t = WallThickness;
        CreateWall("Wall N", origin + new Vector2(0f, half.y + t * 0.5f), new Vector2(spec.size.x + t * 2f, t), wallColor, geometry);
        CreateWall("Wall S", origin + new Vector2(0f, -half.y - t * 0.5f), new Vector2(spec.size.x + t * 2f, t), wallColor, geometry);
        CreateWall("Wall W", origin + new Vector2(-half.x - t * 0.5f, 0f), new Vector2(t, spec.size.y), wallColor, geometry);
        float segment = half.y - DoorWidth * 0.5f;
        CreateWall("Wall E (upper)", origin + new Vector2(half.x + t * 0.5f, DoorWidth * 0.5f + segment * 0.5f), new Vector2(t, segment), wallColor, geometry);
        CreateWall("Wall E (lower)", origin + new Vector2(half.x + t * 0.5f, -DoorWidth * 0.5f - segment * 0.5f), new Vector2(t, segment), wallColor, geometry);
        CreateWall("Door Backstop", origin + new Vector2(half.x + t * 1.5f, 0f), new Vector2(t, DoorWidth + t * 2f), wallColor, geometry);

        Color obstacleColor = new Color(0.26f, 0.25f, 0.34f);
        for (int i = 0; i < spec.obstacles.Length; i++) {
            Rect block = spec.obstacles[i];
            CreateWall("Obstacle " + (i + 1), origin + block.position, block.size, obstacleColor, geometry, ObstacleHeight);
        }

        RoomDoor door = BuildDoor(origin + new Vector2(half.x + t * 0.5f, 0f), last, root.transform);

        var entry = new GameObject("Entry").transform;
        entry.SetParent(root.transform, false);
        entry.position = origin + new Vector2(-half.x + 2f, 0f);

        string title = index == 0 ? "LOBBY" : index + " · " + spec.name.ToUpper();
        CreateLabel("Room Title", origin + new Vector2(-half.x + 2.2f, half.y - 1f), title, 4f, new Color(1f, 1f, 1f, 0.12f), root.transform);

        SetField(room, "displayName", spec.name);
        SetField(room, "size", spec.size);
        SetField(room, "entryPoint", entry);
        SetField(room, "exitDoor", door);
        SetWaves(room, spec);
        return room;
    }

    static RoomDoor BuildDoor(Vector2 position, bool finish, Transform parent) {
        var go = new GameObject("Exit Door");
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        var blocker = go.AddComponent<BoxCollider2D>();
        blocker.size = new Vector2(WallThickness, DoorWidth);
        var trigger = go.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(WallThickness * 0.8f, DoorWidth);

        // A slightly lower block than the walls, tinted by RoomDoor (locked / open)
        var visual = CreateBlock("Visual", go.transform, Vector3.zero, new Vector3(WallThickness * 0.9f, DoorWidth, WallHeight * 0.8f), LitMaterial(Color.white));
        // The sign stands above the door, facing the camera
        TextMeshPro label = CreateLabel("Label", position, "LOCKED", 2.4f, new Color(1f, 1f, 1f, 0.8f), go.transform);
        label.transform.position = View.Lift(position + new Vector2(-1.2f, 0f), 0f) + View.ScreenUp(WallHeight + 0.6f);
        View.Stand(label.transform);

        var door = go.AddComponent<RoomDoor>();
        SetField(door, "blocker", blocker);
        SetField(door, "visual", visual.GetComponent<MeshRenderer>());
        SetField(door, "label", label);
        if (finish)
            SetField(door, "openText", "FINISH");
        return door;
    }

    static void SetWaves(Room room, RoomSpec spec) {
        var serialized = new SerializedObject(room);
        var waves = serialized.FindProperty("waves");
        waves.arraySize = spec.waves.Count;
        for (int w = 0; w < spec.waves.Count; w++) {
            var spawns = waves.GetArrayElementAtIndex(w).FindPropertyRelative("spawns");
            // Swarmers are entered as one point and spawn as a pack round it
            var entries = new List<(EnemyKind kind, Vector2 position)>();
            foreach (var entry in spec.waves[w]) {
                int count = entry.kind == EnemyKind.Grunt ? SwarmSize : 1;
                for (int k = 0; k < count; k++)
                    entries.Add((entry.kind, entry.position + SwarmOffsets[k % SwarmOffsets.Length]));
            }
            spawns.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++) {
                var element = spawns.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("prefab").objectReferenceValue = prefabs[entries[i].kind];
                element.FindPropertyRelative("position").vector2Value = entries[i].position;
            }
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void DecorateLobby(Room lobby) {
        Vector2 origin = lobby.transform.position;
        CreateDummy("Warm-up Dummy", origin + new Vector2(4f, 2.2f), new Vector2(1f, 1.4f), "warm-up", lobby.transform);
        CreateLabel("Lobby hint", origin + new Vector2(0f, -0.4f),
                    "Build your rack (Tab), then take the exit  →", 2.4f, new Color(1f, 1f, 1f, 0.45f), lobby.transform);
    }

    // ---------------------------------------------------------------- enemy prefabs

    static void BuildEnemyPrefabs() {
        foreach (var pair in EnemyPrefabBuilder.BuildAll())
            prefabs[pair.Key] = pair.Value;
    }
}
