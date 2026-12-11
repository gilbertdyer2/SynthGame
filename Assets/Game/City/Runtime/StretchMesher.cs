using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Turns a generated stretch's boxes into meshes for the CityBlock shader (VoxelMesher's vertex
// layout). Faces are textured the way the Room Kit mock does it (tools/room_kit/eng.js tex()):
// 2 m tile cells; facade families pick plain wall, window or lit window per cell; "shops" boxes
// get a band of shopfronts (shutters, boarded-up doors, windows) at street level; grime darkens the
// foot of walls; tops get a lit near edge. Only the faces the camera sees are built (top, +X, -Y
// in the world), and side faces fully hidden by an abutting box are skipped. Meshes are grouped by
// area chunk and by openable shape (an indoor room's closed and open versions, an alley's
// camera-side block) so StretchWorld can dissolve one shape at a time.
public class StretchMesher
{
    public const float ChunkMetres = 24f;
    const float TileMetres = 2f, TexelsPerMetre = 8f, ShopBand = 2.25f, GrimeBand = 0.25f, EdgeBand = 0.14f;

    public static readonly Dictionary<string, string[]> Families = new Dictionary<string, string[]> {
        { "facade", new[] { "plaster", "win", "winLit" } },
        { "facadeWarm", new[] { "plasterWarm", "winWarm", "winWarmLit" } },
        { "facadeBrick", new[] { "brick", "winBrick", "winLit" } },
        { "facadeMarble", new[] { "marble", "winMarble", "winMarbleLit" } },
        { "facadeDark", new[] { "plasterDark", "win", "winLit" } },
    };

    public struct GroupKey
    {
        public int cx, cy, vis;
        public bool open;
        public ShadowCastingMode shadows;
        public override int GetHashCode() => ((cx * 73856093) ^ (cy * 19349663) ^ (vis * 83492791) ^ (open ? 1 : 0) ^ ((int)shadows << 2));
        public override bool Equals(object o) => o is GroupKey k && k.cx == cx && k.cy == cy && k.vis == vis && k.open == open && k.shadows == shadows;
    }

