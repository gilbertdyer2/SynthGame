using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A generated city stretch standing in the scene: geometry (StretchMesher), authored variant rooms
// (VoxelMesher), prop sprites, wires, lamps, the colliders of its walk map, a Room per fight and a
// Veil per opening. While it runs it is the level: it gives Ground its heights, engages a room when
// you walk into it (its veils rise, its waves start) and lowers the veils when it is cleared,
// dissolves the roof and front walls of the building you are in (and the camera-side block of an
// alley) while darkening the world outside, keeps the 32 nearest lamps lit, and keeps the fog
// anchored to the floor you stand on. Generator space maps to the world as (x, -y), height -Z,
// offset by this object's position.
public class StretchWorld : MonoBehaviour
{
    public const float FloorDrop = 0.02f;
    const float EngageInset = 0.9f;
    // A room's first wave is stood in it (dormant) once you are this close to it
    const float PrepareRange = 26f;
    const int MaxLights = 32;

    public static StretchWorld Active { get; private set; }

    public Stretch Stretch { get; private set; }
    public IReadOnlyList<Room> Rooms => rooms;
    public Room Finale { get; private set; }
    public Vector2 StartPosition { get; private set; }
    // The fight you are in, or the last room you stood in
    public Room CurrentRoom { get; private set; }
    public StretchRoom CurrentStretchRoom { get; private set; }
    public bool FinaleCleared => Finale != null && Finale.State == Room.Phase.Cleared;
    public event Action<Room> RoomCleared;

    class Shape
    {
        public int id;
        public GRect area;            // where standing means "inside"
        public GRect body;            // the closed geometry, for the hidden-behind test
        public float floor, top;
        public bool indoor;
        public readonly List<Renderer> closed = new List<Renderer>(), open = new List<Renderer>();
        public float amount;          // 0 closed .. 1 open
    }

    CityKit kit;
    TierLook look;
    readonly List<Room> rooms = new List<Room>();
    readonly Dictionary<int, Room> roomOf = new Dictionary<int, Room>();
    readonly Dictionary<Room, int> indexOf = new Dictionary<Room, int>();
    readonly Dictionary<int, List<Veil>> veilsOf = new Dictionary<int, List<Veil>>();
    readonly Dictionary<int, Shape> shapes = new Dictionary<int, Shape>();
    readonly List<RoomLayout.PointLight> lamps = new List<RoomLayout.PointLight>();
    readonly List<bool> isStreetLamp = new List<bool>();
    readonly List<MeshRenderer> lampSprites = new List<MeshRenderer>();
    float lampsBurn = 1f;
    float shownLit = -1f;
    Transform geometryRoot;
    readonly List<RoomLayout.PointLight> nearest = new List<RoomLayout.PointLight>();
    readonly List<Mesh> meshes = new List<Mesh>();
    MaterialPropertyBlock block;
    float lightTimer;
    float interior;
    GRect interiorRect;
    float interiorFloor, interiorTop;
    Vector3 fogAt, fogVelocity;
    bool fogInit;
    float clearedLift;

    public CityKit Kit => kit;
    public static Mesh SpriteQuad => Quad;
    public Room RoomOf(int index) => roomOf.TryGetValue(index, out Room room) ? room : null;
    public IReadOnlyList<Veil> VeilsOf(int index) => veilsOf.TryGetValue(index, out var list) ? list : null;
    // A generator-space point in the world (on the floors' drawn level)
    public Vector3 ToWorld(float x, float y, float z) => transform.position + GenSpace.ToWorld(x, y, z) + new Vector3(0f, 0f, FloorDrop);

    public Vector2 ToGround(float x, float y) => GenSpace.ToGround(x, y) + (Vector2)transform.position;
    public Vector2 ToGen(Vector2 ground) => GenSpace.FromGround(ground - (Vector2)transform.position);

    // ---------------------------------------------------------------- build

    public static StretchWorld Build(Stretch st, Vector3 origin, Transform parent = null, CityKit kit = null) {
        // built inactive, so OnEnable (heights, lighting) runs once everything is in place
        var go = new GameObject("Generated Stretch");
        go.SetActive(false);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = origin;
        var world = go.AddComponent<StretchWorld>();
        world.kit = kit != null ? kit : CityKit.Default;
        world.Stretch = st;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        world.BuildAll();
        go.SetActive(true);
        int vertices = 0;
        foreach (Mesh m in world.meshes) vertices += m != null ? m.vertexCount : 0;
        Debug.Log($"Stretch built (seed {st.settings.seed}, {st.area?.name}, {st.settings.flow}): {st.rooms.Count} rooms, {world.rooms.Count} fights, " +
                  $"{st.boxes.Count} boxes, {st.sprites.Count} sprites, {vertices / 1000}k vertices, {world.GetComponentsInChildren<BoxCollider2D>(true).Length} colliders in {clock.ElapsedMilliseconds} ms");
        return world;
    }

    void BuildAll() {
        block = new MaterialPropertyBlock();
        Stretch st = Stretch;
        BuildGeometry(st);
        BuildStamps(st);
        BuildSprites(st);
        BuildWires(st);
        BuildLamps(st);
        if (Application.isPlaying) {
            BuildColliders(st);
            BuildRooms(st);
            DressBlockedDoors(st);
        }
        Vector2 start = st.StartPoint;
        StartPosition = ToGround(start.x, start.y);
        BuildFarCity(st);
    }

    public FarCity Far { get; private set; }

