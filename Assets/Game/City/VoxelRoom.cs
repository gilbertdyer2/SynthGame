using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// Builds a room from a RoomLayout when it is enabled: voxel chunk meshes, detail boxes, prop
// sprites, wires, light glows and motes, plus (in play mode) the gameplay side: obstacle and
// pit colliders, the exit door, the entry point and the waves, handed to the Room component
// on the same object. Nothing built here is saved with the scene, so editing the layout asset
// is all it takes to change a room. Also runs in edit mode (room editor preview, screenshots).
[ExecuteAlways]
[DefaultExecutionOrder(-100)]
public class VoxelRoom : MonoBehaviour
{
    // Lowered a touch so ground decals at z = 0 never z-fight the floor
    const float FloorDrop = 0.02f;
    const float DoorWidth = 2.4f;

    [SerializeField] RoomLayout layout;
    [SerializeField] CityKit kit;
    [Tooltip("Build every voxel face, not just the three the game camera sees (room editor)")]
    [SerializeField] bool allFaces;
    [SerializeField] string exitText = "EXIT";

    public static VoxelRoom Active { get; private set; }

    Transform built;
    Transform chunkRoot;
    VoxelGrid grid;
    VoxelMesher mesher;
    Mesh boxMesh;
    MeshFilter boxFilter;
    readonly Dictionary<Vector2Int, MeshFilter> chunks = new Dictionary<Vector2Int, MeshFilter>();
    readonly List<SpriteRenderer> glows = new List<SpriteRenderer>();
    Room room;

    static Mesh quad;
    static Sprite glowSprite;

    public RoomLayout Layout {
        get => layout;
        set => layout = value;
    }
    public CityKit Kit => kit != null ? kit : CityKit.Default;
    public VoxelGrid Grid => grid;
    public RoomMap Map { get; private set; }
    public bool AllFaces {
        get => allFaces;
        set => allFaces = value;
    }
    public string ExitText {
        get => exitText;
        set => exitText = value;
    }

    void OnEnable() {
        room = GetComponent<Room>();
        if (room != null)
            room.Entered += OnEntered;
        Rebuild();
        if (Active == null || !Active.isActiveAndEnabled)
            Activate();
    }

    void OnDisable() {
        if (room != null)
            room.Entered -= OnEntered;
        Teardown();
        if (Active == this)
            Active = null;
    }

    void OnEntered(Room entered) => Activate();

    void Update() {
        if (Active != this || !Application.isPlaying)
            return;
        CityLighting.Flicker(Time.time);
        for (int i = 0; i < glows.Count; i++) {
            if (glows[i] != null && layout.lights[i].flicker)
                glows[i].color = GlowColor(layout.lights[i], CityLighting.FlickerAmount(i, Time.time));
        }
    }

    // Makes this the room whose lighting, fog and lamps the city shaders use
    public void Activate() {
        if (layout == null || Kit == null)
            return;
        if (CityLighting.External && Application.isPlaying)
            return;
        Active = this;
        // A time or weather picked in the pause menu relights the room in its own palette
        CityLighting.Apply(Kit, Application.isPlaying ? Atmosphere.Adjust(Kit, layout.look) : layout.look, transform, layout.lights);
    }

    // ---------------------------------------------------------------- build

    public void Rebuild() {
        Teardown();
        if (layout == null || Kit == null)
            return;
        bool playing = Application.isPlaying;
        var builtGo = new GameObject("Built");
        if (!playing)
            builtGo.hideFlags = HideFlags.HideAndDontSave;
        built = builtGo.transform;
        built.SetParent(transform, false);

        grid = layout.LoadGrid();
        Map = new RoomMap(grid);
        mesher = new VoxelMesher(Kit);
        chunkRoot = Child("Voxels", built);
        chunkRoot.localPosition = new Vector3(0f, 0f, FloorDrop);
        for (int cx = Mathf.FloorToInt((float)grid.Min.x / VoxelMesher.ChunkSize); cx * VoxelMesher.ChunkSize < grid.Max.x; cx++) {
            for (int cy = Mathf.FloorToInt((float)grid.Min.y / VoxelMesher.ChunkSize); cy * VoxelMesher.ChunkSize < grid.Max.y; cy++)
                BuildChunk(new Vector2Int(cx, cy));
        }
        BuildBoxes();
        BuildProps();
        BuildWires();
        BuildGlows();
        BuildMotes();
        if (playing) {
            BuildColliders();
            ConfigureRoom();
        }
        if (Active == this)
            Activate();
    }

