using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

// Shared pieces for the generated demo scenes: placeholder art, the player rig, camera,
// HUD, patch bay, walls, labels, and serialized-field helpers.
public static class SceneBuildKit
{
    public const string ArtFolder = "Assets/Game/Demo/Art";
    public const string CirclePath = ArtFolder + "/Circle.png";
    public const string SquarePath = ArtFolder + "/Square.png";
    public const string TuningPath = "Assets/Game/Data/SynthTuning.asset";
    public const string NoFrictionPath = "Assets/Game/Data/NoFriction.physicsMaterial2D";
    public const string PlayerSpritePath = "Assets/Created_Sprites/baldwise.png";

    // Existing Wwise assets used by SampleScene
    const string WwiseInitSettingsGuid = "d5d709112b2cf8549a5f2b177e7195b5";
    const string MainBankGuid = "401c43053d712ee4a88b7d9fadaeae72";

    public static Sprite Circle { get; private set; }
    public static Sprite Square { get; private set; }
    public static PhysicsMaterial2D NoFriction { get; private set; }

    public static void LoadAssets() {
        Circle = EnsureSprite(CirclePath, 128, true);
        Square = EnsureSprite(SquarePath, 16, false);
        NoFriction = EnsureNoFriction();
    }

    // ---------------------------------------------------------------- rigs

    public static void CreateWwiseGlobal() {
        var go = new GameObject("WwiseGlobal");
        var initializer = go.AddComponent<AkInitializer>();
        SetField(initializer, "InitializationSettings", LoadByGuid<Object>(WwiseInitSettingsGuid));
    }

    public static GameObject CreatePlayer(Vector2 position, SynthTuning tuning, out EnvelopeWeapon weapon) {
        var player = new GameObject("Player");
        player.transform.position = position;

        // The sprite lives on a child so the dash can squash it without touching the collider
        var visualGo = new GameObject("Visual");
        visualGo.transform.SetParent(player.transform, false);
        var sprite = visualGo.AddComponent<SpriteRenderer>();
        sprite.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerSpritePath) ?? Circle;
        sprite.sortingOrder = 10;
        float spriteSize = Mathf.Max(sprite.sprite.bounds.size.x, sprite.sprite.bounds.size.y);
        float scale = 1.1f / Mathf.Max(spriteSize, 0.01f);
        visualGo.transform.localScale = new Vector3(scale, scale, 1f);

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
        SetField(controller, "visual", sprite);

        player.AddComponent<SynthVoice>();
        weapon = player.AddComponent<EnvelopeWeapon>();
        SetField(weapon, "tuning", tuning);
        player.AddComponent<SynthPlayerInput>();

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

    public static Camera CreateCamera(Transform target) {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        go.transform.position = new Vector3(target.position.x, target.position.y, -10f);
        var camera = go.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 8f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.04f, 0.06f);
        var follow = go.AddComponent<FollowCamera>();
        SetField(follow, "target", target);
        return camera;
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
        return hud;
    }

    public static GameObject CreatePatchBay(Vector2 position, Transform parent = null) {
        var go = new GameObject("Patch Bay");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var trigger = go.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(3f, 2.4f);
        go.AddComponent<PatchBayStation>();

        CreateSprite("Pad", Square, position, new Vector2(3f, 2.4f), new Color(0.3f, 0.95f, 0.8f, 0.18f), -8, go.transform);
        CreateLabel("Label", position, "PATCH BAY\n[E]", 3f, new Color(0.5f, 1f, 0.9f, 0.9f), go.transform);
        return go;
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

        var body = CreateSprite("Body", Square, position, size, new Color(0.85f, 0.55f, 0.35f), 2, root.transform);
        CreateSprite("Head", Circle, position + new Vector2(0f, size.y * 0.5f + size.x * 0.3f), Vector2.one * size.x * 0.6f,
                     new Color(0.95f, 0.7f, 0.5f), 2, body.transform);

        var readout = CreateLabel("Readout", position + new Vector2(0f, size.y * 0.5f + size.x + 0.4f), "", 2.6f * size.x, Color.white, root.transform);
        if (!string.IsNullOrEmpty(caption))
            CreateLabel("Caption", position + new Vector2(0f, -size.y * 0.5f - 0.35f), caption, 2.4f, new Color(1f, 1f, 1f, 0.55f), root.transform);

        SetField(dummy, "body", body.GetComponent<SpriteRenderer>());
        SetField(dummy, "readout", readout);
        return dummy;
    }

    // ---------------------------------------------------------------- primitives

    public static GameObject CreateWall(string name, Vector2 position, Vector2 size, Color color, Transform parent) {
        var wall = CreateSprite(name, Square, position, size, color, -9, parent);
        wall.AddComponent<BoxCollider2D>();
        return wall;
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
        return label;
    }

    public static void ConfigureLine(LineRenderer line, float width, Color color, int order) {
        line.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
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