    // Open-country rooms with a cliff look out on the city: it is painted behind them
    void BuildFarCity(Stretch st) {
        foreach (StretchRoom R in st.rooms) {
            if (!R.wild || R.cliffs == null || R.cliffs.Count == 0) continue;
            if (Far == null) Far = FarCity.Create(transform, kit);
            bool corner = R.cliffs.Contains(Edge.X0) && R.cliffs.Contains(Edge.Y0);
            Vector3 at = corner ? ToWorld(R.x0 + 4f, R.y0 + 4f, R.z) : ToWorld(R.Rect.Cx, R.y0 + 3f, R.z);
            // the city sits up and to the right of whoever stands there: across the valley past the y0 cliff
            Far.AddAnchor(at, new Vector2(108f, 34f));
        }
    }

    void OnEnable() {
        if (Stretch == null)
            return;
        Active = this;
        Ground.SetProvider(this, HeightAt);
        Ground.SetSurfaceProvider(this, SurfaceAt);
        CityLighting.External = true;
        Atmosphere.Changed += Relight;
        Relight();
    }

    void OnDisable() {
        Ground.Clear(this);
        Ground.ClearSurface(this);
        Atmosphere.Changed -= Relight;
        if (Active == this) {
            Active = null;
            CityLighting.External = false;
            Shader.SetGlobalVector("_CityInteriorParams", Vector4.zero);
        }
    }

    void OnDestroy() => DestroyMeshes();

    // The meshes are built at runtime and owned here (editor previews call this before destroying)
    public void DestroyMeshes() {
        foreach (Mesh m in meshes) {
            if (m == null) continue;
            if (Application.isPlaying) Destroy(m);
            else DestroyImmediate(m);
        }
        meshes.Clear();
    }

    // Floor height under a world ground point (0 outside the stretch)
    public float HeightAt(Vector2 ground) {
        WalkMap walk = Stretch?.walk;
        if (walk == null)
            return 0f;
        Vector2 local = ground - (Vector2)transform.position;
        var (i, j) = walk.CellOf(local);
        if (i < -8 || j < -8 || i > walk.nx + 8 || j > walk.ny + 8)
            return 0f;
        return walk.HeightAt(local, 0f);
    }

