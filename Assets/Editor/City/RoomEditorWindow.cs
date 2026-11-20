using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The level editor for voxel rooms (SynthGame > City > Room Editor). Pick or create a
// RoomLayout, then build in the Scene view: paint voxels from the block palette, place prop
// sprites, lights, enemy spawns per wave, the player start and the exit. The room shown is a
// live preview built by VoxelRoom from the layout, far away from the open scene's content and
// never saved with it; every edit goes into the layout asset (with undo).
public class RoomEditorWindow : EditorWindow
{
    enum Mode { Voxels, Props, Lights, Spawns, Markers, Room }
    enum VoxelTool { Add, Erase, Paint, Box, Vines, Pick }
    enum Marker { PlayerStart, Exit }

    const string PreviewName = "Room Editor Preview";
    const float S = VoxelGrid.Size;
    static readonly Vector3 PreviewPosition = new Vector3(-3000f, -3000f, 0f);
    static readonly string[] ModeNames = { "Voxels", "Props", "Lights", "Spawns", "Markers", "Room" };
    static readonly string[] ToolNames = { "Add", "Erase", "Paint", "Box", "Vines", "Pick" };
    static readonly Color[] WaveColors = { new Color(1f, 0.9f, 0.3f), new Color(1f, 0.55f, 0.15f), new Color(1f, 0.3f, 0.3f), new Color(0.9f, 0.4f, 1f) };
    static readonly (string name, Vector3 colour)[] LightPresets = {
        ("Warm", new Vector3(1f, 0.76f, 0.48f)), ("Sodium", new Vector3(1f, 0.71f, 0.36f)), ("Rose", new Vector3(0.88f, 0.48f, 0.63f)),
        ("Jade", new Vector3(0.45f, 0.82f, 0.74f)), ("Ember", new Vector3(1f, 0.54f, 0.36f)),
    };

    [SerializeField] RoomLayout layout;
    [SerializeField] Mode mode;
    [SerializeField] VoxelTool tool;
    [SerializeField] int block = 1;
    [SerializeField] int brush = 1;
    [SerializeField] int vines = 2;
    [SerializeField] int boxHeight = 2;
    [SerializeField] float workHeight;
    [SerializeField] string sprite = "";
    [SerializeField] string spriteFilter = "";
    [SerializeField] int spriteCategory;
    [SerializeField] bool propSolid;
    [SerializeField] bool propHanging;
    [SerializeField] int lightPreset;
    [SerializeField] float lightIntensity = 1.6f;
    [SerializeField] float lightRadius = 2.6f;
    [SerializeField] float lightHeight = 2f;
    [SerializeField] bool lightFlicker;
    [SerializeField] EnemyKind spawnKind;
    [SerializeField] int spawnWave;
    [SerializeField] Marker marker;
    [SerializeField] bool showWalkable;
    [SerializeField] string newTop = "", newSideX = "", newSideY = "";

    CityKit kit;
    VoxelRoom preview;
    Vector2 scroll, paletteScroll;
    int selected = -1;        // index into the current mode's list
    bool dragging;

    // Voxel stroke state
    bool stroking;
    int lockAxis, lockLayer;
    float lockPlane;
    Vector3Int lockNormal, boxAnchor, boxCurrent;
    Vector3Int dirtyMin, dirtyMax;
    bool strokeChanged;

    struct Pick
    {
        public bool valid, solid;
        public Vector3Int cell, normal;
        public Vector3 point;
    }

    [MenuItem("SynthGame/City/Room Editor")]
    public static void Open() => GetWindow<RoomEditorWindow>("Room Editor").Show();

    public static void Open(RoomLayout layout) {
        var window = GetWindow<RoomEditorWindow>("Room Editor");
        window.SetLayout(layout);
        window.Show();
    }

    // ---------------------------------------------------------------- lifecycle

    void OnEnable() {
        kit = AssetDatabase.LoadAssetAtPath<CityKit>(CityMockImporter.KitPath);
        SceneView.duringSceneGui += OnSceneGUI;
        Undo.undoRedoPerformed += OnUndo;
        EditorApplication.playModeStateChanged += OnPlayMode;
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            OpenPreview();
    }

    void OnDisable() {
        SceneView.duringSceneGui -= OnSceneGUI;
        Undo.undoRedoPerformed -= OnUndo;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        ClosePreview();
    }

    void OnPlayMode(PlayModeStateChange change) {
        if (change == PlayModeStateChange.ExitingEditMode)
            ClosePreview();
        else if (change == PlayModeStateChange.EnteredEditMode)
            OpenPreview();
    }

    void OnUndo() {
        if (preview != null) {
            preview.Rebuild();
            preview.Activate();
            selected = -1;
            Repaint();
            SceneView.RepaintAll();
        }
    }

    void SetLayout(RoomLayout value) {
        if (value == layout && preview != null)
            return;
        layout = value;
        selected = -1;
        OpenPreview();
        if (preview != null)
            FrameView(false);
    }

    void ClosePreview() {
        foreach (VoxelRoom room in Resources.FindObjectsOfTypeAll<VoxelRoom>()) {
            if (room != null && room.gameObject.name == PreviewName)
                DestroyImmediate(room.gameObject);
        }
        preview = null;
    }