    class Builder
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<Vector4> data = new List<Vector4>();
        public readonly List<Color32> colors = new List<Color32>();
        public readonly List<int> triangles = new List<int>();
    }

    readonly CityKit kit;
    readonly Dictionary<GroupKey, Builder> groups = new Dictionary<GroupKey, Builder>();
    // how many more (or fewer) windows are lit than the generator planned for (time of day)
    public float LitScale = 1f;
    readonly Dictionary<string, int> tileCache = new Dictionary<string, int>();
    readonly float clipBelow;
    // Solid boxes by 4 m cell, for the hidden-face test; everything that stands up, for contact shade
    readonly Dictionary<long, List<GenBox>> solids = new Dictionary<long, List<GenBox>>();
    readonly Dictionary<long, List<GenBox>> standing = new Dictionary<long, List<GenBox>>();
    const float ShadeWidth = 0.5f, ShadeDark = 0.5f;
    // Tops drawn above (or below) where the generator put them, so no two overlapping tops are
    // closer than TieGap: the stretch is ~1.6 km from the origin and the GPU z-fights such tops
    // (corners where two runs of trim cross, a level walk on its forecourt, overlapping mats)
    public const float TieGap = 0.004f;
    readonly Dictionary<GenBox, float> topLift;
    // Likewise the +x / +y side faces (building corners, walls in line with retaining walls)
    readonly Dictionary<GenBox, Vector2> sideInset;

    static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

    static void Index(Dictionary<long, List<GenBox>> grid, GenBox b, float pad) {
        for (int i = Mathf.FloorToInt((b.x0 - pad) / 4f); i <= Mathf.FloorToInt((b.x1 + pad) / 4f); i++) {
            for (int j = Mathf.FloorToInt((b.y0 - pad) / 4f); j <= Mathf.FloorToInt((b.y1 + pad) / 4f); j++) {
                if (!grid.TryGetValue(Key(i, j), out var list)) grid[Key(i, j)] = list = new List<GenBox>();
                list.Add(b);
            }
        }
    }

    public StretchMesher(CityKit kit, Stretch st) {
        this.kit = kit;
        float low = float.MaxValue;
        foreach (StretchRoom r in st.rooms) low = Mathf.Min(low, r.z);
        clipBelow = (low == float.MaxValue ? 0f : low) - 16f;
        foreach (GenBox b in st.boxes) {
            if (b.shadowOnly || (b.vis >= 0 && b.visOpen))
                continue;
            if (b.z1 - b.z0 >= .3f && b.x1 - b.x0 > .1f && b.y1 - b.y0 > .1f && b.vis < 0)
                Index(standing, b, 0f);
            if (b.vis >= 0 || b.z1 - b.z0 < 1f || b.x1 - b.x0 < .4f || b.y1 - b.y0 < .4f)
                continue;
            Index(solids, b, 0f);
        }
        topLift = TopLifts(st);
        sideInset = SideInsets(st);
    }

    // Two boxes that are never shown together: the closed and open versions of one indoor room
    static bool Exclusive(GenBox a, GenBox b) => a.vis >= 0 && a.vis == b.vis && a.visOpen != b.visOpen;

    static bool Drawn(GenBox b) =>
        !string.IsNullOrEmpty(b.top) && !b.shadowOnly && b.x1 - b.x0 >= .001f && b.y1 - b.y0 >= .001f && b.z1 - b.z0 >= .001f;

    // How far each drawn top must move up so that no two overlapping tops are closer than TieGap.
    // Tops are settled from the lowest up and only ever rise, so they keep their order: of two
    // near-equal tops the higher one, or for equal ones the later one, ends up above. Only the
    // mesh moves (millimetres); walking and colliders don't.
    public static Dictionary<GenBox, float> TopLifts(Stretch st) {
        var lifts = new Dictionary<GenBox, float>();
        var height = new Dictionary<GenBox, float>();
        var grid = new Dictionary<long, List<GenBox>>();
        var order = new List<int>();
        for (int k = 0; k < st.boxes.Count; k++)
            if (Drawn(st.boxes[k])) order.Add(k);
        order.Sort((p, q) => st.boxes[p].z1 != st.boxes[q].z1 ? st.boxes[p].z1.CompareTo(st.boxes[q].z1) : p.CompareTo(q));
        foreach (int k in order) {
            GenBox b = st.boxes[k];
            float h = b.z1;
            var near = new List<GenBox>();
            var seen = new HashSet<GenBox>();
            for (int i = Mathf.FloorToInt(b.x0 / 4f); i <= Mathf.FloorToInt(b.x1 / 4f); i++) {
                for (int j = Mathf.FloorToInt(b.y0 / 4f); j <= Mathf.FloorToInt(b.y1 / 4f); j++) {
                    if (!grid.TryGetValue(Key(i, j), out var list)) continue;
                    foreach (GenBox o in list) {
                        if (!seen.Add(o) || Exclusive(b, o)) continue;
                        if (Mathf.Min(b.x1, o.x1) - Mathf.Max(b.x0, o.x0) > .02f && Mathf.Min(b.y1, o.y1) - Mathf.Max(b.y0, o.y0) > .02f)
                            near.Add(o);
                    }
                }
            }
            // Every top settled so far is no higher in the generator: rise past any within TieGap
            // (a rise can land near another one, so repeat; h only grows, so this ends)
            for (bool moved = true; moved;) {
                moved = false;
                foreach (GenBox o in near) {
                    float ho = height[o];
                    if (Mathf.Abs(h - ho) >= TieGap - 1e-5f) continue;
                    h = ho + TieGap;
                    moved = true;
                }
            }
            height[b] = h;
            if (h != b.z1)
                lifts[b] = h - b.z1;
            Index(grid, b, 0f);
        }
        return lifts;
    }

    // How far each box's +x and +y side faces must move in so that no two same-facing faces that
    // overlap (along the wall and in height) lie closer than TieGap: two boxes built flush, like a
    // facade in line with the plaster wall next to it, otherwise z-fight. Faces are settled from the
    // outermost in and only ever move in, so the order holds; of two faces in one plane the earlier
    // box's stays in front, as in the Room Kit mock (its depth test keeps the first of equals).
    public static Dictionary<GenBox, Vector2> SideInsets(Stretch st) {
        var insets = new Dictionary<GenBox, Vector2>();
        for (int axis = 0; axis < 2; axis++) {
            bool xFace = axis == 0;
            float P(GenBox b) => xFace ? b.x1 : b.y1;
            float U0(GenBox b) => xFace ? b.y0 : b.x0;
            float U1(GenBox b) => xFace ? b.y1 : b.x1;
            var order = new List<int>();
            for (int k = 0; k < st.boxes.Count; k++) {
                GenBox b = st.boxes[k];
                if (!b.shadowOnly && !string.IsNullOrEmpty(xFace ? b.sx : b.sy) && b.x1 - b.x0 >= .001f && b.y1 - b.y0 >= .001f && b.z1 - b.z0 >= .001f)
                    order.Add(k);
            }
            order.Sort((p, q) => P(st.boxes[p]) != P(st.boxes[q]) ? P(st.boxes[q]).CompareTo(P(st.boxes[p])) : p.CompareTo(q));
            var plane = new Dictionary<GenBox, float>();
            // settled faces by (plane, along the wall) in 4 m cells
            var grid = new Dictionary<long, List<GenBox>>();
            foreach (int k in order) {
                GenBox b = st.boxes[k];
                float h = P(b);
                int pc = Mathf.FloorToInt(h / 4f);
                var near = new List<GenBox>();
                var seen = new HashSet<GenBox>();
                for (int i = pc - 1; i <= pc + 1; i++) {
                    for (int j = Mathf.FloorToInt(U0(b) / 4f); j <= Mathf.FloorToInt(U1(b) / 4f); j++) {
                        if (!grid.TryGetValue(Key(i, j), out var list)) continue;
                        foreach (GenBox o in list) {
                            if (!seen.Add(o) || Exclusive(b, o)) continue;
                            if (Mathf.Min(U1(b), U1(o)) - Mathf.Max(U0(b), U0(o)) > .02f && Mathf.Min(b.z1, o.z1) - Mathf.Max(b.z0, o.z0) > .02f)
                                near.Add(o);
                        }
                    }
                }
                // h only shrinks, so this ends
                for (bool moved = true; moved;) {
                    moved = false;
                    foreach (GenBox o in near) {
                        if (Mathf.Abs(h - plane[o]) >= TieGap - 1e-5f) continue;
                        h = plane[o] - TieGap;
                        moved = true;
                    }
                }
                plane[b] = h;
                if (h != P(b)) {
                    Vector2 v = insets.TryGetValue(b, out Vector2 had) ? had : Vector2.zero;
                    float depth = xFace ? b.x1 - b.x0 : b.y1 - b.y0;
                    float inset = Mathf.Min(P(b) - h, depth * .5f);
                    if (xFace) v.x = inset; else v.y = inset;
                    insets[b] = v;
                }
                for (int j = Mathf.FloorToInt(U0(b) / 4f); j <= Mathf.FloorToInt(U1(b) / 4f); j++) {
                    long key = Key(Mathf.FloorToInt(h / 4f), j);
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<GenBox>();
                    list.Add(b);
                }
            }
        }
        return insets;
    }

    // Kit tile index of a generator tile name ("plaster" -> "rk/plaster"; "=name" is a kit name as is)
    public int Tile(string name) {
        if (string.IsNullOrEmpty(name))
            return -1;
        if (tileCache.TryGetValue(name, out int t))
            return t;
        t = name[0] == '=' ? kit.TileIndex(name.Substring(1)) : kit.TileIndex("rk/" + name);
        if (t < 0) t = kit.TileIndex(name);
        if (t < 0) t = kit.TileIndex("rk/plaster");
        tileCache[name] = t;
        return t;
    }

    int Slot(int tile, int cu, int cv, int seed) {
        if (tile < 0) return 0;
        CityKit.TileDef def = kit.tiles[tile];
        int variant = Mathf.Min(def.variants - 1, (int)(CityKit.Hash(cu, cv, seed + 1) * def.variants));
        return def.slot + Mathf.Max(0, variant);
    }

    // The tile of one 2 m cell of a face named `name` (a tile or a facade family)
    int CellSlot(string name, GenBox b, int cu, int cv, int seed) {
        if (Families.TryGetValue(name, out string[] fam)) {
            float lit = Mathf.Min(0.6f, b.lit * LitScale);
            string pickName = lit > 0f && CityKit.Hash(cu, cv, seed + 7) < lit ? fam[2] : CityKit.Hash(cu, cv, seed + 3) < b.wins ? fam[1] : fam[0];
            return Slot(Tile(pickName), cu, cv, seed);
        }
        return Slot(Tile(name), cu, cv, seed);
    }

    int ShopSlot(int cu, int seed) {
        float k = CityKit.Hash(cu, 0, seed + 17);
        int tile = Tile(k < .4f ? "shutter" : k < .75f ? "shopDoor" : "shopWin");
        if (tile < 0) return 0;
        CityKit.TileDef def = kit.tiles[tile];
        return def.slot + Mathf.Min(def.variants - 1, (int)(CityKit.Hash(cu, 1, seed) * def.variants));
    }

    // True when the shopfront cell at column cu is a door (boarded up: something to dress)
    public static bool ShopIsDoor(int cu, int seed) {
        float k = CityKit.Hash(cu, 0, seed + 17);
        return k >= .4f && k < .75f;
    }

    Builder For(GenBox b, float x, float y) {
        var key = new GroupKey {
            cx = Mathf.FloorToInt(x / ChunkMetres), cy = Mathf.FloorToInt(y / ChunkMetres),
            vis = b.vis, open = b.visOpen,
            shadows = b.shadowOnly ? ShadowCastingMode.ShadowsOnly : b.noShadow ? ShadowCastingMode.Off : ShadowCastingMode.On,
        };
        if (!groups.TryGetValue(key, out Builder builder))
            groups[key] = builder = new Builder();
        return builder;
    }

    public void AddAll(Stretch st) {
        for (int i = 0; i < st.boxes.Count; i++)
            Add(st.boxes[i], i);
    }

    public void Add(GenBox b, int index) {
        if (b.x1 - b.x0 < 0.001f || b.y1 - b.y0 < 0.001f || b.z1 - b.z0 < 0.001f)
            return;
        int seed = b.seed >= 0 ? b.seed : index * 7 + 3;
        float z0 = Mathf.Max(b.z0, clipBelow);
        if (z0 >= b.z1) z0 = b.z1 - 0.01f;
        Builder builder = For(b, (b.x0 + b.x1) * .5f, (b.y0 + b.y1) * .5f);
        // A top moved off a near-equal one takes its side faces along, so no seam opens; a side
        // moved in off a face in its plane takes the top's edge along
        GenBox shown = b;
        bool lifted = topLift.TryGetValue(b, out float lift), inset = sideInset.TryGetValue(b, out Vector2 inward);
        if (lifted || inset) {
            shown = b.Clone();
            shown.z1 += lift;
            shown.x1 -= inward.x;
            shown.y1 -= inward.y;
        }
        if (!string.IsNullOrEmpty(b.top)) {
            Top(builder, shown, seed);
            ContactShade(builder, shown, seed);
        }
        if (!string.IsNullOrEmpty(b.sx) && !Hidden(b, true))
            Side(builder, shown, seed, true, z0);
        if (!string.IsNullOrEmpty(b.sy) && !Hidden(b, false))
            Side(builder, shown, seed + 11, false, z0);
    }

    // A side face is hidden when one box abuts it over its whole width and height
    bool Hidden(GenBox b, bool xFace) {
        if (b.vis >= 0)
            return false;
        float px = b.x1, py = b.y1;
        int i = Mathf.FloorToInt((xFace ? px + .01f : (b.x0 + b.x1) * .5f) / 4f), j = Mathf.FloorToInt((xFace ? (b.y0 + b.y1) * .5f : py + .01f) / 4f);
        if (!solids.TryGetValue(Key(i, j), out var list))
            return false;
        foreach (GenBox o in list) {
            if (o == b || o.z1 < b.z1 - .01f || o.z0 > Mathf.Max(b.z0, clipBelow) + .01f)
                continue;
            if (xFace) {
                if (Mathf.Abs(o.x0 - px) < .02f && o.y0 <= b.y0 + .02f && o.y1 >= b.y1 - .02f) return true;
            } else {
                if (Mathf.Abs(o.y0 - py) < .02f && o.x0 <= b.x0 + .02f && o.x1 >= b.x1 - .02f) return true;
            }
        }
        return false;
    }

    static Vector3 W(float x, float y, float z) => new Vector3(x, -y, -z);

    // Ambient shade on a top face round the foot of everything standing on it (walls, planters,
    // kiosks, the cliff of a higher terrace): strips that darken toward the thing, like the mock's
    // box occlusion. Drawn a hair above the top with the same tiles, so only the shading differs.
    void ContactShade(Builder q, GenBox b, int seed) {
        if (b.x1 - b.x0 < .3f || b.y1 - b.y0 < .3f || b.noShadow && b.z1 - b.z0 < .05f)
            return;
        float z = b.z1;
        var seen = new HashSet<GenBox>();
        int layer = 0;
        for (int i = Mathf.FloorToInt((b.x0 - ShadeWidth) / 4f); i <= Mathf.FloorToInt((b.x1 + ShadeWidth) / 4f); i++) {
            for (int j = Mathf.FloorToInt((b.y0 - ShadeWidth) / 4f); j <= Mathf.FloorToInt((b.y1 + ShadeWidth) / 4f); j++) {
                if (!standing.TryGetValue(Key(i, j), out var list)) continue;
                foreach (GenBox o in list) {
                    if (o == b || !seen.Add(o)) continue;
                    if (o.z0 > z + .15f || o.z1 < z + .3f) continue;
                    if (!(o.x0 < b.x1 + ShadeWidth && o.x1 > b.x0 - ShadeWidth && o.y0 < b.y1 + ShadeWidth && o.y1 > b.y0 - ShadeWidth)) continue;
                    // a few millimetres up: at ~1.6 km from the origin floats can't tell 1 mm apart
                    float lift = .002f + .0004f * (layer++ % 6);
                    // four strips round the foot: west, east, north, south of o (generator space)
                    ShadeRect(q, b, seed, z + lift, o.x0 - ShadeWidth, o.y0, o.x0, o.y1, 0, o.x0);
                    ShadeRect(q, b, seed, z + lift, o.x1, o.y0, o.x1 + ShadeWidth, o.y1, 0, o.x1);
                    ShadeRect(q, b, seed, z + lift, o.x0, o.y0 - ShadeWidth, o.x1, o.y0, 1, o.y0);
                    ShadeRect(q, b, seed, z + lift, o.x0, o.y1, o.x1, o.y1 + ShadeWidth, 1, o.y1);
                }
            }
        }
    }

    // One strip of shade, clipped to the top of b; darkest along `edge` (an x when axis is 0, a y when 1)
    void ShadeRect(Builder q, GenBox b, int seed, float z, float x0, float y0, float x1, float y1, int axis, float edge) {
        x0 = Mathf.Max(x0, b.x0); x1 = Mathf.Min(x1, b.x1);
        y0 = Mathf.Max(y0, b.y0); y1 = Mathf.Min(y1, b.y1);
        if (x1 - x0 < .02f || y1 - y0 < .02f) return;
        var normal = new Vector3(0f, 0f, -1f);
        for (int cu = Mathf.FloorToInt(x0 / TileMetres); cu * TileMetres < x1; cu++) {
            float a = Mathf.Max(x0, cu * TileMetres), c = Mathf.Min(x1, (cu + 1) * TileMetres);
            if (c - a < .005f) continue;
            for (int cv = Mathf.FloorToInt(y0 / TileMetres); cv * TileMetres < y1; cv++) {
                float d = Mathf.Max(y0, cv * TileMetres), e = Mathf.Min(y1, (cv + 1) * TileMetres);
                if (e - d < .005f) continue;
                int slot = CellSlot(b.top, b, cu, cv, seed);
                int start = q.vertices.Count;
                for (int k = 0; k < 4; k++) {
                    float u = k == 1 || k == 2 ? c : a, v = k >= 2 ? e : d;
                    q.vertices.Add(W(u, v, z));
                    q.normals.Add(normal);
                    q.uvs.Add(new Vector2((u - cu * TileMetres) * TexelsPerMetre, 16f - (v - cv * TileMetres) * TexelsPerMetre));
                    q.data.Add(new Vector4(slot, 0f, 0f, 0f));
                    float dist = Mathf.Abs((axis == 0 ? u : v) - edge) / ShadeWidth;
                    float occ = Mathf.Lerp(ShadeDark, 1f, Mathf.Clamp01(dist));
                    q.colors.Add(new Color32((byte)(occ * 255f), 0, 0, 0));
                }
                Triangles(q, start, normal);
            }
        }
    }

    void Top(Builder q, GenBox b, int seed) {
        float z = b.z1;
        var normal = new Vector3(0f, 0f, -1f);
        for (int cu = Mathf.FloorToInt(b.x0 / TileMetres); cu * TileMetres < b.x1; cu++) {
            float a = Mathf.Max(b.x0, cu * TileMetres), c = Mathf.Min(b.x1, (cu + 1) * TileMetres);
            if (c - a < .0005f) continue;
            for (int cv = Mathf.FloorToInt(b.y0 / TileMetres); cv * TileMetres < b.y1; cv++) {
                float d = Mathf.Max(b.y0, cv * TileMetres), e = Mathf.Min(b.y1, (cv + 1) * TileMetres);
                if (e - d < .0005f) continue;
                int slot = CellSlot(b.top, b, cu, cv, seed);
                Quad(q, normal, slot, (u, v) => W(u, v, z), a, c, d, e, cu * TileMetres, cv * TileMetres, true, new Color32(255, 0, 0, 0), 0f, 0f, 0f);
            }
        }
        // The near edges (+x, +y in generator space) catch the light: thin strips flagged for the shader
        if (b.x1 - b.x0 > .3f && b.y1 - b.y0 > .3f) {
            int cu = Mathf.FloorToInt((b.x1 - .01f) / TileMetres), cv = Mathf.FloorToInt((b.y1 - .01f) / TileMetres);
            Quad(q, normal, CellSlot(b.top, b, cu, Mathf.FloorToInt(b.y0 / TileMetres), seed), (u, v) => W(u, v, z + .005f), b.x1 - EdgeBand, b.x1, b.y0, b.y1, cu * TileMetres, Mathf.FloorToInt(b.y0 / TileMetres) * TileMetres, true, new Color32(255, 0, 255, 0), 0f, 0f, 0f);
            Quad(q, normal, CellSlot(b.top, b, Mathf.FloorToInt(b.x0 / TileMetres), cv, seed), (u, v) => W(u, v, z + .005f), b.x0, b.x1 - EdgeBand, b.y1 - EdgeBand, b.y1, Mathf.FloorToInt(b.x0 / TileMetres) * TileMetres, cv * TileMetres, true, new Color32(255, 0, 0, 255), 0f, 0f, 0f);
        }
    }

    // xFace: the face at x = x1 (u runs along y); otherwise the face at y = y1 (u runs along x).
    // v is metres below the top, as the mock maps facades so they hang from the roofline.
    void Side(Builder q, GenBox b, int seed, bool xFace, float z0) {
        string name = xFace ? b.sx : b.sy;
        float u0 = xFace ? b.y0 : b.x0, u1 = xFace ? b.y1 : b.x1;
        float height = b.z1 - z0, fullHeight = b.z1 - b.z0;
        var normal = xFace ? new Vector3(1f, 0f, 0f) : new Vector3(0f, -1f, 0f);
        System.Func<float, float, Vector3> place = xFace
            ? (u, v) => W(b.x1, u, b.z1 - v)
            : (u, v) => W(u, b.y1, b.z1 - v);
        float wall = Mathf.Min(fullHeight, 14f);
        bool family = Families.ContainsKey(name);
        // street level for shopfronts: the floor the building stands on
        float shopZ = float.IsNaN(b.shopZ) ? b.z0 : b.shopZ;
        bool shops = b.shops && family && shopZ >= z0 - .01f && shopZ + ShopBand <= b.z1 + .01f;
        float shopTop = shops ? b.z1 - (shopZ + ShopBand) : float.MaxValue;   // v where the band starts
        float shopBottom = shops ? b.z1 - shopZ : float.MaxValue;
        float grimeV = b.grime && b.z0 > clipBelow + .1f ? fullHeight - GrimeBand : float.MaxValue;
        for (int cu = Mathf.FloorToInt(u0 / TileMetres); cu * TileMetres < u1; cu++) {
            float a = Mathf.Max(u0, cu * TileMetres), c = Mathf.Min(u1, (cu + 1) * TileMetres);
            if (c - a < .0005f) continue;
            for (int cv = 0; cv * TileMetres < height; cv++) {
                float d = cv * TileMetres, e = Mathf.Min(height, (cv + 1) * TileMetres);
                // split around the shop band and the grime strip
                SideSpan(q, b, name, seed, cu, cv, a, c, d, Mathf.Min(e, shopTop), normal, place, wall, grimeV);
                if (e > shopTop && d < shopBottom) {
                    float s0 = Mathf.Max(d, shopTop), s1 = Mathf.Min(e, shopBottom);
                    if (s1 - s0 > .0005f) {
                        int slot = ShopSlot(cu, seed);
                        // shop tiles are stretched over the 2.25 m band, counted from the street
                        float f0 = shopBottom - s0, f1 = shopBottom - s1;
                        Strip(q, normal, slot, place, a, c, s0, s1, cu * TileMetres, f0 * 16f / ShopBand, f1 * 16f / ShopBand, wall, b.vines, new Color32(255, 0, 0, 0));
                    }
                }
                if (e > shopBottom)
                    SideSpan(q, b, name, seed, cu, cv, a, c, Mathf.Max(d, shopBottom), e, normal, place, wall, grimeV);
            }
        }
    }

    void SideSpan(Builder q, GenBox b, string name, int seed, int cu, int cv, float a, float c, float d, float e,
                  Vector3 normal, System.Func<float, float, Vector3> place, float wall, float grimeV) {
        if (e - d < .0005f) return;
        int slot = CellSlot(name, b, cu, cv, seed);
        float baseV = cv * TileMetres;
        if (e > grimeV && d < grimeV) {
            QuadSide(q, normal, slot, place, a, c, d, grimeV, cu * TileMetres, baseV, wall, b.vines, false);
            QuadSide(q, normal, slot, place, a, c, grimeV, e, cu * TileMetres, baseV, wall, b.vines, true);
        } else
            QuadSide(q, normal, slot, place, a, c, d, e, cu * TileMetres, baseV, wall, b.vines, d >= grimeV);
    }

    void QuadSide(Builder q, Vector3 normal, int slot, System.Func<float, float, Vector3> place, float a, float c, float d, float e,
                  float cellU, float cellV, float wall, float vines, bool grime) {
        int start = q.vertices.Count;
        for (int i = 0; i < 4; i++) {
            float u = i == 1 || i == 2 ? c : a, v = i >= 2 ? e : d;
            q.vertices.Add(place(u, v));
            q.normals.Add(normal);
            float tu = (u - cellU) * TexelsPerMetre, tv = (v - cellV) * TexelsPerMetre;
            q.uvs.Add(new Vector2(tu, 16f - tv));
            q.data.Add(new Vector4(slot, vines, v, wall));
            q.colors.Add(new Color32(255, (byte)(grime ? 255 : 0), 0, 0));
        }
        Triangles(q, start, normal);
    }

    void Strip(Builder q, Vector3 normal, int slot, System.Func<float, float, Vector3> place, float a, float c, float d, float e,
               float cellU, float uvTop, float uvBottom, float wall, float vines, Color32 colour) {
        int start = q.vertices.Count;
        for (int i = 0; i < 4; i++) {
            float u = i == 1 || i == 2 ? c : a, v = i >= 2 ? e : d;
            q.vertices.Add(place(u, v));
            q.normals.Add(normal);
            q.uvs.Add(new Vector2((u - cellU) * TexelsPerMetre, i >= 2 ? uvBottom : uvTop));
            q.data.Add(new Vector4(slot, vines, v, wall));
            q.colors.Add(colour);
        }
        Triangles(q, start, normal);
    }

    void Quad(Builder q, Vector3 normal, int slot, System.Func<float, float, Vector3> place, float a, float c, float d, float e,
              float cellU, float cellV, bool flipV, Color32 colour, float vines, float below, float wall) {
        int start = q.vertices.Count;
        for (int i = 0; i < 4; i++) {
            float u = i == 1 || i == 2 ? c : a, v = i >= 2 ? e : d;
            q.vertices.Add(place(u, v));
            q.normals.Add(normal);
            float tu = (u - cellU) * TexelsPerMetre, tv = (v - cellV) * TexelsPerMetre;
            q.uvs.Add(new Vector2(tu, flipV ? 16f - tv : tv));
            q.data.Add(new Vector4(slot, vines, below, wall));
            q.colors.Add(colour);
        }
        Triangles(q, start, normal);
    }

    static void Triangles(Builder q, int start, Vector3 normal) {
        Vector3 a = q.vertices[start], b = q.vertices[start + 1], c = q.vertices[start + 2];
        bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
        int[] order = { 0, 1, 2, 0, 2, 3 };
        for (int i = 0; i < 6; i += 3) {
            q.triangles.Add(start + order[i]);
            q.triangles.Add(start + order[flip ? i + 2 : i + 1]);
            q.triangles.Add(start + order[flip ? i + 1 : i + 2]);
        }
    }

    // The finished meshes, one per group
    public IEnumerable<(GroupKey key, Mesh mesh)> Meshes() {
        foreach (var pair in groups) {
            Builder q = pair.Value;
            if (q.vertices.Count == 0) continue;
            var mesh = new Mesh { name = "Stretch " + pair.Key.cx + "," + pair.Key.cy + (pair.Key.vis >= 0 ? " vis " + pair.Key.vis + (pair.Key.open ? " open" : " closed") : ""), hideFlags = HideFlags.HideAndDontSave };
            mesh.indexFormat = q.vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(q.vertices);
            mesh.SetNormals(q.normals);
            mesh.SetUVs(0, q.uvs);
            mesh.SetUVs(1, q.data);
            mesh.SetColors(q.colors);
            mesh.SetTriangles(q.triangles, 0);
            mesh.RecalculateBounds();
            yield return (pair.Key, mesh);
        }
    }

    public int VertexCount {
        get {
            int n = 0;
            foreach (Builder q in groups.Values) n += q.vertices.Count;
            return n;
        }
    }
}