    Transform Child(string name, Transform parent = null) {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : transform, false);
        return go.transform;
    }

    void BuildGeometry(Stretch st) {
        Transform root = Child("Geometry");
        geometryRoot = root;
        root.localPosition = new Vector3(0f, 0f, FloorDrop);
        var mesher = new StretchMesher(kit, st) { LitScale = LitScale(TimeShown) };
        shownLit = mesher.LitScale;
        mesher.AddAll(st);
        foreach (var (key, mesh) in mesher.Meshes()) {
            meshes.Add(mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = kit.BlockMaterial;
            renderer.shadowCastingMode = key.shadows;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (key.vis >= 0) {
                Shape shape = ShapeFor(key.vis);
                (key.open ? shape.open : shape.closed).Add(renderer);
            }
        }
        if (shapesMeasured)
            return;
        shapesMeasured = true;
        // what each openable shape covers (from its closed boxes)
        foreach (GenBox b in st.boxes) {
            if (b.vis < 0 || b.visOpen) continue;
            Shape s = ShapeFor(b.vis);
            var r = new GRect(b.x0, b.y0, b.x1, b.y1);
            s.body = s.top == 0f ? r : new GRect(Mathf.Min(s.body.x0, r.x0), Mathf.Min(s.body.y0, r.y0), Mathf.Max(s.body.x1, r.x1), Mathf.Max(s.body.y1, r.y1));
            s.top = Mathf.Max(s.top, b.z1);
        }
        foreach (Shape s in shapes.Values) {
            if (s.id < 1000) {
                StretchRoom R = st.rooms[s.id];
                s.indoor = true;
                s.area = R.Rect;
                s.floor = R.z;
            } else {
                StretchConn c = st.conns[s.id - 1000];
                StretchRoom A = st.rooms[c.from], B = st.rooms[c.to];
                float hi = c.axis == 'x' ? Mathf.Min(A.y1, B.y1) : Mathf.Min(A.x1, B.x1);
                s.area = c.axis == 'x' ? new GRect(A.x0 - c.g, c.s, A.x0, hi) : new GRect(c.s, A.y0 - c.g, hi, A.y0);
                s.floor = Mathf.Min(c.zFrom, c.zTo);
            }
            SetOpen(s, 0f);
        }
    }

    bool shapesMeasured;

    // The time the look shows (a picked one, the stretch's own, or its area's)
    string TimeShown {
        get {
            Atmosphere a = Atmosphere.Instance;
            if (a != null && a.Time.Length > 0) return a.Time;
            if (!string.IsNullOrEmpty(Stretch?.settings.time)) return Stretch.settings.time;
            return Stretch?.area != null ? Stretch.area.time : "dusk";
        }
    }

    // Windows lit at this time compared with the area's own time (the generator's share is the area's)
    float LitScale(string time) {
        CityKit.TimeOfDay t = kit.TimeNamed(time), own = kit.TimeNamed(Stretch?.area != null ? Stretch.area.time : "dusk");
        if (t == null || own == null || own.lit <= 0.001f) return 1f;
        return t.lit / own.lit;
    }

    // Rebuilds the meshes (a new time of day lights a different share of windows)
    void RebuildGeometry() {
        foreach (Shape shape in shapes.Values) {
            shape.closed.Clear();
            shape.open.Clear();
        }
        var keep = new List<Mesh>();
        foreach (Mesh m in meshes) {
            if (m != null && m.name.StartsWith("Stretch ")) Destroy(m);
            else keep.Add(m);
        }
        meshes.Clear();
        meshes.AddRange(keep);
        if (geometryRoot != null) Destroy(geometryRoot.gameObject);
        BuildGeometry(Stretch);
        foreach (Shape shape in shapes.Values) SetOpen(shape, shape.amount);
    }

    Shape ShapeFor(int id) {
        if (!shapes.TryGetValue(id, out Shape s))
            shapes[id] = s = new Shape { id = id };
        return s;
    }

    // Authored variant rooms: their own voxels, boxes and props, mirrored and moved into place
    void BuildStamps(Stretch st) {
        if (st.stamps.Count == 0)
            return;
        var mesher = new VoxelMesher(kit);
        foreach (VoxelStamp stamp in st.stamps) {
            Transform root = Child("Variant " + stamp.room + " (" + stamp.layout.name + ")");
            root.localPosition = stamp.placement.GridOffset + new Vector3(0f, 0f, FloorDrop);
            VoxelGrid grid = RoomVariants.WorldGrid(stamp.layout, stamp.placement, stamp.clear);
            int c = VoxelMesher.ChunkSize;
            for (int cx = Mathf.FloorToInt((float)grid.Min.x / c); cx * c < grid.Max.x; cx++) {
                for (int cy = Mathf.FloorToInt((float)grid.Min.y / c); cy * c < grid.Max.y; cy++) {
                    Mesh mesh = mesher.BuildChunk(grid, cx, cy, false);
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    meshes.Add(mesh);
                    AddMesh(root, mesh, "Chunk " + cx + "," + cy);
                }
            }
            Mesh boxes = mesher.BuildBoxes(RoomVariants.WorldBoxes(stamp.layout, stamp.placement), false);
            if (boxes != null && boxes.vertexCount > 0) {
                meshes.Add(boxes);
                AddMesh(root, boxes, "Detail Boxes");
            }
            foreach (RoomLayout.Prop prop in stamp.layout.props) {
                int index = kit.SpriteIndex(prop.sprite);
                if (index < 0) continue;
                Vector3 p = stamp.placement.Point(prop.position);
                PlaceSprite(index, p, prop.hanging, "Props");
            }
            foreach (RoomLayout.Wire w in stamp.layout.wires)
                Wire(stamp.placement.Point(w.from), stamp.placement.Point(w.to), w.sag);
        }
    }

    void AddMesh(Transform parent, Mesh mesh, string name) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = kit.BlockMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // ---------------------------------------------------------------- sprites, wires, lamps

    static Mesh quad;
    static Mesh Quad {
        get {
            if (quad == null) {
                quad = new Mesh { name = "Stretch Sprite Quad", hideFlags = HideFlags.HideAndDontSave };
                quad.SetVertices(new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) });
                quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
                quad.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
                quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                quad.RecalculateBounds();
            }
            return quad;
        }
    }

    readonly Dictionary<string, Transform> spriteRoots = new Dictionary<string, Transform>();

    public int SpriteFor(GenSprite s) => SpriteIndexFor(kit, s);

    // Kit sprite name for a generator sprite key (trees and bushes by style and size)
    public static string SpriteNameFor(GenSprite s) {
        string name;
        if (!string.IsNullOrEmpty(s.k) && s.k[0] == '=') name = s.k.Substring(1);
        else if (s.k == "tree") {
            string style = s.style == "leaf" || s.style == "ginkgo" || s.style == "blossom" || s.style == "fig" ? s.style : "moss";
            string size = s.w <= 44 ? "s" : s.w <= 55 ? "m" : "l";
            name = "rk/tree/" + style + "/" + size + "/" + Mathf.Abs(s.seed) % 4;
        } else if (s.k == "bush") {
            string style = s.style == "leaf" || s.style == "flowers" || s.style == "fern" ? s.style : "moss";
            string size = s.w <= 9 ? "xs" : s.w <= 13 ? "s" : s.w <= 17 ? "m" : "l";
            name = "rk/bush/" + style + "/" + size + "/" + Mathf.Abs(s.seed) % 4;
        } else if (s.k == "lamp") name = s.lit ? "rk/lamp" : "rk/lampOff";
        else name = "rk/" + s.k;
        return name;
    }

    public static int SpriteIndexFor(CityKit kit, GenSprite s) {
        int index = kit.SpriteIndex(SpriteNameFor(s));
        return index >= 0 ? index : kit.SpriteIndex("rk/crate");
    }

    void BuildSprites(Stretch st) {
        foreach (GenSprite s in st.sprites) {
            int index = SpriteFor(s);
            if (index < 0) continue;
            MeshRenderer r = PlaceSprite(index, new Vector3(s.x, s.y, s.z), s.hang, s.k == "tree" || s.k == "bush" ? "Planting" : "Props");
            if (s.k == "lamp") lampSprites.Add(r);
        }
    }

    // A kit sprite standing (or hanging) at a generator-space point
    MeshRenderer PlaceSprite(int index, Vector3 gen, bool hanging, string group) {
        if (!spriteRoots.TryGetValue(group, out Transform root))
            spriteRoots[group] = root = Child(group);
        CityKit.SpriteDef def = kit.sprites[index];
        Vector2 size = VoxelRoom.SpriteSize(def);
        float z = gen.z;
        if (hanging) z -= size.y;
        var go = new GameObject(def.name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = Quad;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = kit.SpriteMaterial(index);
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        go.transform.localPosition = GenSpace.ToWorld(gen.x, gen.y, z) + new Vector3(0f, 0f, FloorDrop);
        go.transform.localRotation = View.UprightRotation;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        return renderer;
    }

    void BuildWires(Stretch st) {
        foreach (GenWire w in st.wires)
            Wire(w.from, w.to, w.sag);
    }

    Transform wireRoot;

    void Wire(Vector3 a, Vector3 b, float sag) {
        if (wireRoot == null) wireRoot = Child("Wires");
        var line = new GameObject("Wire").AddComponent<LineRenderer>();
        line.transform.SetParent(wireRoot, false);
        line.sharedMaterial = RuntimeArt.SceneryMaterial;
        line.useWorldSpace = false;
        line.widthMultiplier = 1.2f / PixelView.PixelsPerMetre;
        Color colour = kit.ColorOf(1);
        colour.a = 1f;
        line.startColor = colour;
        line.endColor = colour;
        line.shadowCastingMode = ShadowCastingMode.Off;
        const int segments = 14;
        line.positionCount = segments + 1;
        for (int i = 0; i <= segments; i++) {
            float s = i / (float)segments;
            Vector3 p = Vector3.Lerp(a, b, s);
            p.z -= sag * 4f * s * (1f - s);
            line.SetPosition(i, GenSpace.ToWorld(p.x, p.y, p.z));
        }
    }

    void BuildLamps(Stretch st) {
        lamps.Clear();
        isStreetLamp.Clear();
        foreach (GenLight l in st.lights) {
            lamps.Add(new RoomLayout.PointLight { position = new Vector3(l.x, -l.y, l.z), color = l.color, intensity = l.intensity, radius = l.radius, flicker = l.flicker });
            isStreetLamp.Add(l.lamp);
        }
    }

    // ---------------------------------------------------------------- gameplay

    void BuildColliders(Stretch st) {
        WalkMap walk = st.walk;
        Transform root = Child("Colliders");
        Transform tall = Child("Walls", root);
        foreach (RectInt cells in walk.Rectangles(WalkMap.Kind.Tall, 0))
            AddBox(tall, walk.GroundRect(cells));
        Transform low = Child("Ledges and Drops", root);
        foreach (RectInt cells in walk.Rectangles(WalkMap.Kind.Low, 0))
            AddBox(low, walk.GroundRect(cells));
        foreach (RectInt cells in walk.Rectangles(WalkMap.Kind.None, 2))
            AddBox(low, walk.GroundRect(cells));
        low.gameObject.AddComponent<LowObstacle>();
    }

    static void AddBox(Transform parent, Rect r) {
        var c = parent.gameObject.AddComponent<BoxCollider2D>();
        c.offset = r.center;
        c.size = r.size;
    }

    void BuildRooms(Stretch st) {
        Transform root = Child("Rooms");
        StretchRoom finale = st.Finale;
        foreach (StretchRoom R in st.rooms) {
            int waves = st.WavesIn(R.index);
            if (waves == 0)
                continue;
            var go = new GameObject("Room " + R.index + " - " + (R.def != null ? R.def.name : R.type));
            go.transform.SetParent(root, false);
            var room = go.AddComponent<Room>();
            var list = new List<Room.Wave>();
            for (int w = 0; w < waves; w++) list.Add(new Room.Wave());
            foreach (GenSpawn s in st.spawns) {
                if (s.room != R.index) continue;
                GameObject prefab = (int)s.kind < kit.enemyPrefabs.Length ? kit.enemyPrefabs[(int)s.kind] : null;
                if (prefab == null) continue;
                list[s.wave].spawns.Add(new Room.SpawnEntry { prefab = prefab, position = ToGround(s.x, s.y) });
            }
            Transform entry = Child("Entry", go.transform);
            Vector2 e = R.entryPt ?? new Vector2(R.Rect.Cx, R.Rect.Cy);
            entry.position = ToGround(e.x, e.y);
            // bounds in the room object's space (it sits at the world origin of the stretch's parent)
            Vector2 g0 = ToGround(R.x0, R.y1), g1 = ToGround(R.x1, R.y0);
            go.transform.position = Vector3.zero;
            room.Configure(R.def != null ? R.def.name : R.type, Rect.MinMaxRect(g0.x - .5f, g0.y - .5f, g1.x + .5f, g1.y + .5f), entry, null, list);
            room.Cleared += OnCleared;
            rooms.Add(room);
            roomOf[R.index] = room;
            indexOf[room] = R.index;
            if (R == finale) Finale = room;
            BuildVeils(st, R);
        }
        if (Finale == null && rooms.Count > 0)
            Finale = rooms[rooms.Count - 1];
    }

    void BuildVeils(Stretch st, StretchRoom R) {
        string mode = st.settings.veils;
        if (mode == "off")
            return;
        var list = new List<Veil>();
        var entrances = new List<Room.Entrance>();
        Transform root = Child("Veils " + R.index);
        foreach (Opening o in R.open) {
            if (mode == "exit" && o.conn >= 0 && o.conn < st.conns.Count && st.conns[o.conn].to == R.index)
                continue;
            Vector2 a = EdgePoint(R, o.edge, o.a0), b = EdgePoint(R, o.edge, o.a1);
            Vector2 mid = (a + b) * 0.5f;
            float h = WalkMap.WalkZ(R, Mathf.Clamp(mid.x, R.x0 + .3f, R.x1 - .3f), Mathf.Clamp(mid.y, R.y0 + .3f, R.y1 - .3f)) ?? R.z;
            Veil v = Veil.Create(root, ToGround(a.x, a.y), ToGround(b.x, b.y), h - transform.position.z);
            list.Add(v);
            if (o.conn >= 0 && Entrance(st, R, o, v, out Room.Entrance e))
                entrances.Add(e);
        }
        veilsOf[R.index] = list;
        if (roomOf.TryGetValue(R.index, out Room room))
            room.SetEntrances(entrances);
    }

    // Where a wave can walk in through an opening: straight out from its middle for as far as
    // the floor goes (far enough to gather out of sight), and a point just inside the room
    bool Entrance(Stretch st, StretchRoom R, Opening o, Veil veil, out Room.Entrance entrance) {
        entrance = default;
        Vector2 n = o.edge == Edge.X0 ? new Vector2(-1f, 0f) : o.edge == Edge.X1 ? new Vector2(1f, 0f) : o.edge == Edge.Y0 ? new Vector2(0f, -1f) : new Vector2(0f, 1f);
        float mid = (o.a0 + o.a1) * 0.5f;
        Vector2 at = Edges.AlongY(o.edge) ? new Vector2(o.edge == Edge.X0 ? R.x0 : R.x1, mid) : new Vector2(mid, o.edge == Edge.Y0 ? R.y0 : R.y1);
        float reach = 0f;
        for (float d = 0.5f; d <= 13f; d += 0.5f) {
            Vector2 p = at + n * d;
            if (st.walk.KindAt(GenSpace.ToGround(p.x, p.y)) != WalkMap.Kind.Floor) break;
            reach = d;
        }
        if (reach < 2f)
            return false;
        Vector2 outside = at + n * reach, inside = at - n * 1.1f;
        entrance = new Room.Entrance { outside = ToGround(outside.x, outside.y), inside = ToGround(inside.x, inside.y), gates = new[] { veil.Blocker } };
        return true;
    }

    // A point on a room edge, a hair inside the room
    static Vector2 EdgePoint(StretchRoom R, Edge e, float a) {
        switch (e) {
            case Edge.X0: return new Vector2(R.x0 + .15f, a);
            case Edge.X1: return new Vector2(R.x1 - .15f, a);
            case Edge.Y0: return new Vector2(a, R.y0 + .15f);
            default: return new Vector2(a, R.y1 - .15f);
        }
    }

    // Inaccessible doors read as blocked: rubble or a few planks in front of every boarded-up
    // shop door that stands on a floor you can walk on (the door tile itself is boarded)
    void DressBlockedDoors(Stretch st) {
        WalkMap walk = st.walk;
        int rubble = kit.SpriteIndex("rk/rubble"), planks = kit.SpriteIndex("rk/planks");
        if (rubble < 0) return;
        for (int bi = 0; bi < st.boxes.Count; bi++) {
            GenBox b = st.boxes[bi];
            if (!b.shops || b.visOpen || !StretchMesher.Families.ContainsKey(b.sx ?? "") && !StretchMesher.Families.ContainsKey(b.sy ?? ""))
                continue;
            int seed = b.seed >= 0 ? b.seed : bi * 7 + 3;
            float street = float.IsNaN(b.shopZ) ? b.z0 : b.shopZ;
            for (int face = 0; face < 2; face++) {
                string name = face == 0 ? b.sx : b.sy;
                if (string.IsNullOrEmpty(name) || !StretchMesher.Families.ContainsKey(name)) continue;
                int faceSeed = face == 0 ? seed : seed + 11;
                float u0 = face == 0 ? b.y0 : b.x0, u1 = face == 0 ? b.y1 : b.x1;
                for (int cu = Mathf.FloorToInt(u0 / 2f); cu * 2f < u1; cu++) {
                    float a = Mathf.Max(u0, cu * 2f), c = Mathf.Min(u1, cu * 2f + 2f);
                    if (c - a < 1.6f || !StretchMesher.ShopIsDoor(cu, faceSeed)) continue;
                    // the door sits left of the cell's middle on the tile (x 2..7 of 16)
                    float u = cu * 2f + .55f;
                    if (u < a || u > c) continue;
                    float x = face == 0 ? b.x1 + .25f : u, y = face == 0 ? u : b.y1 + .25f;
                    Vector2 g = GenSpace.ToGround(x, y);
                    if (walk.KindAt(g) != WalkMap.Kind.Floor || Mathf.Abs(walk.HeightAt(g) - street) > .3f) continue;
                    bool usePlanks = planks >= 0 && CityKit.Hash(cu, seed, 31) < .4f;
                    PlaceSprite(usePlanks ? planks : rubble, new Vector3(x, y, street), false, "Blocked Doors");
                }
            }
        }
    }

    // ---------------------------------------------------------------- per frame

    void OnCleared(Room room) {
        if (indexOf.TryGetValue(room, out int i) && veilsOf.TryGetValue(i, out var veils)) {
            foreach (Veil v in veils) v.Raise(false);
        }
        clearedLift = 1f;
        RoomCleared?.Invoke(room);
    }

    // ---------------------------------------------------------------- noclip

    // Where a noclipping player stands: on the walk map wherever it has a floor, elsewhere on the
    // city's surfaces as gravity would have it (the highest top no more than a step above your
    // current height, so you drop off ledges and stay at street level inside a building; the
    // lowest top above you only when there is nothing below)
    public float SurfaceAt(Vector2 ground, float current) {
        WalkMap walk = Stretch?.walk;
        if (walk == null)
            return current;
        Vector2 local = ground - (Vector2)transform.position;
        if (walk.KindAt(local) != WalkMap.Kind.None)
            return walk.HeightAt(local, current);
        Surfaces();
        Vector2 gen = GenSpace.FromGround(local);
        int i = Mathf.FloorToInt((gen.x - surfaceX0) / SurfaceCell), j = Mathf.FloorToInt((gen.y - surfaceY0) / SurfaceCell);
        if (i < 0 || j < 0 || i >= surfaceNx || j >= surfaceNy)
            return current;
        float below = float.NegativeInfinity, above = float.PositiveInfinity;
        int n = (j * surfaceNx + i) * SurfaceSlots;
        for (int k = 0; k < SurfaceSlots; k++) {
            float h = surfaceTops[n + k];
            if (float.IsNaN(h)) continue;
            if (h <= current + 0.75f) below = Mathf.Max(below, h);
            else above = Mathf.Min(above, h);
        }
        if (!float.IsNegativeInfinity(below)) return below;
        if (!float.IsPositiveInfinity(above)) return above;
        return current;
    }

    const float SurfaceCell = 0.5f;
    const int SurfaceSlots = 6;
    float[] surfaceTops;
    float surfaceX0, surfaceY0;
    int surfaceNx, surfaceNy;

    // The tops of everything solid, per 0.5 m cell (built on first use: only noclip needs it)
    void Surfaces() {
        if (surfaceTops != null) return;
        float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
        foreach (GenBox b in Stretch.boxes) {
            if (b.shadowOnly || b.visOpen) continue;
            x0 = Mathf.Min(x0, b.x0); y0 = Mathf.Min(y0, b.y0); x1 = Mathf.Max(x1, b.x1); y1 = Mathf.Max(y1, b.y1);
        }
        surfaceX0 = x0; surfaceY0 = y0;
        surfaceNx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / SurfaceCell));
        surfaceNy = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / SurfaceCell));
        surfaceTops = new float[surfaceNx * surfaceNy * SurfaceSlots];
        for (int n = 0; n < surfaceTops.Length; n++) surfaceTops[n] = float.NaN;
        foreach (GenBox b in Stretch.boxes) {
            if (b.shadowOnly || b.visOpen || b.z1 - b.z0 < 0.05f) continue;
            int a0 = Mathf.Max(0, Mathf.CeilToInt((b.x0 - x0) / SurfaceCell - 0.5f)), a1 = Mathf.Min(surfaceNx - 1, Mathf.FloorToInt((b.x1 - x0) / SurfaceCell - 0.5f));
            int c0 = Mathf.Max(0, Mathf.CeilToInt((b.y0 - y0) / SurfaceCell - 0.5f)), c1 = Mathf.Min(surfaceNy - 1, Mathf.FloorToInt((b.y1 - y0) / SurfaceCell - 0.5f));
            for (int j = c0; j <= c1; j++) {
                for (int i = a0; i <= a1; i++)
                    AddSurface((j * surfaceNx + i) * SurfaceSlots, b.z1);
            }
        }
    }

    // Keeps up to SurfaceSlots distinct tops per cell; when full, the middle one makes way
    // (the ground and the highest roofs matter most)
    void AddSurface(int n, float h) {
        int free = -1;
        for (int k = 0; k < SurfaceSlots; k++) {
            float v = surfaceTops[n + k];
            if (float.IsNaN(v)) { if (free < 0) free = k; continue; }
            if (Mathf.Abs(v - h) < 0.05f) return;
        }
        if (free >= 0) { surfaceTops[n + free] = h; return; }
        int lo = 0, hi = 0;
        for (int k = 1; k < SurfaceSlots; k++) {
            if (surfaceTops[n + k] < surfaceTops[n + lo]) lo = k;
            if (surfaceTops[n + k] > surfaceTops[n + hi]) hi = k;
        }
        for (int k = 0; k < SurfaceSlots; k++) {
            if (k != lo && k != hi) { surfaceTops[n + k] = h; return; }
        }
    }

    // The nearest floor you can walk on (world ground), within `range` metres
    public bool NearestWalkable(Vector2 ground, float range, out Vector2 floor) {
        floor = ground;
        WalkMap walk = Stretch?.walk;
        if (walk == null) return false;
        Vector2 local = ground - (Vector2)transform.position;
        if (walk.Walkable(local) && walk.KindAt(local + new Vector2(.3f, 0f)) == WalkMap.Kind.Floor && walk.KindAt(local - new Vector2(.3f, 0f)) == WalkMap.Kind.Floor
            && walk.KindAt(local + new Vector2(0f, .3f)) == WalkMap.Kind.Floor && walk.KindAt(local - new Vector2(0f, .3f)) == WalkMap.Kind.Floor)
            return true;
        if (!walk.NearestFloor(local, range, out Vector2 found)) return false;
        floor = found + (Vector2)transform.position;
        return true;
    }

    // A walkable point near the middle of a room (world ground), for tests and debug teleports
    public Vector2 FloorPointIn(StretchRoom R) {
        Vector2 centre = GenSpace.ToGround(R.Rect.Cx, R.Rect.Cy);
        for (float range = 2f; range < 12f; range += 2f) {
            if (Stretch.walk.NearestFloor(centre, range, out Vector2 floor) && Stretch.walk.OwnerAt(floor) == R.index)
                return floor + (Vector2)transform.position;
        }
        return centre + (Vector2)transform.position;
    }

    public StretchRoom StretchRoomOf(Room room) => indexOf.TryGetValue(room, out int i) ? Stretch.rooms[i] : null;

    // One room back to untouched (its enemies gone, its veils down)
    public void ResetRoom(Room room) {
        if (room == null) return;
        room.ResetRoom();
        if (indexOf.TryGetValue(room, out int i) && veilsOf.TryGetValue(i, out var veils)) {
            foreach (Veil v in veils) v.Raise(false);
        }
    }

    float prepareTimer;

    // Rooms near the player show their first wave waiting (GameSettings.DormantEnemies)
    void PrepareNearby(Vector2 ground) {
        prepareTimer -= Time.deltaTime;
        if (prepareTimer > 0f) return;
        prepareTimer = 0.3f;
        if (!GameSettings.DormantEnemies) return;
        foreach (Room room in rooms) {
            if (room.State != Room.Phase.Idle || room.Prepared) continue;
            Rect b = room.Bounds;
            float dx = Mathf.Max(b.xMin - ground.x, 0f, ground.x - b.xMax), dy = Mathf.Max(b.yMin - ground.y, 0f, ground.y - b.yMax);
            if (dx * dx + dy * dy < PrepareRange * PrepareRange)
                room.Prepare();
        }
    }

    // True while any of the room's veils is raised
    public bool VeilsUp(Room room) {
        if (!indexOf.TryGetValue(room, out int i) || !veilsOf.TryGetValue(i, out var veils)) return false;
        foreach (Veil v in veils) {
            if (v.Raised) return true;
        }
        return false;
    }

    public int VeilCount(Room room) => indexOf.TryGetValue(room, out int i) && veilsOf.TryGetValue(i, out var veils) ? veils.Count : 0;

    // Back to untouched: every room reset, veils down
    public void ResetRooms() {
        foreach (Room room in rooms) room.ResetRoom();
        foreach (var list in veilsOf.Values) {
            foreach (Veil v in list) v.Raise(false);
        }
        CurrentRoom = null;
        CurrentStretchRoom = null;
    }

    void Update() {
        PlayerController player = PlayerController.Instance;
        if (player == null || Stretch == null)
            return;
        Vector2 ground = player.transform.position;
        Vector2 local = ground - (Vector2)transform.position;
        Vector2 gen = GenSpace.FromGround(local);
        int owner = Stretch.walk.OwnerAt(local);
        if (Application.isPlaying && !player.Noclip)
            PrepareNearby(ground);

        if (Application.isPlaying && owner >= 0 && owner < Stretch.rooms.Count) {
            StretchRoom R = Stretch.rooms[owner];
            CurrentStretchRoom = R;
            if (roomOf.TryGetValue(owner, out Room room)) {
                CurrentRoom = room;
                bool inside = gen.x > R.x0 + EngageInset && gen.x < R.x1 - EngageInset && gen.y > R.y0 + EngageInset && gen.y < R.y1 - EngageInset;
                if (inside && room.State == Room.Phase.Idle && !player.IsDead && !player.Noclip) {
                    room.Enter();
                    if (veilsOf.TryGetValue(owner, out var veils)) {
                        foreach (Veil v in veils) v.Raise(true);
                    }
                }
            }
        }

        UpdateShapes(gen, owner, StandOnGround.HeightOf(player.transform));
        UpdateInterior();
        UpdateLook(ground, player.transform);
    }

    void UpdateShapes(Vector2 p, int owner, float height) {
        float dt = Time.deltaTime;
        foreach (Shape s in shapes.Values) {
            bool open = owner == s.id || (s.area.Contains(p.x, p.y) && height > s.floor - 1f && height < s.top) || Hides(s, p, height);
            float target = open ? 1f : 0f;
            if (Mathf.Approximately(s.amount, target)) continue;
            SetOpen(s, Mathf.MoveTowards(s.amount, target, dt * 3.5f));
        }
    }

    // True when the shape's closed geometry stands between the camera and the player
    static bool Hides(Shape s, Vector2 p, float height) {
        if (s.top <= height + .2f) return false;
        // the player must be behind the shape's front corner (the camera looks from +x +y)
        if (p.x + p.y > s.body.x1 + s.body.y1 - .2f) return false;
        if (s.body.Contains(p.x, p.y)) return false;
        // screen space: x - y across, (x + y) * 0.6 - z * 1.13 down (metres of the 16 px unit)
        float px = p.x - p.y, py = (p.x + p.y) * .6f - (height + 1f) * 1.13f;
        float minX = s.body.x0 - s.body.y1, maxX = s.body.x1 - s.body.y0;
        if (px < minX || px > maxX) return false;
        float topY = (s.body.x0 + s.body.y0) * .6f - s.top * 1.13f, bottomY = (s.body.x1 + s.body.y1) * .6f - s.floor * 1.13f;
        return py > topY && py < bottomY;
    }

    void SetOpen(Shape s, float amount) {
        s.amount = amount;
        float ease = amount * amount * (3f - 2f * amount);
        foreach (Renderer r in s.closed) {
            if (r == null) continue;
            r.enabled = ease < 0.999f;
            block.SetFloat("_Dissolve", ease);
            r.SetPropertyBlock(block);
        }
        foreach (Renderer r in s.open) {
            if (r == null) continue;
            r.enabled = ease > 0.001f;
            block.SetFloat("_Dissolve", 1f - ease);
            r.SetPropertyBlock(block);
        }
    }

    void UpdateInterior() {
        Shape inside = null;
        foreach (Shape s in shapes.Values) {
            if (s.indoor && s.amount > 0.5f && (CurrentStretchRoom != null && CurrentStretchRoom.index == s.id)) { inside = s; break; }
        }
        float target = inside != null ? 1f : 0f;
        if (inside != null) {
            interiorRect = inside.area;
            interiorFloor = inside.floor;
            interiorTop = inside.top;
        }
        interior = Mathf.MoveTowards(interior, target, Time.deltaTime * 2.5f);
        if (interior <= 0.001f) {
            Shader.SetGlobalVector("_CityInteriorParams", Vector4.zero);
            return;
        }
        Vector2 a = ToGround(interiorRect.x0 - .3f, interiorRect.y1 + .3f), b = ToGround(interiorRect.x1 + .3f, interiorRect.y0 - .3f);
        Shader.SetGlobalVector("_CityInteriorRect", new Vector4(a.x, a.y, b.x, b.y));
        float baseZ = -transform.position.z;
        Shader.SetGlobalVector("_CityInteriorParams", new Vector4(interiorFloor + baseZ - 1.2f, interiorTop + baseZ + .5f, interior * 1.6f, 0f));
    }

    void Relight() {
        Atmosphere atmosphere = Atmosphere.Instance;
        AreaDef area = Stretch?.area;
        string time = !string.IsNullOrEmpty(Stretch?.settings.time) ? Stretch.settings.time : area != null ? area.time : "dusk";
        string weather = !string.IsNullOrEmpty(Stretch?.settings.weather) ? Stretch.settings.weather : area != null ? area.weather : "clear";
        look = atmosphere != null ? atmosphere.Compose(kit, Atmosphere.SoftStone, time, weather) : kit.ComposeLook(Atmosphere.SoftStone, time, weather);
        lightTimer = 0f;
        // street lamps burn by the time of day; lit windows follow it too
        CityKit.TimeOfDay shown = kit.TimeNamed(TimeShown);
        lampsBurn = shown != null ? Mathf.Clamp(shown.lamps, 0f, 1.4f) : 1f;
        int on = kit.SpriteIndex("rk/lamp"), off = kit.SpriteIndex("rk/lampOff");
        if (on >= 0 && off >= 0) {
            foreach (MeshRenderer r in lampSprites) {
                if (r != null) r.sharedMaterial = kit.SpriteMaterial(lampsBurn > 0.05f ? on : off);
            }
        }
        if (Application.isPlaying && shownLit >= 0f && Mathf.Abs(LitScale(TimeShown) - shownLit) > 0.05f)
            RebuildGeometry();
    }

    // Every light that burns now (street lamps by the time of day, scaled by how strongly)
    void CollectLights() {
        nearest.Clear();
        for (int i = 0; i < lamps.Count; i++) {
            if (!isStreetLamp[i]) {
                nearest.Add(lamps[i]);
                continue;
            }
            if (lampsBurn <= 0.05f) continue;
            RoomLayout.PointLight l = lamps[i];
            nearest.Add(new RoomLayout.PointLight { position = l.position, color = l.color, intensity = l.intensity * Mathf.Min(1.2f, 0.5f + lampsBurn * 0.5f), radius = l.radius, flicker = l.flicker });
        }
    }

    // Lights and fog as if someone stood at `ground` on a floor `height` up (editor previews,
    // screenshots: there is no player and no Update in edit mode)
    public void Preview(Vector2 ground, float height) {
        Relight();
        CollectLights();
        Vector2 at = ground - (Vector2)transform.position;
        nearest.Sort((p, q) => ((Vector2)p.position - at).sqrMagnitude.CompareTo(((Vector2)q.position - at).sqrMagnitude));
        if (nearest.Count > MaxLights) nearest.RemoveRange(MaxLights, nearest.Count - MaxLights);
        CityLighting.Apply(kit, look, transform, nearest);
        fogAt = new Vector3(ground.x, ground.y, transform.position.z - height);
        fogInit = true;
        Shader.SetGlobalVector("_CityFogOrigin", fogAt);
        Shader.SetGlobalVector("_CityInteriorParams", Vector4.zero);
        if (Far != null) Far.Place(new Vector3(ground.x, ground.y, 0f));
        foreach (Shape s in shapes.Values)
            SetOpen(s, 0f);
    }

    // Opens one indoor room or alley as if the player were in it (previews)
    public void PreviewOpen(int shapeId) {
        if (shapes.TryGetValue(shapeId, out Shape s))
            SetOpen(s, 1f);
    }

    void UpdateLook(Vector2 ground, Transform player) {
        if (look == null) Relight();
        clearedLift = Mathf.MoveTowards(clearedLift, 0f, Time.deltaTime * 0.4f);
        lightTimer -= Time.deltaTime;
        if (lightTimer <= 0f) {
            lightTimer = 0.25f;
            CollectLights();
            Vector2 at = ground - (Vector2)transform.position;
            nearest.Sort((p, q) => ((Vector2)p.position - at).sqrMagnitude.CompareTo(((Vector2)q.position - at).sqrMagnitude));
            if (nearest.Count > MaxLights) nearest.RemoveRange(MaxLights, nearest.Count - MaxLights);
            TierLook shown = look;
            if (CurrentRoom != null && CurrentRoom.State == Room.Phase.Cleared) {
                // a cleared room is a touch brighter
                shown = look.Clone();
                shown.rampBias += 0.06f + 0.08f * clearedLift;
            }
            CityLighting.Apply(kit, shown, transform, nearest);
        }
        // Fog is measured from the room you are in (its middle, its floor) and eases to the next one
        // when you move on. It must not follow the player every frame: its dithered levels would
        // crawl across the floors as you walk.
        Vector3 target = fogAt;
        StretchRoom R = CurrentStretchRoom;
        if (R != null) {
            Vector2 c = ToGround(R.Rect.Cx, R.Rect.Cy);
            target = new Vector3(c.x, c.y, transform.position.z - R.z);
        } else if (!fogInit) {
            target = new Vector3(ground.x, ground.y, transform.position.z - StandOnGround.HeightOf(player));
        }
        fogAt = fogInit ? Vector3.SmoothDamp(fogAt, target, ref fogVelocity, 0.8f, Mathf.Infinity, Time.deltaTime) : target;
        fogInit = true;
        Shader.SetGlobalVector("_CityFogOrigin", fogAt);
    }
}