    void OpenPreview() {
        ClosePreview();
        if (layout == null || kit == null)
            return;
        var go = new GameObject(PreviewName) { hideFlags = HideFlags.HideAndDontSave };
        go.SetActive(false);
        go.transform.position = PreviewPosition;
        preview = go.AddComponent<VoxelRoom>();
        preview.Layout = layout;
        preview.AllFaces = true;
        if (!FindObjectsOfType<Light>().Any(l => l.type == LightType.Directional)) {
            // The city shaders take the sun's shadows from a directional light
            var lightGo = new GameObject("Preview Sun") { hideFlags = HideFlags.HideAndDontSave };
            lightGo.transform.SetParent(go.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
        }
        go.SetActive(true);
        preview.Activate();
        SceneView.RepaintAll();
    }

    void FrameView(bool gameAngle) {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null || preview == null)
            return;
        Rect floor = preview.Map != null ? preview.Map.FloorBounds() : new Rect(0f, 0f, 16f, 12f);
        Vector3 centre = PreviewPosition + new Vector3(floor.center.x, floor.center.y, 0f);
        float size = Mathf.Max(8f, Mathf.Max(floor.width, floor.height) * 0.75f);
        if (gameAngle) {
            view.orthographic = true;
            view.LookAt(centre, View.CameraRotation, size, true, false);
        }
        else
            view.LookAt(centre, view.rotation, size, view.orthographic, false);
    }

    void Changed(string what) {
        Undo.RegisterCompleteObjectUndo(layout, what);
        EditorUtility.SetDirty(layout);
    }

    // ---------------------------------------------------------------- window

    void OnGUI() {
        if (kit == null) {
            kit = AssetDatabase.LoadAssetAtPath<CityKit>(CityMockImporter.KitPath);
            EditorGUILayout.HelpBox("No CityKit found. Run SynthGame > City > Import Lookbook Mock first.", MessageType.Warning);
            return;
        }

        using (new EditorGUILayout.HorizontalScope()) {
            var picked = (RoomLayout)EditorGUILayout.ObjectField(layout, typeof(RoomLayout), false);
            if (picked != layout)
                SetLayout(picked);
            if (GUILayout.Button("New…", GUILayout.Width(50f)))
                CreateLayout();
        }
        if (layout == null) {
            EditorGUILayout.HelpBox("Pick a room layout to edit, or create a new one. The lookbook rooms are in " + CityMockImporter.RoomFolder + ".", MessageType.Info);
            return;
        }
        if (EditorApplication.isPlaying) {
            EditorGUILayout.HelpBox("Editing is paused while the game is playing.", MessageType.Info);
            return;
        }
        if (preview == null)
            OpenPreview();

        using (new EditorGUILayout.HorizontalScope()) {
            if (GUILayout.Button("Game angle"))
                FrameView(true);
            if (GUILayout.Button("Frame room"))
                FrameView(false);
            showWalkable = GUILayout.Toggle(showWalkable, "Walkable", "Button");
            GUI.backgroundColor = new Color(0.6f, 1f, 0.7f);
            if (GUILayout.Button("Playtest ▶"))
                Playtest();
            GUI.backgroundColor = Color.white;
        }

        int newMode = GUILayout.Toolbar((int)mode, ModeNames);
        if (newMode != (int)mode) {
            mode = (Mode)newMode;
            selected = -1;
            SceneView.RepaintAll();
        }
        EditorGUILayout.Space(4f);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUI.BeginChangeCheck();
        switch (mode) {
            case Mode.Voxels: VoxelsGUI(); break;
            case Mode.Props: PropsGUI(); break;
            case Mode.Lights: LightsGUI(); break;
            case Mode.Spawns: SpawnsGUI(); break;
            case Mode.Markers: MarkersGUI(); break;
            case Mode.Room: RoomGUI(); break;
        }
        if (EditorGUI.EndChangeCheck())
            SceneView.RepaintAll();
        EditorGUILayout.EndScrollView();
    }

    void VoxelsGUI() {
        tool = (VoxelTool)GUILayout.Toolbar((int)tool, ToolNames);
        string help = tool switch {
            VoxelTool.Add => "Click a face to add a block against it; drag to lay a flat layer. Empty space builds on the work plane. Shift = erase.",
            VoxelTool.Erase => "Click or drag to remove blocks (one layer per stroke).",
            VoxelTool.Paint => "Click or drag to change existing blocks to the selected type.",
            VoxelTool.Box => "Drag a rectangle, release to fill it 'Box height' cells out from the face. Shift = carve instead.",
            VoxelTool.Vines => "Click or drag over blocks to set how overgrown their walls are.",
            _ => "Click a block to select its type (also Ctrl/Cmd-click with any tool).",
        };
        EditorGUILayout.HelpBox(help + "\n[ ]  brush size   ·   , .  work plane down / up   ·   Alt-drag orbits as usual", MessageType.None);
        brush = EditorGUILayout.IntSlider("Brush size (cells)", brush, 1, 8);
        if (tool == VoxelTool.Box)
            boxHeight = EditorGUILayout.IntSlider("Box height (cells)", boxHeight, 1, 40);
        if (tool == VoxelTool.Vines)
            vines = EditorGUILayout.IntSlider("Vines (0 = none)", vines, 0, 3);
        workHeight = Mathf.Round(EditorGUILayout.FloatField(new GUIContent("Work plane height (m)", "Where clicks in empty space land; 0 = floor level"), workHeight) / S) * S;

        EditorGUILayout.Space(4f);
        CityKit.BlockDef current = block > 0 && block < kit.blocks.Count ? kit.blocks[block] : null;
        EditorGUILayout.LabelField("Block: " + (current != null ? current.name : "(none)"), EditorStyles.boldLabel);
        float width = Mathf.Max(120f, position.width - 28f);
        int perRow = Mathf.Max(1, Mathf.FloorToInt(width / 50f));
        for (int i = 1; i < kit.blocks.Count; i += perRow) {
            using (new EditorGUILayout.HorizontalScope()) {
                for (int j = i; j < Mathf.Min(kit.blocks.Count, i + perRow); j++)
                    BlockButton(j);
                GUILayout.FlexibleSpace();
            }
        }

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("New block type", EditorStyles.boldLabel);
        string[] tiles = kit.tiles.Select(t => t.name).ToArray();
        newTop = TilePopup("Top", newTop, tiles);
        newSideX = TilePopup("Side (X faces)", newSideX, tiles);
        newSideY = TilePopup("Side (Y faces)", newSideY, tiles);
        if (GUILayout.Button("Add / select this combination")) {
            Undo.RecordObject(kit, "Add block type");
            block = kit.FindOrAddBlock(newTop, newSideX, newSideY);
            EditorUtility.SetDirty(kit);
            OpenPreview();
        }
    }

