using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// SynthGame > City > Room Generator: the generated city's catalog and a preview of what it makes.
//   Room types: switch types on and off, change sizes, weights, areas and enemy budgets, add a new
//   type (built as a plaza / indoor shell until it gets a builder or variants), and manage each
//   type's authored variants.
//   Preview: one type between two landings, or a whole stretch with the run's settings, built into
//   the open scene (not saved with it) and framed in the Scene view.
//   Bake: turns the previewed room into an authored variant (a RoomLayout) and opens it in the
//   Room Editor, where spawns, cover, props and lights are edited by hand. The generator then
//   uses it for that type (Variant Chance).
public class RoomGeneratorWindow : EditorWindow
{
    public const string CatalogPath = "Assets/Game/Resources/SynthGame/RoomCatalog.asset";
    static readonly Vector3 PreviewOrigin = new Vector3(0f, 3000f, 0f);
    static readonly string[] AreaIds = { "low", "terraces", "gardens", "concert" };

    RoomCatalog catalog;
    SerializedObject serialized;
    int selected;
    Vector2 listScroll, detailScroll;
    StretchSettings settings = new StretchSettings { seed = 1 };
    Stretch preview;
    StretchWorld previewWorld;
    int previewRoom = -1;
    string message = "";

    [MenuItem("SynthGame/City/Room Generator")]
    public static void Open() => GetWindow<RoomGeneratorWindow>("Room Generator").Show();

    [MenuItem("SynthGame/City/Create or Update Room Catalog")]
    public static void CreateFromMenu() {
        RoomCatalog c = EnsureCatalog();
        Selection.activeObject = c;
    }

    // tools/unity.sh method RoomGeneratorWindow.CreateCatalogFromCommandLine
    public static void CreateCatalogFromCommandLine() => EnsureCatalog();

    // The project's catalog asset, created from the defaults (or topped up with new default types)
    public static RoomCatalog EnsureCatalog() {
        var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(CatalogPath);
        if (catalog == null) {
            catalog = CreateInstance<RoomCatalog>();
            catalog.ResetToDefaults();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        } else
            catalog.AddMissingDefaults();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log("Room catalog: " + catalog.types.Count + " room types, " + catalog.areas.Count + " areas at " + CatalogPath);
        return catalog;
    }

    void OnEnable() {
        EditorApplication.playModeStateChanged += OnPlayMode;
        catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(CatalogPath);
        settings = StretchSettings.Load();
        if (settings.seed == 0) settings.seed = 1;
    }

    void OnDisable() {
        EditorApplication.playModeStateChanged -= OnPlayMode;
        ClearPreview();
    }

    // the preview is an editor object: never carry it into play mode
    void OnPlayMode(PlayModeStateChange change) {
        if (change == PlayModeStateChange.ExitingEditMode)
            ClearPreview();
    }

    void OnGUI() {
        if (catalog == null) {
            EditorGUILayout.HelpBox("No room catalog yet: the generator is using its built-in defaults.", MessageType.Info);
            if (GUILayout.Button("Create the catalog asset (" + CatalogPath + ")"))
                catalog = EnsureCatalog();
            return;
        }
        if (serialized == null || serialized.targetObject != catalog)
            serialized = new SerializedObject(catalog);
        serialized.Update();

        EditorGUILayout.BeginHorizontal();
        DrawList();
        DrawDetails();
        EditorGUILayout.EndHorizontal();
        DrawPreviewBar();
        if (!string.IsNullOrEmpty(message))
            EditorGUILayout.HelpBox(message, MessageType.None);
        serialized.ApplyModifiedProperties();
    }

    // ---------------------------------------------------------------- type list

