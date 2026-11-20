using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Shared pieces for the generated demo scenes: placeholder art, the player rig, camera and
// light, HUDs (help + rack strip), walls, floors, labels, and serialized-field helpers.
// 2.5D (see View): scenery is lit 3D blocks over 2D colliders; actors are upright sprites.
public static class SceneBuildKit
{
    public const string ArtFolder = "Assets/Game/Demo/Art";
    public const string CirclePath = ArtFolder + "/Circle.png";
    public const string SquarePath = ArtFolder + "/Square.png";
    public const string CheckerPath = ArtFolder + "/Checker.png";
    public const string MaterialFolder = ArtFolder + "/Materials";
    public const float WallHeight = 1.5f;
    public const float ObstacleHeight = 1.1f;
    public const string TuningPath = "Assets/Game/Data/SynthTuning.asset";
    public const string NoFrictionPath = "Assets/Game/Data/NoFriction.physicsMaterial2D";
    // The music tracks (name, .mid melody, .wav backing, Wwise events once the project has them).
    // Index 0 plays at start. The .wav route is the dev player; shipping tracks go through Wwise.
    public const string MusicFolder = "Assets/Game/Data/Music";
    public static readonly (string name, string file, string playEvent, string stopEvent)[] MusicTracks = {
        ("Dest", "Dest", "", ""),
        ("Genn", "Genn", "", ""),
        ("Ggmemge", "Ggmemge", "", ""),
        ("Demo melody (silent)", "DemoMelody", "", ""),
    };
    public const string PlayerModelPath = "Assets/Game/Player/Models/Player.asset";

    // Existing Wwise assets used by SampleScene
    const string WwiseInitSettingsGuid = "d5d709112b2cf8549a5f2b177e7195b5";
    const string MainBankGuid = "401c43053d712ee4a88b7d9fadaeae72";

    public static Sprite Circle { get; private set; }
    public static Sprite Square { get; private set; }
    public static Texture2D Checker { get; private set; }
    public static PhysicsMaterial2D NoFriction { get; private set; }

    public static void LoadAssets() {
        Circle = EnsureSprite(CirclePath, 128, true);
        Square = EnsureSprite(SquarePath, 16, false);
        Checker = EnsureChecker();
        NoFriction = EnsureNoFriction();
    }

    // ---------------------------------------------------------------- rigs

    public static void CreateWwiseGlobal() {
        var go = new GameObject("WwiseGlobal");
        var initializer = go.AddComponent<AkInitializer>();
        SetField(initializer, "InitializationSettings", LoadByGuid<Object>(WwiseInitSettingsGuid));
    }

    // The music: backing track (Wwise event, once there is one) + the melody the weapon plays
    public static MusicConductor CreateMusic() {
        var music = new GameObject("Music").AddComponent<MusicConductor>();
        var serialized = new SerializedObject(music);
        SerializedProperty list = serialized.FindProperty("tracks");
        list.arraySize = MusicTracks.Length;
        for (int i = 0; i < MusicTracks.Length; i++) {
            var (name, file, playEvent, stopEvent) = MusicTracks[i];
            var melody = AssetDatabase.LoadAssetAtPath<MelodyTrack>(MusicFolder + "/" + file + ".mid");
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicFolder + "/" + file + ".wav");
            if (melody == null)
                Debug.LogWarning("Music track " + name + ": no melody at " + MusicFolder + "/" + file + ".mid");
            SerializedProperty track = list.GetArrayElementAtIndex(i);
            track.FindPropertyRelative("name").stringValue = name;
            track.FindPropertyRelative("melody").objectReferenceValue = melody;
            track.FindPropertyRelative("clip").objectReferenceValue = clip;
            track.FindPropertyRelative("playEvent").stringValue = playEvent;
            track.FindPropertyRelative("stopEvent").stringValue = stopEvent;
            track.FindPropertyRelative("clipVolume").floatValue = 0.7f;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return music;
    }