    static string TilePopup(string label, string value, string[] tiles) {
        int index = Mathf.Max(0, Array.IndexOf(tiles, value));
        return tiles[EditorGUILayout.Popup(label, index, tiles)];
    }

    void BlockButton(int index) {
        CityKit.BlockDef def = kit.blocks[index];
        Rect rect = GUILayoutUtility.GetRect(46f, 46f, GUILayout.Width(46f), GUILayout.Height(46f));
        if (GUI.Button(rect, new GUIContent("", def.name)))
            block = index;
        // Top tile on the upper half, the side tile below: a tiny cut-away of the block
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, 40f, 20f), kit.TilePreview(def.top, true), ScaleMode.ScaleAndCrop);
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 23f, 40f, 20f), kit.TilePreview(def.sideY), ScaleMode.ScaleAndCrop);
        if (index == block)
            Outline(rect, new Color(0.42f, 0.9f, 0.8f));
    }

    static void Outline(Rect r, Color colour) {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 2f), colour);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), colour);
        EditorGUI.DrawRect(new Rect(r.x, r.y, 2f, r.height), colour);
        EditorGUI.DrawRect(new Rect(r.xMax - 2f, r.y, 2f, r.height), colour);
    }

    void PropsGUI() {
        EditorGUILayout.HelpBox("Click to place the selected sprite on whatever is under the cursor. Click a prop to select it, drag to move, " +
                                "Delete removes it, Shift-click deletes directly.", MessageType.None);
        propSolid = EditorGUILayout.Toggle(new GUIContent("Solid", "Blocks movement and shots"), propSolid);
        propHanging = EditorGUILayout.Toggle(new GUIContent("Hanging", "Hangs below the point (lanterns, laundry)"), propHanging);
        if (selected >= 0 && selected < layout.props.Count) {
            RoomLayout.Prop prop = layout.props[selected];
            EditorGUILayout.LabelField("Selected: " + prop.sprite, EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            Vector3 p = EditorGUILayout.Vector3Field("Position (z = height)", prop.position);
            bool solid = EditorGUILayout.Toggle("Solid", prop.solid), hanging = EditorGUILayout.Toggle("Hanging", prop.hanging);
            if (EditorGUI.EndChangeCheck()) {
                Changed("Edit prop");
                prop.position = p;
                prop.solid = solid;
                prop.hanging = hanging;
                preview.RebuildContents();
            }
        }
        EditorGUILayout.Space(4f);
        spriteCategory = GUILayout.Toolbar(spriteCategory, new[] { "All", "Trees", "Bushes", "Props" });
        spriteFilter = EditorGUILayout.TextField("Filter", spriteFilter);
        string prefix = spriteCategory == 1 ? "tree/" : spriteCategory == 2 ? "bush/" : spriteCategory == 3 ? "prop/" : "";
        float width = Mathf.Max(120f, position.width - 28f);
        int perRow = Mathf.Max(1, Mathf.FloorToInt(width / 62f));
        var shown = new List<int>();
        for (int i = 0; i < kit.sprites.Count; i++) {
            string name = kit.sprites[i].name;
            if (name.StartsWith(prefix) && (spriteFilter.Length == 0 || name.IndexOf(spriteFilter, StringComparison.OrdinalIgnoreCase) >= 0))
                shown.Add(i);
        }
        EditorGUILayout.LabelField("Sprite: " + (string.IsNullOrEmpty(sprite) ? "(none)" : sprite), EditorStyles.boldLabel);
        for (int i = 0; i < shown.Count; i += perRow) {
            using (new EditorGUILayout.HorizontalScope()) {
                for (int j = i; j < Mathf.Min(shown.Count, i + perRow); j++) {
                    CityKit.SpriteDef def = kit.sprites[shown[j]];
                    Rect rect = GUILayoutUtility.GetRect(58f, 58f, GUILayout.Width(58f), GUILayout.Height(58f));
                    if (GUI.Button(rect, new GUIContent("", def.name))) {
                        sprite = def.name;
                        propSolid = def.solidRadius > 0f;
                        propHanging = def.name.Contains("lantern") || def.name.Contains("cloth") || def.name.Contains("chimes");
                        selected = -1;
                    }
                    GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 4f, 50f, 50f), kit.SpritePreview(shown[j]), ScaleMode.ScaleToFit);
                    if (def.name == sprite)
                        Outline(rect, new Color(0.42f, 0.9f, 0.8f));
                }
                GUILayout.FlexibleSpace();
            }
        }
    }

    void LightsGUI() {
        EditorGUILayout.HelpBox("Click to place a lamp's light above the surface under the cursor. Click to select, drag to move, Delete or " +
                                "Shift-click removes. Lights colour the room; lanterns and lamp posts are props you place separately.", MessageType.None);
        lightPreset = GUILayout.Toolbar(lightPreset, LightPresets.Select(p => p.name).ToArray());
        lightIntensity = EditorGUILayout.Slider("Intensity", lightIntensity, 0.2f, 3f);
        lightRadius = EditorGUILayout.Slider("Radius (m)", lightRadius, 0.5f, 6f);
        lightHeight = EditorGUILayout.Slider("Height above surface (m)", lightHeight, 0f, 8f);
        lightFlicker = EditorGUILayout.Toggle("Flicker", lightFlicker);
        if (selected >= 0 && selected < layout.lights.Count) {
            RoomLayout.PointLight light = layout.lights[selected];
            EditorGUILayout.LabelField("Selected light", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            Vector3 p = EditorGUILayout.Vector3Field("Position (z = height)", light.position);
            Vector3 c = EditorGUILayout.Vector3Field("Colour (r, g, b)", light.color);
            float intensity = EditorGUILayout.Slider("Intensity", light.intensity, 0.2f, 3f), radius = EditorGUILayout.Slider("Radius (m)", light.radius, 0.5f, 6f);
            bool flicker = EditorGUILayout.Toggle("Flicker", light.flicker);
            if (EditorGUI.EndChangeCheck()) {
                Changed("Edit light");
                light.position = p;
                light.color = c;
                light.intensity = intensity;
                light.radius = radius;
                light.flicker = flicker;
                preview.RebuildContents();
            }
        }
        EditorGUILayout.LabelField(layout.lights.Count + " / 32 lights");
    }

    void SpawnsGUI() {
        EditorGUILayout.HelpBox("Click the floor to add an enemy to the chosen wave. Click to select, drag to move, Delete or Shift-click removes. " +
                                "Waves spawn in order when the room starts; a room with no spawns is a safe zone with its exit open.", MessageType.None);
        spawnKind = (EnemyKind)GUILayout.Toolbar((int)spawnKind, Enum.GetNames(typeof(EnemyKind)));
        spawnWave = EditorGUILayout.IntSlider("Wave", spawnWave + 1, 1, 6) - 1;
        for (int w = 0; w < layout.WaveCount; w++) {
            var counts = layout.spawns.Where(s => s.wave == w).GroupBy(s => s.kind).Select(g => g.Count() + " " + g.Key);
            EditorGUILayout.LabelField("Wave " + (w + 1), string.Join(", ", counts));
        }
        if (layout.spawns.Count > 0 && GUILayout.Button("Clear wave " + (spawnWave + 1))) {
            Changed("Clear wave");
            layout.spawns.RemoveAll(s => s.wave == spawnWave);
            selected = -1;
        }
    }

    void MarkersGUI() {
        EditorGUILayout.HelpBox("Click the floor to set the chosen marker. The exit is a gate that stays shut until the last wave is beaten.", MessageType.None);
        marker = (Marker)GUILayout.Toolbar((int)marker, new[] { "Player start", "Exit" });
        EditorGUI.BeginChangeCheck();
        Vector2 start = EditorGUILayout.Vector2Field("Player start", layout.playerStart);
        Vector2 exit = EditorGUILayout.Vector2Field("Exit", layout.exitPosition);
        bool turned = EditorGUILayout.Toggle("Exit spans the X axis", Mathf.Abs(layout.exitRotation) > 45f);
        bool noExit = EditorGUILayout.Toggle("No exit", layout.noExit);
        if (EditorGUI.EndChangeCheck()) {
            Changed("Edit markers");
            layout.playerStart = start;
            layout.exitPosition = exit;
            layout.exitRotation = turned ? 90f : 0f;
            layout.noExit = noExit;
        }
    }

    void RoomGUI() {
        var serialized = new SerializedObject(layout);
        EditorGUILayout.PropertyField(serialized.FindProperty("displayName"));
        string[] tiers = kit.tiers.Select(t => t.name).ToArray();
        int tier = Mathf.Max(0, Array.IndexOf(tiers, layout.tier));
        using (new EditorGUILayout.HorizontalScope()) {
            tier = EditorGUILayout.Popup("Tier preset", tier, tiers);
            if (GUILayout.Button("Apply", GUILayout.Width(60f)) && tiers.Length > 0) {
                serialized.ApplyModifiedProperties();
                Changed("Apply tier");
                layout.tier = tiers[tier];
                layout.look = kit.tiers[tier].look.Clone();
                serialized.Update();
                preview.RebuildContents();
                preview.Activate();
            }
        }
        EditorGUILayout.PropertyField(serialized.FindProperty("look"), new GUIContent("Look (lighting, fog, motes)"), true);
        EditorGUILayout.PropertyField(serialized.FindProperty("boxes"), new GUIContent("Detail boxes (thin / far scenery)"), true);
        EditorGUILayout.PropertyField(serialized.FindProperty("wires"), true);
        if (serialized.ApplyModifiedProperties()) {
            preview.RebuildContents();
            preview.Activate();
        }

        EditorGUILayout.Space(6f);
        VoxelGrid grid = preview != null ? preview.Grid : null;
        if (grid != null) {
            Vector3Int d = grid.Dimensions;
            EditorGUILayout.LabelField("Voxels", grid.CountSolid() + " solid in " + d.x + " × " + d.y + " × " + d.z + " cells (" + d.x * S + " × " + d.y * S + " × " + d.z * S + " m)");
        }
        foreach (string problem in Validate())
            EditorGUILayout.HelpBox(problem, MessageType.Warning);

        bool inRun = kit.runRooms.Contains(layout);
        using (new EditorGUILayout.HorizontalScope()) {
            if (GUILayout.Button(inRun ? "Remove from the city run" : "Add to the city run")) {
                Undo.RecordObject(kit, "Change city run");
                if (inRun) kit.runRooms.Remove(layout);
                else kit.runRooms.Add(layout);
                EditorUtility.SetDirty(kit);
            }
            if (GUILayout.Button("Rebuild City Demo scene")) {
                AssetDatabase.SaveAssets();
                ClosePreview();
                CitySceneBuilder.BuildFromMenu();
                OpenPreview();
            }
        }
        if (inRun)
            EditorGUILayout.LabelField("Room " + (kit.runRooms.IndexOf(layout) + 1) + " of " + kit.runRooms.Count + " in the run (order: CityKit > Run Rooms)");
    }

    // Things that would break the room in play
    List<string> Validate() {
        var problems = new List<string>();
        if (preview == null || preview.Grid == null)
            return problems;
        // Checked against what play will build: voxels, solid props and the locked gate
        var withoutGate = RoomMap.ForPlay(layout, kit, false);
        int[] toExit = withoutGate.Distances(layout.playerStart, 1, out _);
        RoomMap map = RoomMap.ForPlay(layout, kit, true);
        int[] reach = map.Distances(layout.playerStart, 1, out Vector2Int startCell);
        if ((RoomMap.Center(startCell) - layout.playerStart).magnitude > 1.5f)
            problems.Add("The player start isn't on open floor.");
        bool Reachable(Vector2 p) {
            Vector2Int c = RoomMap.CellOf(p);
            return map.Contains(c.x, c.y) && reach[map.Index(c)] >= 0;
        }
        Vector2Int exitCell = RoomMap.CellOf(layout.exitPosition);
        if (!layout.noExit && !(withoutGate.Contains(exitCell.x, exitCell.y) && toExit[withoutGate.Index(exitCell)] >= 0))
            problems.Add("The exit can't be reached from the player start.");
        int stranded = layout.spawns.Count(s => !Reachable(s.position));
        if (stranded > 0)
            problems.Add(stranded + " spawn(s) are inside scenery or can't reach the player.");
        return problems;
    }

    void CreateLayout() {
        string path = EditorUtility.SaveFilePanelInProject("New room layout", "NewRoom", "asset", "Where to save the room", CityMockImporter.RoomFolder);
        if (string.IsNullOrEmpty(path))
            return;
        var created = CreateInstance<RoomLayout>();
        created.displayName = System.IO.Path.GetFileNameWithoutExtension(path);
        if (kit.tiers.Count > 0) {
            created.tier = kit.tiers[Mathf.Min(2, kit.tiers.Count - 1)].name;
            created.look = kit.Tier(created.tier).look.Clone();
        }
        // A 16 x 12 m slab to start from
        var grid = new VoxelGrid();
        int floor = Mathf.Max(1, kit.BlockIndex("concrete / plaza top"));
        if (floor <= 1) floor = kit.FindOrAddBlock("plaza", "concrete", "concrete");
        grid.Fill(new Vector3Int(0, 0, -2), new Vector3Int(32, 24, 0), VoxelGrid.Make(floor));
        created.SaveGrid(grid);
        created.playerStart = new Vector2(3f, 6f);
        created.exitPosition = new Vector2(14f, 6f);
        AssetDatabase.CreateAsset(created, path);
        AssetDatabase.SaveAssets();
        SetLayout(created);
    }

    void Playtest() {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        AssetDatabase.SaveAssets();
        ClosePreview();
        CitySceneBuilder.BuildPlaytest(layout);
        EditorApplication.isPlaying = true;
    }

    // ---------------------------------------------------------------- scene view

    // Room space is z-up; the preview sits at PreviewPosition with height on -Z
    static Vector3 ToRoom(Vector3 world) {
        Vector3 local = world - PreviewPosition;
        return new Vector3(local.x, local.y, -local.z);
    }

    static Matrix4x4 RoomMatrix => Matrix4x4.TRS(PreviewPosition, Quaternion.identity, new Vector3(1f, 1f, -1f));

    void OnSceneGUI(SceneView view) {
        if (preview == null || layout == null || EditorApplication.isPlaying)
            return;
        if (VoxelRoom.Active != preview)
            preview.Activate();
        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout && mode != Mode.Room)
            HandleUtility.AddDefaultControl(id);
        view.wantsMouseMove = true;

        Ray worldRay = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        Vector3 origin = ToRoom(worldRay.origin), direction = new Vector3(worldRay.direction.x, worldRay.direction.y, -worldRay.direction.z);

        using (new Handles.DrawingScope(RoomMatrix)) {
            DrawRoomOverlay();
            switch (mode) {
                case Mode.Voxels: VoxelScene(e, id, origin, direction); break;
                case Mode.Props: ItemScene(e, id, origin, direction, layout.props.Count, i => layout.props[i].position, PlaceProp, MoveItem, DeleteItem); break;
                case Mode.Lights: ItemScene(e, id, origin, direction, layout.lights.Count, i => layout.lights[i].position, PlaceLight, MoveItem, DeleteItem); break;
                case Mode.Spawns: ItemScene(e, id, origin, direction, layout.spawns.Count, i => (Vector3)layout.spawns[i].position, PlaceSpawn, MoveItem, DeleteItem); break;
                case Mode.Markers: MarkerScene(e, id, origin, direction); break;
            }
        }
        if (e.type == EventType.MouseMove)
            view.Repaint();
    }

    void DrawRoomOverlay() {
        VoxelGrid grid = preview.Grid;
        if (grid == null)
            return;
        Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;

        if (showWalkable && preview.Map != null) {
            DrawCells(preview.Map.Rectangles(RoomMap.Kind.Floor), new Color(0.3f, 1f, 0.5f, 0.16f));
            DrawCells(preview.Map.Rectangles(RoomMap.Kind.Obstacle), new Color(1f, 0.3f, 0.3f, 0.22f));
            DrawCells(preview.Map.Rectangles(RoomMap.Kind.Pit, 3), new Color(0.3f, 0.5f, 1f, 0.22f));
        }

        // Markers are always visible so every mode shows the whole plan
        Handles.color = new Color(0.4f, 1f, 0.6f);
        Handles.DrawWireDisc(layout.playerStart, Vector3.forward, 0.5f);
        Handles.Label((Vector3)layout.playerStart + new Vector3(0f, 0f, 1.2f), "START");
        if (!layout.noExit) {
            Handles.color = new Color(1f, 0.5f, 0.9f);
            Quaternion turn = Quaternion.Euler(0f, 0f, layout.exitRotation);
            Vector3 c = layout.exitPosition, a = turn * new Vector3(0.4f, 1.2f, 0f), b = turn * new Vector3(-0.4f, 1.2f, 0f);
            Handles.DrawPolyLine(c + a, c + b, c - a, c - b, c + a);
            Handles.Label(c + new Vector3(0f, 0f, 1.6f), "EXIT");
        }
        for (int i = 0; i < layout.spawns.Count; i++) {
            RoomLayout.Spawn spawn = layout.spawns[i];
            Handles.color = WaveColors[spawn.wave % WaveColors.Length] * (mode == Mode.Spawns ? 1f : 0.6f);
            Handles.DrawWireDisc(spawn.position, Vector3.forward, mode == Mode.Spawns && i == selected ? 0.6f : 0.4f);
            if (mode == Mode.Spawns || mode == Mode.Markers)
                Handles.Label((Vector3)spawn.position + new Vector3(0f, 0f, 0.9f), spawn.kind.ToString().Substring(0, 2) + (spawn.wave + 1));
        }
        if (mode == Mode.Lights) {
            for (int i = 0; i < layout.lights.Count; i++) {
                RoomLayout.PointLight light = layout.lights[i];
                Handles.color = new Color(light.color.x, light.color.y, light.color.z, 1f);
                Handles.DrawWireDisc(light.position, Vector3.forward, i == selected ? light.radius : 0.25f);
                Handles.DrawLine(light.position, new Vector3(light.position.x, light.position.y, light.position.z - lightHeight));
            }
        }
        if (mode == Mode.Props && selected >= 0 && selected < layout.props.Count) {
            Handles.color = new Color(0.42f, 0.9f, 0.8f);
            Handles.DrawWireDisc(layout.props[selected].position, Vector3.forward, 0.45f);
        }
    }

    static void DrawCells(List<RectInt> rects, Color colour) {
        foreach (RectInt r in rects) {
            Vector3 a = new Vector3(r.xMin * S, r.yMin * S, 0.02f), b = new Vector3(r.xMax * S, r.yMin * S, 0.02f);
            Vector3 c = new Vector3(r.xMax * S, r.yMax * S, 0.02f), d = new Vector3(r.xMin * S, r.yMax * S, 0.02f);
            Handles.DrawSolidRectangleWithOutline(new[] { a, b, c, d }, colour, Color.clear);
        }
    }

    // What the mouse ray hits: a voxel face, or else the work plane
    Pick PickVoxel(Vector3 origin, Vector3 direction) {
        var pick = new Pick();
        VoxelGrid grid = preview.Grid;
        if (grid.Raycast(origin, direction, 2000f, out Vector3Int cell, out Vector3Int normal)) {
            if (normal == Vector3Int.zero)
                normal = new Vector3Int(0, 0, 1);
            int axis = normal.x != 0 ? 0 : normal.y != 0 ? 1 : 2;
            float plane = (cell[axis] + (normal[axis] > 0 ? 1 : 0)) * S;
            float t = (plane - origin[axis]) / direction[axis];
            pick.valid = true;
            pick.solid = true;
            pick.cell = cell;
            pick.normal = normal;
            pick.point = origin + direction * t;
            return pick;
        }
        if (Mathf.Abs(direction.z) < 1e-5f)
            return pick;
        float distance = (workHeight - origin.z) / direction.z;
        if (distance < 0f)
            return pick;
        pick.point = origin + direction * distance;
        pick.valid = true;
        pick.normal = new Vector3Int(0, 0, 1);
        // As if clicking the top of a cell two layers down: what gets added ends up with its
        // top on the work plane, so at height 0 empty space becomes floor
        pick.cell = new Vector3Int(Mathf.FloorToInt(pick.point.x / S), Mathf.FloorToInt(pick.point.y / S), Mathf.RoundToInt(workHeight / S) - 2);
        return pick;
    }

    // The cell under the ray on the stroke's locked layer
    Vector3Int CellOnLock(Vector3 origin, Vector3 direction) {
        float t = Mathf.Abs(direction[lockAxis]) < 1e-6f ? 0f : (lockPlane - origin[lockAxis]) / direction[lockAxis];
        Vector3 p = origin + direction * t;
        var cell = new Vector3Int(Mathf.FloorToInt(p.x / S), Mathf.FloorToInt(p.y / S), Mathf.FloorToInt(p.z / S));
        cell[lockAxis] = lockLayer;
        return cell;
    }

    // Brush footprint around a cell, flat against the face being worked on
    void BrushBounds(Vector3Int centre, int axis, out Vector3Int min, out Vector3Int max) {
        min = centre;
        max = centre;
        for (int a = 0; a < 3; a++) {
            if (a == axis)
                continue;
            min[a] = centre[a] - (brush - 1) / 2;
            max[a] = centre[a] + brush / 2;
        }
    }

    void VoxelScene(Event e, int id, Vector3 origin, Vector3 direction) {
        if (e.type == EventType.KeyDown && !e.control && !e.command) {
            bool used = true;
            if (e.keyCode == KeyCode.LeftBracket) brush = Mathf.Max(1, brush - 1);
            else if (e.keyCode == KeyCode.RightBracket) brush = Mathf.Min(8, brush + 1);
            else if (e.keyCode == KeyCode.Comma) workHeight -= S;
            else if (e.keyCode == KeyCode.Period) workHeight += S;
            else used = false;
            if (used) {
                e.Use();
                Repaint();
            }
        }
        if (e.alt)
            return;

        VoxelGrid grid = preview.Grid;
        Pick pick = PickVoxel(origin, direction);
        VoxelTool active = tool;
        if (active == VoxelTool.Add && e.shift) active = VoxelTool.Erase;
        if ((e.control || e.command) && !stroking) active = VoxelTool.Pick;
        // The box tool always starts from the layer in front of the face; Shift at release carves
        bool adds = active == VoxelTool.Add || active == VoxelTool.Box;

        // Hover outline
        if (!stroking && pick.valid) {
            int axis = pick.normal.x != 0 ? 0 : pick.normal.y != 0 ? 1 : 2;
            Vector3Int centre = adds ? pick.cell + pick.normal : pick.cell;
            BrushBounds(centre, axis, out Vector3Int lo, out Vector3Int hi);
            if (active == VoxelTool.Pick) { lo = pick.cell; hi = pick.cell; }
            if (!pick.solid && !adds)
                return;   // nothing there to erase or paint
            Handles.color = active == VoxelTool.Erase ? new Color(1f, 0.35f, 0.3f) : active == VoxelTool.Paint || active == VoxelTool.Vines ? new Color(1f, 0.85f, 0.3f) : new Color(0.42f, 0.9f, 0.8f);
            DrawCellBox(lo, hi);
        }
        if (stroking && tool == VoxelTool.Box) {
            BoxExtent(e.shift, out Vector3Int lo, out Vector3Int hi);
            Handles.color = e.shift ? new Color(1f, 0.35f, 0.3f) : new Color(0.42f, 0.9f, 0.8f);
            DrawCellBox(lo, hi);
        }

        if (e.type == EventType.MouseDown && e.button == 0 && pick.valid) {
            if (active == VoxelTool.Pick) {
                if (pick.solid) {
                    block = grid.Block(pick.cell.x, pick.cell.y, pick.cell.z);
                    Repaint();
                }
                e.Use();
                return;
            }
            if (!pick.solid && !adds)
                return;
            BeginStroke(pick, adds);
            GUIUtility.hotControl = id;
            boxAnchor = CellOnLock(origin, direction);
            boxCurrent = boxAnchor;
            if (tool != VoxelTool.Box)
                Stroke(active, boxAnchor);
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && stroking && GUIUtility.hotControl == id) {
            boxCurrent = CellOnLock(origin, direction);
            if (tool != VoxelTool.Box)
                Stroke(active == VoxelTool.Pick ? tool : active, boxCurrent);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && stroking && GUIUtility.hotControl == id) {
            EndStroke(e.shift);
            GUIUtility.hotControl = 0;
            e.Use();
        }
    }

    // A stroke works on one layer of cells: the one in front of the face that was clicked
    // (adding) or the clicked one (everything else), so dragging never tunnels or stacks
    void BeginStroke(Pick pick, bool adds) {
        Undo.RegisterCompleteObjectUndo(layout, tool + " voxels");
        stroking = true;
        strokeChanged = false;
        lockNormal = pick.normal;
        lockAxis = pick.normal.x != 0 ? 0 : pick.normal.y != 0 ? 1 : 2;
        lockPlane = pick.solid ? (pick.cell[lockAxis] + (pick.normal[lockAxis] > 0 ? 1 : 0)) * S : pick.point[lockAxis];
        lockLayer = adds ? pick.cell[lockAxis] + pick.normal[lockAxis] : pick.cell[lockAxis];
        dirtyMin = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
        dirtyMax = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
        boxAnchor = pick.cell;
        boxAnchor[lockAxis] = lockLayer;
        boxCurrent = boxAnchor;
    }

    // Applies the box (if that's the tool) and writes the stroke into the layout asset
    void EndStroke(bool carve) {
        VoxelGrid grid = preview.Grid;
        if (tool == VoxelTool.Box) {
            BoxExtent(carve, out Vector3Int lo, out Vector3Int hi);
            grid.Fill(lo, hi + Vector3Int.one, carve ? (ushort)0 : VoxelGrid.Make(block));
            Touch(lo, hi);
        }
        stroking = false;
        if (strokeChanged) {
            layout.SaveGrid(grid);
            EditorUtility.SetDirty(layout);
            preview.RebuildCells(dirtyMin, dirtyMax);
            preview.RefreshMap();
            Repaint();
        }
    }

    // The box tool's cells: the dragged rectangle, boxHeight cells out from the face (or in, when carving)
    void BoxExtent(bool carve, out Vector3Int lo, out Vector3Int hi) {
        lo = Vector3Int.Min(boxAnchor, boxCurrent);
        hi = Vector3Int.Max(boxAnchor, boxCurrent);
        int sign = lockNormal[lockAxis] >= 0 ? 1 : -1;
        int first = carve ? lockLayer - sign : lockLayer;
        int last = first + (carve ? -sign : sign) * (boxHeight - 1);
        lo[lockAxis] = Mathf.Min(first, last);
        hi[lockAxis] = Mathf.Max(first, last);
    }

    void Stroke(VoxelTool active, Vector3Int centre) {
        VoxelGrid grid = preview.Grid;
        BrushBounds(centre, lockAxis, out Vector3Int lo, out Vector3Int hi);
        bool any = false;
        for (int x = lo.x; x <= hi.x; x++) {
            for (int y = lo.y; y <= hi.y; y++) {
                for (int z = lo.z; z <= hi.z; z++) {
                    ushort old = grid.Get(x, y, z);
                    ushort value = old;
                    switch (active) {
                        case VoxelTool.Add: if (VoxelGrid.BlockOf(old) == 0) value = VoxelGrid.Make(block); break;
                        case VoxelTool.Erase: value = 0; break;
                        case VoxelTool.Paint: if (VoxelGrid.BlockOf(old) != 0) value = VoxelGrid.Make(block, VoxelGrid.VinesOf(old)); break;
                        case VoxelTool.Vines: if (VoxelGrid.BlockOf(old) != 0) value = VoxelGrid.Make(VoxelGrid.BlockOf(old), vines); break;
                    }
                    if (value != old && grid.Set(x, y, z, value))
                        any = true;
                }
            }
        }
        if (any) {
            Touch(lo, hi);
            preview.RebuildCells(lo, hi);
        }
    }

    void Touch(Vector3Int lo, Vector3Int hi) {
        strokeChanged = true;
        dirtyMin = Vector3Int.Min(dirtyMin, lo);
        dirtyMax = Vector3Int.Max(dirtyMax, hi);
    }

    static void DrawCellBox(Vector3Int lo, Vector3Int hi) {
        Vector3 min = (Vector3)lo * S, max = (Vector3)(hi + Vector3Int.one) * S;
        Handles.DrawWireCube((min + max) * 0.5f, max - min);
    }

    // ---------------------------------------------------------------- props, lights, spawns

    // Shared click / drag / delete handling for lists of placed things
    void ItemScene(Event e, int id, Vector3 origin, Vector3 direction, int count, Func<int, Vector3> positionOf,
                   Action<Pick> place, Action<int, Pick> move, Action<int> delete) {
        if (e.alt)
            return;
        Pick pick = PickVoxel(origin, direction);
        if (pick.valid) {
            Handles.color = new Color(0.42f, 0.9f, 0.8f, 0.9f);
            Handles.DrawWireDisc(pick.point, Vector3.forward, 0.2f);
        }

        // Nearest item to the cursor on screen
        int hover = -1;
        float best = 14f;
        for (int i = 0; i < count; i++) {
            float d = (HandleUtility.WorldToGUIPoint(positionOf(i)) - e.mousePosition).magnitude;
            if (d < best) {
                best = d;
                hover = i;
            }
        }

        if (e.type == EventType.MouseDown && e.button == 0) {
            if (hover >= 0 && e.shift) {
                delete(hover);
                selected = -1;
            }
            else if (hover >= 0) {
                selected = hover;
                dragging = true;
                GUIUtility.hotControl = id;
            }
            else if (pick.valid) {
                place(pick);
                selected = -1;
            }
            Repaint();
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && dragging && GUIUtility.hotControl == id && selected >= 0 && pick.valid) {
            move(selected, pick);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && dragging) {
            dragging = false;
            GUIUtility.hotControl = 0;
            preview.RebuildContents();
            e.Use();
        }
        else if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && selected >= 0 && selected < count) {
            delete(selected);
            selected = -1;
            Repaint();
            e.Use();
        }
    }

    static Vector3 Snap(Vector3 p, float step) => new Vector3(Mathf.Round(p.x / step) * step, Mathf.Round(p.y / step) * step, Mathf.Round(p.z / 0.05f) * 0.05f);

    void PlaceProp(Pick pick) {
        if (kit.SpriteIndex(sprite) < 0)
            return;
        Changed("Place prop");
        layout.props.Add(new RoomLayout.Prop { sprite = sprite, position = Snap(pick.point, 0.25f), solid = propSolid, hanging = propHanging });
        preview.RebuildContents();
    }

    void PlaceLight(Pick pick) {
        if (layout.lights.Count >= 32)
            return;
        Changed("Place light");
        Vector3 p = Snap(pick.point, 0.25f);
        p.z += lightHeight;
        layout.lights.Add(new RoomLayout.PointLight {
            position = p, color = LightPresets[lightPreset].colour, intensity = lightIntensity, radius = lightRadius, flicker = lightFlicker,
        });
        preview.RebuildContents();
        preview.Activate();
    }

    void PlaceSpawn(Pick pick) {
        Changed("Place spawn");
        Vector3 p = Snap(pick.point, 0.5f);
        layout.spawns.Add(new RoomLayout.Spawn { kind = spawnKind, wave = spawnWave, position = new Vector2(p.x, p.y) });
    }

    void MoveItem(int index, Pick pick) {
        Changed("Move");
        Vector3 p = Snap(pick.point, mode == Mode.Spawns ? 0.5f : 0.25f);
        if (mode == Mode.Props)
            layout.props[index].position = p;
        else if (mode == Mode.Lights)
            layout.lights[index].position = new Vector3(p.x, p.y, p.z + lightHeight);
        else if (mode == Mode.Spawns)
            layout.spawns[index].position = new Vector2(p.x, p.y);
    }

    void DeleteItem(int index) {
        Changed("Delete");
        if (mode == Mode.Props)
            layout.props.RemoveAt(index);
        else if (mode == Mode.Lights)
            layout.lights.RemoveAt(index);
        else if (mode == Mode.Spawns)
            layout.spawns.RemoveAt(index);
        preview.RebuildContents();
        if (mode == Mode.Lights)
            preview.Activate();
    }

    void MarkerScene(Event e, int id, Vector3 origin, Vector3 direction) {
        if (e.alt)
            return;
        Pick pick = PickVoxel(origin, direction);
        if (!pick.valid)
            return;
        Handles.color = marker == Marker.PlayerStart ? new Color(0.4f, 1f, 0.6f) : new Color(1f, 0.5f, 0.9f);
        Handles.DrawWireDisc(pick.point, Vector3.forward, 0.3f);
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0) {
            Changed("Move marker");
            Vector3 p = Snap(pick.point, 0.25f);
            if (marker == Marker.PlayerStart)
                layout.playerStart = new Vector2(p.x, p.y);
            else
                layout.exitPosition = new Vector2(p.x, p.y);
            Repaint();
            e.Use();
        }
    }
}