    void DrawList() {
        EditorGUILayout.BeginVertical(GUILayout.Width(250f));
        EditorGUILayout.LabelField("Room types", EditorStyles.boldLabel);
        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        SerializedProperty types = serialized.FindProperty("types");
        for (int i = 0; i < types.arraySize; i++) {
            SerializedProperty t = types.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginHorizontal();
            SerializedProperty enabled = t.FindPropertyRelative("enabled");
            enabled.boolValue = EditorGUILayout.Toggle(enabled.boolValue, GUILayout.Width(18f));
            int variants = t.FindPropertyRelative("variants").arraySize;
            string label = t.FindPropertyRelative("name").stringValue + "  (" + (char)t.FindPropertyRelative("cls").intValue + ")" + (variants > 0 ? "  · " + variants + " authored" : "");
            var style = i == selected ? EditorStyles.boldLabel : EditorStyles.label;
            if (GUILayout.Button(label, style))
                selected = i;
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add type")) {
            Undo.RecordObject(catalog, "Add room type");
            catalog.types.Add(new RoomTypeDef { id = "newroom" + catalog.types.Count, name = "New room", cls = 'M', length = new Vector2(14f, 16f), width = new Vector2(14f, 16f) });
            EditorUtility.SetDirty(catalog);
            serialized.Update();
            selected = catalog.types.Count - 1;
        }
        if (GUILayout.Button("Add missing defaults")) {
            Undo.RecordObject(catalog, "Add default room types");
            catalog.AddMissingDefaults();
            EditorUtility.SetDirty(catalog);
            serialized.Update();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    // ---------------------------------------------------------------- one type

    void DrawDetails() {
        EditorGUILayout.BeginVertical();
        SerializedProperty types = serialized.FindProperty("types");
        if (selected >= types.arraySize) selected = 0;
        if (types.arraySize == 0) {
            EditorGUILayout.EndVertical();
            return;
        }
        RoomTypeDef def = catalog.types[selected];
        detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
        SerializedProperty t = types.GetArrayElementAtIndex(selected);
        SerializedProperty it = t.Copy(), end = t.GetEndProperty();
        it.NextVisible(true);
        while (!SerializedProperty.EqualContents(it, end)) {
            EditorGUILayout.PropertyField(it, true);
            if (!it.NextVisible(false)) break;
        }
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Authored variants", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("A variant replaces the generated interior of a " + def.name + ": its spawns, cover, props and lights are what you edit in the Room Editor. "
            + "The generator keeps the shell (edges, openings, the building of an indoor room) and clears the way to every opening.", MessageType.None);
        for (int i = 0; i < def.variants.Count; i++) {
            RoomLayout v = def.variants[i];
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.ObjectField(v, typeof(RoomLayout), false);
            GUI.enabled = v != null;
            if (GUILayout.Button("Edit", GUILayout.Width(50f)))
                RoomEditorWindow.Open(v);
            if (GUILayout.Button("Preview", GUILayout.Width(64f)))
                PreviewType(def, v);
            GUI.enabled = true;
            if (GUILayout.Button("Remove", GUILayout.Width(64f))) {
                Undo.RecordObject(catalog, "Remove variant");
                def.variants.RemoveAt(i);
                EditorUtility.SetDirty(catalog);
                serialized.Update();
                break;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Preview this type"))
            PreviewType(def, null);
        StretchRoom room = PreviewedRoom;
        string why = RoomVariantBaker.CannotBake(room);
        GUI.enabled = room != null && room.type == def.id && why == null;
        if (GUILayout.Button(new GUIContent("Bake previewed room to a variant", why ?? "Saves this room as a RoomLayout, adds it to the type's variants and opens it in the Room Editor")))
            Bake(def, room);
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    StretchRoom PreviewedRoom => preview != null && previewRoom >= 0 && previewRoom < preview.rooms.Count ? preview.rooms[previewRoom] : null;

    // ---------------------------------------------------------------- previews

    void DrawPreviewBar() {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        settings.seed = Mathf.Max(1, EditorGUILayout.IntField("Seed", settings.seed));
        if (GUILayout.Button("New", GUILayout.Width(44f))) settings.seed = Random.Range(1, 99999);
        int area = Mathf.Max(0, System.Array.IndexOf(AreaIds, settings.area));
        settings.area = AreaIds[EditorGUILayout.Popup(area, AreaIds, GUILayout.Width(90f))];
        int flow = Mathf.Max(0, System.Array.IndexOf(StretchSettings.Flows, settings.flow));
        settings.flow = StretchSettings.Flows[EditorGUILayout.Popup(flow, StretchSettings.FlowNames, GUILayout.Width(130f))];
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Preview stretch"))
            PreviewStretch();
        GUI.enabled = preview != null;
        if (GUILayout.Button("Previous room")) FrameRoom(previewRoom - 1);
        if (GUILayout.Button("Next room")) FrameRoom(previewRoom + 1);
        if (GUILayout.Button("Clear preview")) ClearPreview();
        GUI.enabled = true;
        if (GUILayout.Button(new GUIContent("Use for the City run", "Saves this seed, area and flow as the launch menu's City run settings")))
            UseForRun();
        EditorGUILayout.EndHorizontal();
    }

    void PreviewType(RoomTypeDef def, RoomLayout variant) {
        var s = settings.Clone();
        s.single = def.id;
        if (def.areas != null && def.areas.Length > 0 && !def.InArea(s.area)) s.area = def.areas[0];
        // force the variant (or the generated interior) for this one preview
        float chance = def.variantChance;
        List<RoomLayout> keep = null;
        if (variant != null) {
            keep = new List<RoomLayout>(def.variants);
            def.variants.Clear();
            def.variants.Add(variant);
            def.variantChance = 1f;
        } else
            def.variantChance = 0f;
        try {
            Build(StretchGenerator.Generate(s, catalog));
        } finally {
            def.variantChance = chance;
            if (keep != null) {
                def.variants.Clear();
                def.variants.AddRange(keep);
            }
        }
        int index = preview.rooms.FindIndex(r => r.type == def.id);
        FrameRoom(index >= 0 ? index : 0);
        message = preview.rooms.Exists(r => r.type == def.id) ? def.name + " between two landings (seed " + s.seed + ")" : def.name + " did not fit: " + string.Join("; ", preview.notes);
    }

    void PreviewStretch() {
        var s = settings.Clone();
        s.single = "";
        Build(StretchGenerator.Generate(s, catalog));
        FrameRoom(0);
        var names = new List<string>();
        foreach (StretchRoom r in preview.rooms) names.Add(r.index + " " + r.type);
        message = "Stretch, seed " + s.seed + ": " + string.Join(", ", names) + (preview.notes.Count > 0 ? "\n" + string.Join("; ", preview.notes) : "");
    }

    void Build(Stretch st) {
        ClearPreview();
        preview = st;
        previewWorld = StretchWorld.Build(st, PreviewOrigin);
        foreach (Transform t in previewWorld.GetComponentsInChildren<Transform>(true))
            t.gameObject.hideFlags = HideFlags.DontSave;
        previewWorld.gameObject.name = "Room Generator Preview (not saved)";
    }

    void FrameRoom(int index) {
        if (preview == null || preview.rooms.Count == 0) return;
        previewRoom = (index + preview.rooms.Count) % preview.rooms.Count;
        StretchRoom R = preview.rooms[previewRoom];
        Vector2 focus = previewWorld.ToGround(R.Rect.Cx, R.Rect.Cy);
        previewWorld.Preview(focus, R.z);
        SceneView view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
        view.orthographic = true;
        view.LookAt(new Vector3(focus.x, focus.y, -R.z), View.CameraRotation, Mathf.Max(R.x1 - R.x0, R.y1 - R.y0) * 0.9f);
        view.Repaint();
        message = "Room " + R.index + ": " + (R.def != null ? R.def.name : R.type) + (R.feature.Length > 0 ? " (" + R.feature + ")" : "") + ", floor " + R.z.ToString("0.0") + " m";
    }

    void ClearPreview() {
        if (previewWorld != null) {
            previewWorld.DestroyMeshes();
            DestroyImmediate(previewWorld.gameObject);
        }
        previewWorld = null;
        preview = null;
        previewRoom = -1;
    }

    void Bake(RoomTypeDef def, StretchRoom room) {
        CityKit kit = CityKit.Default;
        string path = RoomVariantBaker.NextPath(def.id);
        RoomLayout layout = RoomVariantBaker.Bake(preview, room, kit, path);
        Undo.RecordObject(catalog, "Add variant");
        def.variants.Add(layout);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        serialized.Update();
        message = "Baked " + path + ". Edit its spawns (Spawns mode), cover (Voxels, Room > detail boxes) and props in the Room Editor; Playtest tries it alone.";
        RoomEditorWindow.Open(layout);
    }

    void UseForRun() {
        StretchSettings s = StretchSettings.Load();
        s.seed = settings.seed;
        s.area = settings.area;
        s.flow = settings.flow;
        s.Save();
        message = "The launch menu's City run now uses seed " + s.seed + " (" + s.area + ", " + s.flow + ").";
    }
}