    public static GameObject CreatePlayer(Vector2 position, SynthTuning tuning, out EnvelopeWeapon weapon) {
        var player = new GameObject("Player");
        player.transform.position = position;

        // The look is a model of rigid parts like the enemies' (PlayerRig), facing the camera
        // until the game turns it; it casts its own shadow
        PlayerRig rig = EnemyPrefabBuilder.BuildModel<PlayerRig>(player, PlayerModelPath);
        rig.PoseInEditor(View.ScreenRight2D * 0.39f - View.ScreenUp2D * 0.92f, 0);

        var body = player.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var collider = player.AddComponent<CircleCollider2D>();
        collider.radius = 0.42f;
        collider.sharedMaterial = NoFriction;

        var health = player.AddComponent<Health>();
        SetField(health, "maxHp", 100f);
        player.AddComponent<Damageable>();
        var controller = player.AddComponent<PlayerController>();
        SetField(controller, "rig", rig);

        player.AddComponent<SynthVoice>();
        weapon = player.AddComponent<EnvelopeWeapon>();
        SetField(weapon, "tuning", tuning);
        UseSignalStages(weapon);
        player.AddComponent<SynthPlayerInput>();
        player.AddComponent<RackAudio>();

        // Wwise: the player is the listener (as GunSound is in SampleScene) and loads the bank
        player.AddComponent<AkAudioListener>();
        var bank = player.AddComponent<AkBank>();
        SetField(bank, "data.WwiseObjectReference", LoadByGuid<Object>(MainBankGuid));

        var ring = new GameObject("Range Ring");
        ring.transform.SetParent(player.transform, false);
        var line = ring.AddComponent<LineRenderer>();
        ConfigureLine(line, 0.05f, Color.white, -5);
        var indicator = ring.AddComponent<RangeIndicator>();
        SetField(indicator, "weapon", weapon);

        return player;
    }

