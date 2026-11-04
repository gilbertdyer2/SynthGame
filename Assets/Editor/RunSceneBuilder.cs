using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneBuildKit;
using Object = UnityEngine.Object;

// Builds the placeholder enemy prefabs and Assets/Scenes/Run_Demo.unity: a lobby with a
// patch bay, then 7 linear combat rooms. Each room's exit unlocks once all its waves are
// defeated. Difficulty ramps through enemy variety, count, wave count and layout.
// Room layouts and waves are defined in Rooms() below; spawns can also be edited on each
// Room component afterwards (select a room to see its spawn points).
public static class RunSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Run_Demo.unity";
    const string PrefabFolder = "Assets/Game/Enemies/Prefabs";
    const float RoomSpacing = 70f;
    const float WallThickness = 1f;
    const float DoorWidth = 2.4f;

    enum Kind { Flyer, Stomper, Grunt, Shooter }

    class RoomSpec
    {
        public string name;
        public Vector2 size;
        public Color floor;
        // x, y = centre (room-local), width, height
        public Rect[] obstacles = new Rect[0];
        public List<(Kind kind, Vector2 position)[]> waves = new List<(Kind, Vector2)[]>();
    }

    static readonly Dictionary<Kind, GameObject> prefabs = new Dictionary<Kind, GameObject>();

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

    static (Kind, Vector2) F(float x, float y) => (Kind.Flyer, new Vector2(x, y));
    static (Kind, Vector2) St(float x, float y) => (Kind.Stomper, new Vector2(x, y));
    static (Kind, Vector2) G(float x, float y) => (Kind.Grunt, new Vector2(x, y));
    static (Kind, Vector2) Sh(float x, float y) => (Kind.Shooter, new Vector2(x, y));
    static Rect Block(float x, float y, float width, float height) => new Rect(x, y, width, height);

    // Enemy HP: flyer 40, shooter 60, grunt 110, stomper 260 (weapons do ~45 DPS).
    // Total HP per room: 440, 490, 590, 920, 1210, 1460, 2080.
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
                        St(12f, 0f), G(7f, 6f), G(7f, -6f), G(0f, 0f),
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
        CreateSprite("Floor", Square, origin, spec.size, spec.floor, -10, geometry);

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
            CreateWall("Obstacle " + (i + 1), origin + block.position, block.size, obstacleColor, geometry);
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

        var visual = CreateSprite("Visual", Square, position, new Vector2(WallThickness, DoorWidth), Color.red, -8, go.transform);
        TextMeshPro label = CreateLabel("Label", position + new Vector2(-1.2f, DoorWidth * 0.5f + 0.6f), "LOCKED", 2.4f, new Color(1f, 1f, 1f, 0.8f), go.transform);

        var door = go.AddComponent<RoomDoor>();
        SetField(door, "blocker", blocker);
        SetField(door, "visual", visual.GetComponent<SpriteRenderer>());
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
            var entries = spec.waves[w];
            spawns.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++) {
                var element = spawns.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("prefab").objectReferenceValue = prefabs[entries[i].kind];
                element.FindPropertyRelative("position").vector2Value = entries[i].position;
            }
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void DecorateLobby(Room lobby) {
        Vector2 origin = lobby.transform.position;
        CreatePatchBay(origin + new Vector2(-2.5f, -3.4f), lobby.transform);
        CreateDummy("Warm-up Dummy", origin + new Vector2(4f, 2.2f), new Vector2(1f, 1.4f), "warm-up", lobby.transform);
        CreateLabel("Lobby hint", origin + new Vector2(0f, -0.4f),
                    "Tune your patch at the patch bay, then take the exit  →", 2.4f, new Color(1f, 1f, 1f, 0.45f), lobby.transform);
    }

    // ---------------------------------------------------------------- enemy prefabs

    static void BuildEnemyPrefabs() {
        Directory.CreateDirectory(PrefabFolder);
        prefabs[Kind.Flyer] = BuildPrefab<FlyerEnemy>("Flyer", hp: 40f, mass: 0.6f, radius: 0.32f, (visual, enemy) => {
            visual.localPosition = new Vector3(0f, 0.3f, 0f);
            var wingLeft = CreatePart("Wing L", Circle, visual, new Vector2(-0.33f, 0.08f), new Vector2(0.5f, 0.3f), new Color(0.95f, 1f, 0.85f, 0.75f), 5);
            var wingRight = CreatePart("Wing R", Circle, visual, new Vector2(0.33f, 0.08f), new Vector2(0.5f, 0.3f), new Color(0.95f, 1f, 0.85f, 0.75f), 5);
            var bodySprite = CreatePart("Body", Circle, visual, Vector2.zero, new Vector2(0.62f, 0.62f), new Color(0.8f, 0.95f, 0.3f), 6);
            CreatePart("Eye", Circle, visual, new Vector2(0.08f, 0.06f), new Vector2(0.2f, 0.2f), new Color(0.15f, 0.1f, 0.1f), 7);
            SetField(enemy, "body", bodySprite);
            SetField(enemy, "wings", new Object[] { wingLeft.transform, wingRight.transform });
            SetField(enemy, "moveSpeed", 5f);
            SetField(enemy, "acceleration", 40f);
            SetField(enemy, "healthBarWidth", 0.7f);
            SetField(enemy, "healthBarHeight", 1.05f);
        });

        prefabs[Kind.Stomper] = BuildPrefab<StomperEnemy>("Stomper", hp: 260f, mass: 30f, radius: 0.7f, (visual, enemy) => {
            Color feet = new Color(0.32f, 0.24f, 0.5f);
            CreatePart("Foot L", Square, visual, new Vector2(-0.42f, -0.55f), new Vector2(0.45f, 0.28f), feet, 5);
            CreatePart("Foot R", Square, visual, new Vector2(0.42f, -0.55f), new Vector2(0.45f, 0.28f), feet, 5);
            var bodySprite = CreatePart("Body", Square, visual, new Vector2(0f, 0.1f), new Vector2(1.4f, 1.15f), new Color(0.55f, 0.42f, 0.85f), 6);
            CreatePart("Eye L", Square, visual, new Vector2(-0.25f, 0.3f), new Vector2(0.16f, 0.16f), new Color(1f, 0.85f, 0.4f), 7);
            CreatePart("Eye R", Square, visual, new Vector2(0.25f, 0.3f), new Vector2(0.16f, 0.16f), new Color(1f, 0.85f, 0.4f), 7);
            SetField(enemy, "body", bodySprite);
            SetField(enemy, "shadow", enemy.transform.Find("Shadow"));
            SetField(enemy, "acceleration", 80f);
            SetField(enemy, "healthBarWidth", 1.4f);
            SetField(enemy, "healthBarHeight", 1.4f);
        });

        prefabs[Kind.Grunt] = BuildPrefab<GruntEnemy>("Grunt", hp: 110f, mass: 4f, radius: 0.45f, (visual, enemy) => {
            var bodySprite = CreatePart("Body", Square, visual, new Vector2(0f, 0.05f), new Vector2(0.85f, 1f), new Color(0.9f, 0.42f, 0.3f), 6);
            CreatePart("Brow", Square, visual, new Vector2(0f, 0.32f), new Vector2(0.6f, 0.12f), new Color(0.35f, 0.15f, 0.12f), 7);
            var pivot = new GameObject("Weapon Pivot").transform;
            pivot.SetParent(visual, false);
            CreatePart("Club", Square, pivot, new Vector2(0.62f, 0f), new Vector2(0.75f, 0.16f), new Color(0.85f, 0.75f, 0.6f), 7);
            SetField(enemy, "body", bodySprite);
            SetField(enemy, "weaponPivot", pivot);
            SetField(enemy, "moveSpeed", 3.2f);
            SetField(enemy, "acceleration", 30f);
            SetField(enemy, "healthBarWidth", 1f);
            SetField(enemy, "healthBarHeight", 1f);
        });

        prefabs[Kind.Shooter] = BuildPrefab<ShooterEnemy>("Shooter", hp: 60f, mass: 1.5f, radius: 0.36f, (visual, enemy) => {
            var bodySprite = CreatePart("Body", Circle, visual, Vector2.zero, new Vector2(0.75f, 0.75f), new Color(0.3f, 0.82f, 0.82f), 6);
            var eye = CreatePart("Eye", Circle, visual, Vector2.zero, new Vector2(0.32f, 0.32f), new Color(0.95f, 1f, 1f), 7);
            CreatePart("Pupil", Circle, eye.transform, Vector2.zero, new Vector2(0.5f, 0.5f), new Color(0.1f, 0.15f, 0.2f), 8);
            SetField(enemy, "body", bodySprite);
            SetField(enemy, "eye", eye.transform);
            SetField(enemy, "moveSpeed", 3.4f);
            SetField(enemy, "acceleration", 30f);
            SetField(enemy, "healthBarWidth", 0.8f);
            SetField(enemy, "healthBarHeight", 0.85f);
        });
    }

    static GameObject BuildPrefab<T>(string name, float hp, float mass, float radius, Action<Transform, T> build) where T : Enemy {
        var root = new GameObject(name);
        var body = root.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.mass = mass;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        var collider = root.AddComponent<CircleCollider2D>();
        collider.radius = radius;
        collider.sharedMaterial = NoFriction;
        var health = root.AddComponent<Health>();
        SetField(health, "maxHp", hp);
        root.AddComponent<Damageable>();

        CreatePart("Shadow", Circle, root.transform, new Vector2(0f, -radius * 0.85f), new Vector2(radius * 2.2f, radius * 0.8f), new Color(0f, 0f, 0f, 0.35f), 1);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);

        var enemy = root.AddComponent<T>();
        SetField(enemy, "visual", visual);
        SetField(enemy, "radius", radius);
        build(visual, enemy);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }
}