    void Teardown() {
        foreach (var filter in chunks.Values) {
            if (filter != null)
                Kill(filter.sharedMesh);
        }
        chunks.Clear();
        glows.Clear();
        Kill(boxMesh);
        boxMesh = null;
        boxFilter = null;
        if (built != null)
            Kill(built.gameObject);
        built = null;
        // Left over from a previous domain (edit mode): hidden children survive script reloads
        for (int i = transform.childCount - 1; i >= 0; i--) {
            Transform child = transform.GetChild(i);
            if (child.name == "Built")
                Kill(child.gameObject);
        }
    }

    static void Kill(Object o) {
        if (o == null)
            return;
        if (Application.isPlaying)
            Destroy(o);
        else
            DestroyImmediate(o);
    }

    Transform Child(string name, Transform parent) {
        var go = new GameObject(name);
        go.hideFlags = parent.gameObject.hideFlags;
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    MeshFilter MeshObject(string name, Transform parent, Material material) {
        Transform t = Child(name, parent);
        var filter = t.gameObject.AddComponent<MeshFilter>();
        var renderer = t.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return filter;
    }

    void BuildChunk(Vector2Int chunk) {
        chunks.TryGetValue(chunk, out MeshFilter filter);
        Mesh mesh = mesher.BuildChunk(grid, chunk.x, chunk.y, allFaces, filter != null ? filter.sharedMesh : null);
        if (mesh == null || mesh.vertexCount == 0) {
            if (filter != null)
                filter.gameObject.SetActive(false);
            return;
        }
        if (filter == null) {
            filter = MeshObject("Chunk " + chunk.x + "," + chunk.y, chunkRoot, Kit.BlockMaterial);
            chunks[chunk] = filter;
        }
        filter.gameObject.SetActive(true);
        filter.sharedMesh = mesh;
    }

    // Re-meshes the chunks touched by an edit to cells min..max (inclusive); the room editor
    // edits Grid directly and calls this
    public void RebuildCells(Vector3Int min, Vector3Int max) {
        if (grid == null || mesher == null)
            return;
        // Neighbours matter for occlusion and hidden faces, so widen by one cell
        int c = VoxelMesher.ChunkSize;
        for (int cx = Mathf.FloorToInt((min.x - 1f) / c); cx <= Mathf.FloorToInt((max.x + 1f) / c); cx++) {
            for (int cy = Mathf.FloorToInt((min.y - 1f) / c); cy <= Mathf.FloorToInt((max.y + 1f) / c); cy++)
                BuildChunk(new Vector2Int(cx, cy));
        }
    }

    // Recomputes floor / pit / obstacle cells after the grid was edited
    public RoomMap RefreshMap() {
        if (grid != null)
            Map = new RoomMap(grid);
        return Map;
    }

    // Rebuilds everything except the voxel meshes (props, boxes, wires, glows)
    public void RebuildContents() {
        if (built == null) {
            Rebuild();
            return;
        }
        foreach (string name in new[] { "Props", "Wires", "Glows", "Motes" }) {
            Transform old = built.Find(name);
            if (old != null)
                Kill(old.gameObject);
        }
        glows.Clear();
        BuildBoxes();
        BuildProps();
        BuildWires();
        BuildGlows();
        BuildMotes();
        if (Active == this)
            Activate();
    }

    void BuildBoxes() {
        boxMesh = mesher.BuildBoxes(layout.boxes, allFaces, boxMesh);
        if (boxFilter == null && boxMesh != null && boxMesh.vertexCount > 0) {
            boxFilter = MeshObject("Detail Boxes", built, Kit.BlockMaterial);
            boxFilter.transform.localPosition = new Vector3(0f, 0f, FloorDrop);
        }
        if (boxFilter != null)
            boxFilter.sharedMesh = boxMesh;
    }

    static Mesh Quad {
        get {
            if (quad == null) {
                // Stands on its bottom edge and faces the camera inside an upright frame
                quad = new Mesh { name = "City Sprite Quad", hideFlags = HideFlags.HideAndDontSave };
                quad.SetVertices(new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) });
                quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
                quad.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
                quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                quad.RecalculateBounds();
            }
            return quad;
        }
    }

    // World size of a prop sprite: each sprite pixel is `pixelSize` pixels of the 270-line view
    public static Vector2 SpriteSize(CityKit.SpriteDef def) {
        float pixel = (def.pixelSize > 0f ? def.pixelSize : 2f) / PixelView.PixelsPerMetre;
        return new Vector2(def.width * pixel, def.height * pixel * View.UprightStretch);
    }

    void BuildProps() {
        Transform root = Child("Props", built);
        for (int i = 0; i < layout.props.Count; i++) {
            RoomLayout.Prop prop = layout.props[i];
            int index = Kit.SpriteIndex(prop.sprite);
            if (index < 0)
                continue;
            CityKit.SpriteDef def = Kit.sprites[index];
            Vector2 size = SpriteSize(def);
            Vector3 position = prop.position;
            if (prop.hanging)
                position.z -= size.y;
            MeshFilter filter = MeshObject(def.name, root, Kit.SpriteMaterial(index));
            filter.sharedMesh = Quad;
            Transform t = filter.transform;
            t.localPosition = RoomLayout.ToLocal(position) + new Vector3(0f, 0f, FloorDrop);
            t.localRotation = View.UprightRotation;
            t.localScale = new Vector3(size.x, size.y, 1f);
            if (prop.solid && Application.isPlaying) {
                Transform solid = Child("Solid", root);
                solid.localPosition = new Vector3(prop.position.x, prop.position.y, 0f);
                solid.gameObject.AddComponent<CircleCollider2D>().radius = def.solidRadius > 0f ? def.solidRadius : 0.3f;
            }
        }
    }

    void BuildWires() {
        if (layout.wires.Count == 0)
            return;
        Transform root = Child("Wires", built);
        Color colour = Kit.ColorOf(0);
        colour.a = 1f;
        foreach (RoomLayout.Wire wire in layout.wires) {
            var line = Child("Wire", root).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = RuntimeArt.SceneryMaterial;
            line.useWorldSpace = false;
            line.widthMultiplier = 1.2f / PixelView.PixelsPerMetre;
            line.startColor = colour;
            line.endColor = colour;
            line.shadowCastingMode = ShadowCastingMode.Off;
            const int segments = 14;
            line.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++) {
                float s = i / (float)segments;
                Vector3 p = Vector3.Lerp(wire.from, wire.to, s);
                p.z -= wire.sag * 4f * s * (1f - s);
                line.SetPosition(i, RoomLayout.ToLocal(p));
            }
        }
    }

    static Sprite GlowSprite {
        get {
            if (glowSprite == null) {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                float centre = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++) {
                    for (int x = 0; x < size; x++) {
                        float d = Mathf.Clamp01(Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre)) / centre);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, (1f - d) * (1f - d)));
                    }
                }
                texture.Apply();
                glowSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                glowSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            return glowSprite;
        }
    }

    static Color GlowColor(RoomLayout.PointLight light, float flicker) {
        float peak = Mathf.Max(0.01f, Mathf.Max(light.color.x, Mathf.Max(light.color.y, light.color.z)));
        return new Color(light.color.x / peak, light.color.y / peak, light.color.z / peak, Mathf.Clamp01(0.085f * light.intensity * flicker));
    }

    // Soft pools of light around lamps, drawn at full resolution over the pixel world
    void BuildGlows() {
        Transform root = Child("Glows", built);
        foreach (RoomLayout.PointLight light in layout.lights) {
            if (light.position.z < -3f) {
                // Lamps of the city below: the overlay can't hide a glow behind the cliff
                glows.Add(null);
                continue;
            }
            var renderer = Child("Glow", root).gameObject.AddComponent<SpriteRenderer>();
            renderer.gameObject.layer = PixelView.OverlayLayer;
            renderer.sprite = GlowSprite;
            renderer.color = GlowColor(light, 1f);
            renderer.sortingOrder = -20;
            renderer.transform.localPosition = RoomLayout.ToLocal(light.position);
            renderer.transform.localRotation = View.UprightRotation;
            float size = light.radius * 1.35f;
            renderer.transform.localScale = new Vector3(size, size * View.UprightStretch, 1f);
            glows.Add(renderer);
        }
    }

    // Fireflies / dust / petals drifting through the playable area, also at full resolution
    void BuildMotes() {
        TierLook look = layout.look;
        Rect floor = Map.FloorBounds();
        if (look.moteCount <= 0 || floor.width <= 0f)
            return;
        Transform root = Child("Motes", built);
        root.gameObject.layer = PixelView.OverlayLayer;
        root.localPosition = new Vector3(floor.center.x, floor.center.y, -1.6f);
        var particles = root.gameObject.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.prewarm = true;
        main.maxParticles = look.moteCount * 2;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.08f);
        main.startColor = look.moteColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.rateOverTime = look.moteCount / 7f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(floor.width + 4f, floor.height + 4f, 3f);
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        float rise = look.motesRise ? -0.12f : 0.3f;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        velocity.z = new ParticleSystem.MinMaxCurve(rise - 0.1f, rise + 0.1f);
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.4f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = RuntimeArt.SpriteMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- gameplay

    void BuildColliders() {
        Transform root = Child("Colliders", built);
        Transform solid = Child("Obstacles", root);
        foreach (RectInt rect in Map.Rectangles(RoomMap.Kind.Obstacle))
            AddBox(solid, rect);
        // Pits only matter where someone could walk into them
        Transform pits = Child("Pits", root);
        foreach (RectInt rect in Map.Rectangles(RoomMap.Kind.Pit, 3))
            AddBox(pits, rect);
        pits.gameObject.AddComponent<LowObstacle>();

        foreach (RoomLayout.DetailBox box in layout.boxes) {
            if (!box.solid)
                continue;
            Vector3 min = Vector3.Min(box.min, box.max), max = Vector3.Max(box.min, box.max);
            var collider = solid.gameObject.AddComponent<BoxCollider2D>();
            collider.offset = new Vector2((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f);
            collider.size = new Vector2(max.x - min.x, max.y - min.y);
        }
    }

    static void AddBox(Transform parent, RectInt cells) {
        var collider = parent.gameObject.AddComponent<BoxCollider2D>();
        collider.offset = new Vector2(cells.center.x, cells.center.y) * VoxelGrid.Size;
        collider.size = new Vector2(cells.width, cells.height) * VoxelGrid.Size;
    }

    void ConfigureRoom() {
        if (room == null)
            return;
        Transform entry = Child("Entry", built);
        entry.localPosition = layout.playerStart;

        RoomDoor door = layout.noExit ? null : BuildDoor();

        var waves = new List<Room.Wave>();
        foreach (RoomLayout.Spawn spawn in layout.spawns) {
            while (waves.Count <= spawn.wave)
                waves.Add(new Room.Wave());
            GameObject prefab = (int)spawn.kind < Kit.enemyPrefabs.Length ? Kit.enemyPrefabs[(int)spawn.kind] : null;
            if (prefab != null)
                waves[spawn.wave].spawns.Add(new Room.SpawnEntry { prefab = prefab, position = spawn.position });
        }

        Rect floor = Map.FloorBounds();
        if (floor.width <= 0f)
            floor = new Rect(layout.playerStart - Vector2.one * 8f, Vector2.one * 16f);
        // A margin so the nav grid also covers the pit ring around the floor
        room.Configure(layout.displayName, Rect.MinMaxRect(floor.xMin - 1f, floor.yMin - 1f, floor.xMax + 1f, floor.yMax + 1f), entry, door, waves);
    }

    // A gate standing on the floor: a solid slab while locked, walk through it once open
    RoomDoor BuildDoor() {
        Transform root = Child("Exit Door", built);
        root.localPosition = layout.exitPosition;
        root.localRotation = Quaternion.Euler(0f, 0f, layout.exitRotation);
        var blocker = root.gameObject.AddComponent<BoxCollider2D>();
        blocker.size = new Vector2(0.8f, DoorWidth);
        var trigger = root.gameObject.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(0.7f, DoorWidth);

        var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Visual";
        Kill(slab.GetComponent<Collider>());
        slab.transform.SetParent(root, false);
        const float height = 1.3f;
        slab.transform.localPosition = new Vector3(0f, 0f, -height * 0.5f);
        slab.transform.localScale = new Vector3(0.5f, DoorWidth, height);
        var renderer = slab.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = RuntimeArt.SpriteMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        var labelGo = new GameObject("Label");
        labelGo.layer = PixelView.OverlayLayer;
        labelGo.transform.SetParent(built, false);
        labelGo.transform.localPosition = (Vector3)layout.exitPosition + View.ScreenUp(height + 0.5f);
        var label = labelGo.AddComponent<TextMeshPro>();
        label.fontSize = 2.6f;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.color = new Color(1f, 1f, 1f, 0.85f);
        label.sortingOrder = 50;
        label.rectTransform.sizeDelta = new Vector2(8f, 2f);
        View.Stand(labelGo.transform);

        var door = root.gameObject.AddComponent<RoomDoor>();
        door.Setup(blocker, renderer, label, exitText);
        return door;
    }
}