    // The game camera: fixed three-quarter view (View) rendered on the coarse pixel grid
    // (PixelView), following the target a little left of and below the centre
    public static Camera CreateCamera(Transform target) {
        const float distance = 60f;
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        go.transform.rotation = View.CameraRotation;
        go.transform.position = new Vector3(target.position.x, target.position.y, 0f) - View.CameraForward * distance;
        var camera = go.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 136f / PixelView.PixelsPerMetre;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 240f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.04f, 0.06f);
        camera.allowHDR = false;
        var follow = go.AddComponent<FollowCamera>();
        SetField(follow, "target", target);
        SetField(follow, "distance", distance);
        SetField(follow, "framing", new Vector2(-0.06f, -0.16f));
        go.AddComponent<PixelView>();
        CreateLighting();
        return camera;
    }

    // One warm key light with soft shadows over a flat cool ambient
    public static Light CreateLighting() {
        var go = new GameObject("Key Light");
        // Shine down (+Z) from the upper left, slightly from behind the camera
        go.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, 0.55f, 1f), Vector3.up);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.95f, 0.86f);
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.7f;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.55f);
        RenderSettings.skybox = null;
        return light;
    }

    public static DemoHUD CreateHUD(EnvelopeWeapon weapon, string title, string[] extraHelp) {
        new GameObject("DamageNumbers").AddComponent<DamageNumbers>();
        var hud = new GameObject("DemoHUD").AddComponent<DemoHUD>();
        SetField(hud, "weapon", weapon);
        SetField(hud, "playerInput", weapon.GetComponent<SynthPlayerInput>());
        SetField(hud, "helpTitle", title);
        var serialized = new SerializedObject(hud);
        var lines = serialized.FindProperty("extraHelp");
        lines.arraySize = extraHelp.Length;
        for (int i = 0; i < extraHelp.Length; i++)
            lines.GetArrayElementAtIndex(i).stringValue = extraHelp[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var rack = new GameObject("RackHUD").AddComponent<RackHUD>();
        SetField(rack, "weapon", weapon);
        SetField(rack, "playerInput", weapon.GetComponent<SynthPlayerInput>());

        var pause = new GameObject("PauseMenu").AddComponent<PauseMenu>();
        SetField(pause, "playerInput", weapon.GetComponent<SynthPlayerInput>());
        return hud;
    }

    public static TrainingDummy CreateDummy(string name, Vector2 position, Vector2 size, string caption, Transform parent = null) {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = position;
        var collider = root.AddComponent<BoxCollider2D>();
        collider.size = size;

        var health = root.AddComponent<Health>();
        SetField(health, "maxHp", 5000f);
        root.AddComponent<Damageable>();
        var dummy = root.AddComponent<TrainingDummy>();

        CreatePart("Shadow", Circle, root.transform, Vector2.zero, new Vector2(size.x * 1.3f, size.x * 1.1f), new Color(0f, 0f, 0f, 0.35f), 1);
        Transform frame = View.CreateUprightFrame(root.transform, size.y * 0.5f);
        var body = CreatePart("Body", Square, frame, Vector2.zero, size, new Color(0.85f, 0.55f, 0.35f), 0);
        // Head is parented to the (scaled) body, so its numbers are in body units
        CreatePart("Head", Circle, body.transform, new Vector2(0f, 0.5f + size.x * 0.3f / size.y), new Vector2(0.6f, 0.6f * size.x / size.y),
                   new Color(0.95f, 0.7f, 0.5f), 0);

        var readout = CreateLabel("Readout", position, "", 2.6f * size.x, Color.white, frame);
        readout.transform.localPosition = new Vector3(0f, size.y * 0.5f + size.x + 0.4f, 0f);
        // The caption is written on the floor in front of the dummy
        if (!string.IsNullOrEmpty(caption))
            CreateLabel("Caption", position + new Vector2(0f, -size.y * 0.5f - 0.35f), caption, 2.4f, new Color(1f, 1f, 1f, 0.55f), root.transform);

        SetField(dummy, "body", body);
        SetField(dummy, "readout", readout);
        return dummy;
    }

    // ---------------------------------------------------------------- primitives

    // Obstacle (see CLAUDE.md): a static 2D box collider for gameplay, drawn as a lit block
    // standing `height` tall on the ground
    public static GameObject CreateWall(string name, Vector2 position, Vector2 size, Color color, Transform parent, float height = WallHeight) {
        var wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = position;
        wall.AddComponent<BoxCollider2D>().size = size;
        CreateBlock("Block", wall.transform, Vector3.zero, new Vector3(size.x, size.y, height), LitMaterial(color));
        return wall;
    }

    // Floor slab whose top sits just below z = 0, so ground decals drawn at z = 0 never z-fight
    public static GameObject CreateFloor(string name, Vector2 position, Vector2 size, Color color, Transform parent) {
        const float thickness = 0.2f;
        var material = LitMaterial(color, Checker, size * 0.5f);
        var floor = CreateBlock(name, parent, Vector3.zero, new Vector3(size.x, size.y, thickness), material);
        floor.transform.position = new Vector3(position.x, position.y, 0.02f + thickness * 0.5f);
        floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return floor;
    }

    // Cube resting on the ground (z = 0) under `parent`, centred on `localGround`. Visual only:
    // its 3D collider is removed so gameplay stays on 2D physics.
    public static GameObject CreateBlock(string name, Transform parent, Vector3 localGround, Vector3 size, Material material) {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        Object.DestroyImmediate(block.GetComponent<BoxCollider>());
        block.transform.SetParent(parent, false);
        block.transform.localPosition = localGround + View.Up * (size.z * 0.5f);
        block.transform.localScale = size;
        block.GetComponent<MeshRenderer>().sharedMaterial = material;
        return block;
    }

    public static GameObject CreateSprite(string name, Sprite sprite, Vector2 position, Vector2 size, Color color, int order, Transform parent) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
        go.transform.localScale = new Vector3(size.x / parentScale.x, size.y / parentScale.y, 1f);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        return go;
    }

    // Sprite placed by local position under an (unscaled) parent; used for prefab parts
    public static SpriteRenderer CreatePart(string name, Sprite sprite, Transform parent, Vector2 localPosition, Vector2 size, Color color, int order) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        return renderer;
    }

    public static TextMeshPro CreateLabel(string name, Vector2 position, string text, float fontSize, Color color, Transform parent = null) {
        var go = new GameObject(name);
        // Text is drawn at full resolution over the pixel world (see PixelView)
        go.layer = PixelView.OverlayLayer;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var label = go.AddComponent<TextMeshPro>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.sortingOrder = 50;
        label.rectTransform.sizeDelta = new Vector2(8f, 2f);
        // Floor text reads along the screen, not along the world's x axis
        go.transform.rotation = View.GroundRotation;
        return label;
    }

    public static void ConfigureLine(LineRenderer line, float width, Color color, int order) {
        line.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        line.alignment = LineAlignment.TransformZ;
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = width;
        line.startColor = color;
        line.endColor = color;
        line.sortingOrder = order;
    }

    public static Vector2 Polar(float distance, float degrees) {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * distance;
    }

    // ---------------------------------------------------------------- assets

    public static SynthTuning EnsureTuning() {
        var tuning = AssetDatabase.LoadAssetAtPath<SynthTuning>(TuningPath);
        if (tuning != null)
            return tuning;
        Directory.CreateDirectory(Path.GetDirectoryName(TuningPath));
        tuning = ScriptableObject.CreateInstance<SynthTuning>();
        AssetDatabase.CreateAsset(tuning, TuningPath);
        return tuning;
    }

    // Lit placeholder material (URP Simple Lit), one asset per colour/texture so scenes and
    // prefabs reference real assets
    public static Material LitMaterial(Color color, Texture2D texture = null, Vector2? tiling = null) {
        Vector2 tile = tiling ?? Vector2.one;
        string name = "Lit_" + ColorUtility.ToHtmlStringRGB(color);
        if (texture != null)
            name += "_" + texture.name + "_" + tile.x.ToString("0.##") + "x" + tile.y.ToString("0.##");
        string path = MaterialFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Directory.CreateDirectory(MaterialFolder);
        Shader shader = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Standard");
        material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        if (texture != null) {
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", tile);
            material.SetTexture("_MainTex", texture);
            material.SetTextureScale("_MainTex", tile);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // 2x2 light/lighter checker, one cell per metre at tiling = size / 2, so distance and
    // speed read on the tilted floor
    static Texture2D EnsureChecker() {
        if (!File.Exists(CheckerPath)) {
            Directory.CreateDirectory(Path.GetDirectoryName(CheckerPath));
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color light = Color.white, dark = new Color(0.86f, 0.86f, 0.86f);
            texture.SetPixels(new[] { light, dark, dark, light });
            File.WriteAllBytes(CheckerPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(CheckerPath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(CheckerPath);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(CheckerPath);
    }

    // Zero friction so bodies slide along walls instead of sticking to them
    static PhysicsMaterial2D EnsureNoFriction() {
        var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
        if (material != null)
            return material;
        Directory.CreateDirectory(Path.GetDirectoryName(NoFrictionPath));
        material = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
        AssetDatabase.CreateAsset(material, NoFrictionPath);
        return material;
    }

    // Writes a white sprite (soft disc or square) 1 world unit across, if it doesn't exist yet
    static Sprite EnsureSprite(string path, int size, bool disc) {
        if (!File.Exists(path)) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float alpha = 1f;
                    if (disc) {
                        float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                        alpha = Mathf.Clamp01((1f - d) * size * 0.25f);
                    }
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = disc ? FilterMode.Bilinear : FilterMode.Point;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    public static T LoadByGuid<T>(string guid) where T : Object {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path)) {
            Debug.LogWarning("Scene build: missing asset with GUID " + guid);
            return null;
        }
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    // ---------------------------------------------------------------- serialized fields

    static SerializedProperty Find(SerializedObject serialized, Object target, string field) {
        var property = serialized.FindProperty(field);
        if (property == null)
            Debug.LogError("Scene build: " + target.GetType().Name + " has no serialized field '" + field + "'");
        return property;
    }

    // The demo scenes play by the Signal Stages rules (F1 switches back to the classic rack);
    // the starting bag has one module of each role to try them
    public static readonly ModuleKind[] StageStarterModules = {
        ModuleKind.Reverb, ModuleKind.Delay, ModuleKind.Chorus, ModuleKind.Filter,
        ModuleKind.Arpeggiator, ModuleKind.Gate, ModuleKind.Clock, ModuleKind.Lfo,
    };

    static void UseSignalStages(EnvelopeWeapon weapon) {
        var serialized = new SerializedObject(weapon);
        serialized.FindProperty("signalStages").boolValue = true;
        SerializedProperty starters = serialized.FindProperty("starterModules");
        starters.arraySize = StageStarterModules.Length;
        for (int i = 0; i < StageStarterModules.Length; i++)
            starters.GetArrayElementAtIndex(i).enumValueIndex = (int)StageStarterModules[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetField(Object target, string field, Object value) {
        var serialized = new SerializedObject(target);
        var property = Find(serialized, target, field);
        if (property == null) return;
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetField(Object target, string field, float value) {
        var serialized = new SerializedObject(target);
        var property = Find(serialized, target, field);
        if (property == null) return;
        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetField(Object target, string field, string value) {
        var serialized = new SerializedObject(target);
        var property = Find(serialized, target, field);
        if (property == null) return;
        property.stringValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetField(Object target, string field, Vector2 value) {
        var serialized = new SerializedObject(target);
        var property = Find(serialized, target, field);
        if (property == null) return;
        property.vector2Value = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetField(Object target, string field, Color value) {
        var serialized = new SerializedObject(target);
        var property = Find(serialized, target, field);
        if (property == null) return;
        property.colorValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void SetField(Object target, string field, Object[] values) {
        var serialized = new SerializedObject(target);
        var property = Find(serialized, target, field);
        if (property == null) return;
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
