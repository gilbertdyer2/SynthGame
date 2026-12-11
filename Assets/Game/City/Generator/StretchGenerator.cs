using System;
using System.Collections.Generic;
using UnityEngine;

// mulberry32, as the Room Kit mock's rngOf: deterministic per seed
public class StretchRng
{
    uint a;
    public StretchRng(int seed) { a = unchecked((uint)seed); }

    public float Next() {
        unchecked {
            a += 0x6D2B79F5u;
            uint t = (a ^ (a >> 15)) * (1u | a);
            t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
            return (float)((t ^ (t >> 14)) / 4294967296.0);
        }
    }

    public float Range(float a0, float b0) => a0 + Next() * (b0 - a0);
    public int Int(int a0, int b0) => (int)Math.Floor(a0 + Next() * (b0 - a0 + 1));
    public T Pick<T>(IList<T> list) => list[Math.Min(list.Count - 1, (int)(Next() * list.Count))];

    public T Weighted<T>(IList<T> items, Func<T, float> weight) {
        float total = 0f;
        foreach (T it in items) total += weight(it);
        float x = Next() * total;
        foreach (T it in items) {
            x -= weight(it);
            if (x <= 0f) return it;
        }
        return items[items.Count - 1];
    }
}

// The stretch generator: a C# port of the Room Kit mock (tools/room_kit/gen.js). A stretch is one
// continuous walk up a hillside: rooms (terraces, plazas, ledges, stair fights, indoor rooms) joined
// by connectors (stairs, ramps, level walks, doors, alleys), each room placed behind the last. This
// part plans the chain of room types and places them; the Rooms / Connectors / City parts build
// the geometry, Spawns the waves, and WalkMap what can be walked on.
public partial class StretchGenerator
{
    public const float StepRise = 0.3f, StepRun = 0.5f, Bot = -60f;
    static readonly Vector3 Sodium = Hex(0xffb45c), Warm = Hex(0xffc98a), Jade = Hex(0x74d1bd);

    static Vector3 Hex(int rgb) => new Vector3(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

    readonly RoomCatalog catalog;
    readonly StretchSettings opts;
    readonly StretchRng r;
    readonly AreaDef A;
    readonly string area;
    readonly Stretch st;
    readonly List<(GRect rect, StretchRoom room)> foot = new List<(GRect, StretchRoom)>();
    float sizeK = 1.3f;
    const int Det = 2;

    List<StretchRoom> rooms => st.rooms;

    StretchGenerator(StretchSettings settings, RoomCatalog cat, int seed) {
        catalog = cat;
        opts = settings;
        r = new StretchRng(seed * 7919 + 13);
        area = settings.area;
        A = cat.Area(area);
        if (A != null)
            area = A.id;
        st = new Stretch { settings = settings, area = A };
        sizeK = settings.size;
    }

    // Generates a stretch with these settings. The seed is the settings' (or `seed` when given).
    public static Stretch Generate(StretchSettings settings, RoomCatalog catalog = null, int seed = 0) {
        catalog = catalog != null ? catalog : RoomCatalog.Default;
        settings = settings ?? new StretchSettings();
        if (seed == 0)
            seed = settings.seed != 0 ? settings.seed : 1;
        var g = new StretchGenerator(settings, catalog, seed);
        g.Run();
        g.st.walk = WalkMap.Build(g.st);
        KeepSpawnsReachable(g.st);
        return g.st;
    }

    // Every enemy has to be one you can walk up to (a pocket behind cover or a roof no plank
    // reaches would make its room impossible to clear): unreachable spawns move to the nearest
    // reachable floor of their room, or go
    static void KeepSpawnsReachable(Stretch st) {
        WalkMap w = st.walk;
        if (w == null || st.spawns.Count == 0)
            return;
        int[] reach = w.Reach(GenSpace.ToGround(st.StartPoint.x, st.StartPoint.y));
        bool Good(int i, int j, int room) => w.InGrid(i, j) && reach[w.Index(i, j)] >= 0 && w.OwnerOf(i, j) == room && w.KindOf(i, j) == WalkMap.Kind.Floor;
        for (int n = st.spawns.Count - 1; n >= 0; n--) {
            GenSpawn s = st.spawns[n];
            var (ci, cj) = w.CellOfGen(s.x, s.y);
            if (Good(ci, cj, s.room))
                continue;
            bool moved = false;
            for (int r = 1; r <= 24 && !moved; r++) {
                for (int di = -r; di <= r && !moved; di++) {
                    for (int dj = -r; dj <= r && !moved; dj++) {
                        if (Mathf.Abs(di) != r && Mathf.Abs(dj) != r) continue;
                        // a cell with floor all round, so the enemy fits
                        if (!Good(ci + di, cj + dj, s.room) || !Good(ci + di + 1, cj + dj, s.room) || !Good(ci + di - 1, cj + dj, s.room)
                            || !Good(ci + di, cj + dj + 1, s.room) || !Good(ci + di, cj + dj - 1, s.room)) continue;
                        Vector2 c = w.CenterGen(ci + di, cj + dj);
                        s.x = c.x; s.y = c.y; s.z = w.HeightOf(ci + di, cj + dj);
                        moved = true;
                    }
                }
            }
            if (!moved)
                st.spawns.RemoveAt(n);
        }
    }

    // ---------------------------------------------------------------- small helpers

    float rf(float a, float b) => r.Range(a, b);
    int ri(int a, int b) => r.Int(a, b);
    T pick<T>(IList<T> list) => r.Pick(list);

    RoomTypeDef Def(string type) => catalog.Type(type) ?? catalog.Type("plaza");
    bool Off(string type) => opts.Disabled(type) || (catalog.Type(type) != null && !catalog.Type(type).enabled);

    static float EdgeLen(StretchRoom R, Edge e) => Edges.AlongY(e) ? R.y1 - R.y0 : R.x1 - R.x0;

    static Vector2 EdgeAt(StretchRoom R, Edge e, float a, float inset) {
        switch (e) {
            case Edge.X0: return new Vector2(R.x0 + inset, a);
            case Edge.X1: return new Vector2(R.x1 - inset, a);
            case Edge.Y0: return new Vector2(a, R.y0 + inset);
            default: return new Vector2(a, R.y1 - inset);
        }
    }

    static (float a, float b) EdgeRange(StretchRoom R, Edge e) => Edges.AlongY(e) ? (R.y0, R.y1) : (R.x0, R.x1);

    static List<Opening> OpenOn(StretchRoom R, Edge e) => R.open.FindAll(o => o.edge == e);

    // Parts of an edge not taken by openings
    static List<(float a, float b)> FreeSegs(StretchRoom R, Edge e, float pad) {
        var (a, b) = EdgeRange(R, e);
        var cuts = new List<(float, float)>();
        foreach (Opening o in R.open) {
            if (o.edge == e)
                cuts.Add((o.a0 - pad, o.a1 + pad));
        }
        cuts.Sort((p, q) => p.Item1.CompareTo(q.Item1));
        var outList = new List<(float, float)>();
        float c = a;
        foreach (var (p, q) in cuts) {
            if (p > c) outList.Add((c, Mathf.Min(p, b)));
            c = Mathf.Max(c, q);
        }
        if (c < b) outList.Add((c, b));
        outList.RemoveAll(s => s.Item2 - s.Item1 <= 0.3f);
        return outList;
    }

    static bool NearOpen(StretchRoom R, float x, float y, float d) {
        foreach (Opening o in R.open) {
            Vector2 p = EdgeAt(R, o.edge, (o.a0 + o.a1) * 0.5f, 0f);
            if (Mathf.Sqrt((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y)) < d + (o.a1 - o.a0) * 0.5f)
                return true;
        }
        return false;
    }

    static bool Free(StretchRoom R, float x, float y, float rad) {
        if (x < R.x0 + rad || x > R.x1 - rad || y < R.y0 + rad || y > R.y1 - rad)
            return false;
        foreach (Blocker b in R.obs) {
            if (x > b.rect.x0 - rad && x < b.rect.x1 + rad && y > b.rect.y0 - rad && y < b.rect.y1 + rad)
                return false;
        }
        return true;
    }

    static bool HitsObs(StretchRoom R, GRect box) {
        foreach (Blocker q in R.obs) {
            if (q.rect.x0 < box.x1 && q.rect.x1 > box.x0 && q.rect.y0 < box.y1 && q.rect.y1 > box.y0)
                return true;
        }
        return false;
    }

    static float ZAt(StretchRoom R, float x, float y) {
        if (R.floor != null) {
            float? f = R.floor(x, y);
            return f ?? R.z;
        }
        return R.z;
    }

    static float? ZAtNullable(StretchRoom R, float x, float y) => R.floor != null ? R.floor(x, y) : R.z;

    // ---------------------------------------------------------------- emitting

    GenBox Box(GenBox b) {
        st.boxes.Add(b);
        return b;
    }

    GenBox Box(GRect at, float z0, float z1, string top, string sx = null, string sy = null) =>
        Box(new GenBox { x0 = at.x0, y0 = at.y0, x1 = at.x1, y1 = at.y1, z0 = z0, z1 = z1, top = top, sx = sx, sy = sy });

    GenBox Box(float x0, float y0, float x1, float y1, float z0, float z1, string top, string sx = null, string sy = null) =>
        Box(new GenBox { x0 = x0, y0 = y0, x1 = x1, y1 = y1, z0 = z0, z1 = z1, top = top, sx = sx, sy = sy });

    // A box that also blocks walking in the room (tall when it stands higher than 1.3 m)
    GenBox Solid(StretchRoom R, GenBox b) {
        Box(b);
        float floorZ = ZAt(R, (b.x0 + b.x1) * 0.5f, (b.y0 + b.y1) * 0.5f);
        R.obs.Add(new Blocker(new GRect(b.x0, b.y0, b.x1, b.y1), b.z1 - floorZ > 1.3f ? BlockKind.Tall : BlockKind.Low));
        return b;
    }

    GenSprite Spr(string k, float x, float y, float z) {
        var s = new GenSprite { k = k, x = x, y = y, z = z };
        st.sprites.Add(s);
        return s;
    }

    GenSprite Tree(float x, float y, float z, int w, int h, string style) {
        GenSprite s = Spr("tree", x, y, z);
        s.w = w; s.h = h; s.style = style; s.seed = ri(1, 999);
        return s;
    }

    GenSprite Bush(float x, float y, float z, int w, int h, string style, int seed = -1) {
        GenSprite s = Spr("bush", x, y, z);
        s.w = w; s.h = h; s.style = style; s.seed = seed >= 0 ? seed : ri(1, 999);
        return s;
    }

    void Light(float x, float y, float z, Vector3 c, float i, float rad) =>
        st.lights.Add(new GenLight { x = x, y = y, z = z, color = c, intensity = i, radius = rad });

    void Wire(Vector3 a, Vector3 b, float sag) => st.wires.Add(new GenWire { from = a, to = b, sag = sag });

    // ---------------------------------------------------------------- chain planning

    struct PlanItem
    {
        public string type;
        public float scale;
        public bool door;
    }

    List<string> EnabledTypes(char cls) {
        var list = new List<string>();
        foreach (RoomTypeDef T in catalog.types) {
            if (Off(T.id) || !T.InArea(area) || T.end || T.hidden)
                continue;
            if (cls != '\0' && T.cls != cls)
                continue;
            list.Add(T.id);
        }
        return list;
    }

    string ChooseType(char cls, string prev) {
        bool indoor = opts.indoorAs != "side" && r.Next() < opts.indoor;
        List<string> list = EnabledTypes(cls).FindAll(k => !Def(k).special && Def(k).indoor == indoor && !Def(k).close);
        if (list.Count == 0) list = EnabledTypes(cls).FindAll(k => !Def(k).special && !Def(k).indoor && !Def(k).close);
        if (list.Count == 0) list = EnabledTypes('\0').FindAll(k => !Def(k).special && !Def(k).close);
        if (list.Count == 0) list = new List<string> { "plaza" };
        return r.Weighted(list, k => (k == prev ? 0.2f : 1f) * (k == "stairhall" ? opts.stairFights * 3f : Mathf.Max(0.01f, Def(k).weight)));
    }

    string SpecialPick(Dictionary<string, int> used) {
        var list = new List<string>();
        foreach (string k in new[] { "safe", "reward", "melody", "buskers", "bandshell", "overlook" }) {
            RoomTypeDef T = catalog.Type(k);
            if (T == null || Off(k) || !T.InArea(area) || (used.TryGetValue(k, out int n) && n >= 1))
                continue;
            list.Add(k);
        }
        foreach (RoomTypeDef T in catalog.types) {
            // specials added to the catalog later join the pool
            if (T.special && !T.end && !T.hidden && !list.Contains(T.id) && Array.IndexOf(new[] { "safe", "reward", "melody", "buskers", "bandshell", "overlook" }, T.id) < 0
                && !Off(T.id) && T.InArea(area) && !used.ContainsKey(T.id))
                list.Add(T.id);
        }
        return list.Count > 0 ? pick(list) : null;
    }

    string EndType() {
        if (!opts.ending) return null;
        if (area == "concert" && !Off("amphi")) return "amphi";
        if (!Off("miniboss")) return "miniboss";
        foreach (RoomTypeDef T in catalog.types) {
            if (T.end && !Off(T.id) && T.InArea(area))
                return T.id;
        }
        return null;
    }

    List<PlanItem> PlanChain(int n, string flow) {
        var seq = new List<PlanItem>();
        char cls = 'M';
        int run = 0, since = 0;
        var used = new Dictionary<string, int>();
        for (int i = 0; i < n; i++) {
            if (flow == "crescendo") cls = "TMTMTOTMTO"[i % 10];
            else {
                float tT, tM;
                if (cls == 'O') { tT = .55f; tM = .4f; }
                else if (cls == 'M') { tT = .4f; tM = .2f; }
                else { tT = run >= 2 ? 0f : .35f; tM = .25f; }
                float x = r.Next();
                cls = x < tT ? 'T' : x < tT + tM ? 'M' : 'O';
            }
            run = cls == 'T' ? run + 1 : 0;
            string type = ChooseType(cls, seq.Count > 0 ? seq[seq.Count - 1].type : null);
            seq.Add(new PlanItem { type = type, scale = flow == "crescendo" ? .75f + .6f * i / Mathf.Max(1, n - 1) : 1f });
            since++;
            if (since >= 3 && r.Next() < opts.specials && i < n - 1) {
                string sp = SpecialPick(used);
                if (sp != null) {
                    used[sp] = used.TryGetValue(sp, out int c) ? c + 1 : 1;
                    seq.Add(new PlanItem { type = sp, scale = 1f });
                    since = 0;
                    if (!Def(sp).combat) cls = 'O';
                }
            }
        }
        // every so often the path goes indoors for a few rooms
        var closeT = new List<string>();
        foreach (RoomTypeDef T in catalog.types) {
            if (T.indoor && T.close && !Off(T.id))
                closeT.Add(T.id);
        }
        if (closeT.Count > 0 && seq.Count > 3 && r.Next() < opts.indoorRuns) {
            int at = 2 + (int)(r.Next() * Mathf.Max(1, seq.Count - 3));
            int n2 = r.Next() < .5f ? 2 : 3;
            var runList = new List<PlanItem>();
            List<string> notStair = closeT.FindAll(t => t != "stairwell");
            for (int k = 0; k < n2; k++) {
                string t = k == n2 - 1 && closeT.Contains("stairwell") && r.Next() < .6f ? "stairwell" : (notStair.Count > 0 ? pick(notStair) : closeT[0]);
                runList.Add(new PlanItem { type = t, scale = 1f, door = true });
            }
            if (runList[0].type == "stairwell") {
                PlanItem first = runList[0];
                first.type = notStair.Count > 0 ? notStair[0] : "arcade";
                runList[0] = first;
            }
            seq.InsertRange(Mathf.Min(at, seq.Count), runList);
        }
        string endT = EndType();
        if (endT != null)
            seq.Add(new PlanItem { type = endT, scale = 1f });
        return seq;
    }

    // ---------------------------------------------------------------- layout

    (float L, float W) SizeOf(string type, float scale) {
        RoomTypeDef T = Def(type);
        float k = Mathf.Sqrt(scale <= 0f ? 1f : scale) * (T.cls == 'T' || T.indoor || T.hidden ? 1f : sizeK);
        return (rf(T.length.x, T.length.y) * k, rf(T.width.x, T.width.y) * k);
    }

    static string KindFor(float dz) => dz < -.45f ? "down" : dz < .45f ? "level" : dz < 2f ? "ramp" : dz > 5f ? "landing" : "stairs";

    static float GapFor(float dz, string kind = null) {
        kind ??= KindFor(dz);
        switch (kind) {
            case "door": return 1.2f;
            case "level": return 4f;
            case "down": return Mathf.Ceil(-dz / StepRise) * StepRun + 1f;
            case "ramp": return Mathf.Ceil(dz / .15f) * StepRun;
            default: return Mathf.Max(1f, Mathf.Ceil(dz / StepRise)) * StepRun + (kind == "landing" ? 2f : 0f);
        }
    }

    // How far each connector climbs: 'steady' climbs at every room, 'terraced' keeps districts level
    // and climbs in bursts, 'rolling' wanders up and down while still ending higher than it began
    float DzFor(string type) {
        if (type == "bridge") return rf(-.3f, .3f);
        float q = r.Next();
        switch (opts.climb) {
            case "steady": return q < .1f ? rf(5.4f, 7.2f) : q < .24f ? rf(.9f, 1.7f) : q < .3f ? rf(0f, .3f) : rf(2.4f, 4.4f);
            case "rolling": return q < .3f ? rf(-.2f, .2f) : q < .58f ? rf(-2f, -.6f) : rf(.8f, 2.6f);
            default: return q < .48f ? rf(-.2f, .2f) : q < .62f ? rf(-1.4f, -.6f) : q < .84f ? rf(3f, 4.5f) : rf(5.2f, 7f);
        }
    }

    class AttachOpts
    {
        public string kind;
        public float alleyLen = 7f;
        public float? crossMin;
        public char only;
        // Where along A's edge the way out sits and where B sits across it (0..1 of the free range; the tutorial's fixed layout)
        public float? at, across;
    }

    bool FootHits(StretchRoom except, GRect b, GRect stair) {
        foreach (var (rect, room) in foot) {
            if (room != null && room == except)
                continue;
            if (rect.Overlaps(b, 1.2f) || rect.Overlaps(stair, .4f))
                return true;
        }
        return false;
    }

    // Places room B behind room A through A's back edge on `axis` with a climb of `dz`; returns the
    // connector, or null when there is no space
    StretchConn Attach(StretchRoom Ar, StretchRoom B, char axis, float dz, AttachOpts o) {
        string kind = o?.kind ?? KindFor(dz);
        float g = kind == "alley" ? Mathf.Max(Mathf.Ceil(Mathf.Abs(dz) / StepRise) * StepRun + 3f, o.alleyLen) : GapFor(dz, kind);
        float open = kind == "door" ? 1.8f : kind == "alley" ? Mathf.Min(rf(2.4f, 3.2f), B.W - 1.6f) : Mathf.Min(rf(3.2f, 4.4f), B.W - 1.6f);
        Edge aEdge = axis == 'x' ? Edge.X0 : Edge.Y0;
        var (a0, a1) = EdgeRange(Ar, aEdge);
        // where the stair leaves A: inside the free part of A's edge, and inside A's top segment for climbing rooms
        float lo = a0 + 1f, hi = a1 - 1f - open;
        if (Ar.rise > 0f && Ar.axis != axis) {
            var (ta, tb) = TopRange(Ar);
            lo = Mathf.Max(lo, ta + .5f);
            hi = Mathf.Min(hi, tb - .5f - open);
        }
        if (hi < lo)
            return null;
        for (int tries = 0; tries < 14; tries++) {
            float s = o?.at != null && tries == 0 ? Mathf.Lerp(lo, hi, o.at.Value) : rf(lo, hi), mid = s + open / 2f, L = B.L, W = B.W;
            float offMin = Mathf.Min(1.5f, Mathf.Max(.5f, (W - open) / 2f - .01f));
            float offMax = W - offMin - open;
            if (o?.crossMin != null) offMax = Mathf.Min(offMax, s - o.crossMin.Value);
            if (offMax < offMin) continue;
            float off = o?.across != null && tries == 0 ? Mathf.Lerp(offMin, offMax, o.across.Value) : rf(offMin, offMax);
            GRect b, stair;
            if (axis == 'x') {
                float x1 = Ar.x0 - g;
                b = new GRect(x1 - L, s - off, x1, s - off + W);
                stair = new GRect(Ar.x0 - g, s, Ar.x0, s + open);
            } else {
                float y1 = Ar.y0 - g;
                b = new GRect(s - off, y1 - L, s - off + W, y1);
                stair = new GRect(s, Ar.y0 - g, s + open, Ar.y0);
            }
            bool clash = false;
            foreach (Opening op in Ar.open) {
                if (op.edge == aEdge && op.a0 < s + open + 1.2f && op.a1 > s - 1.2f) { clash = true; break; }
            }
            if (clash) continue;
            if (FootHits(Ar, b, stair)) continue;
            B.SetRect(b);
            B.entryEdge = axis == 'x' ? Edge.X1 : Edge.Y1;
            int k = st.conns.Count;
            B.open.Add(new Opening { edge = B.entryEdge, a0 = s, a1 = s + open, conn = k });
            Ar.open.Add(new Opening { edge = aEdge, a0 = s, a1 = s + open, conn = k });
            B.entryPt = axis == 'x' ? new Vector2(B.x1 - 1f, mid) : new Vector2(mid, B.y1 - 1f);
            return new StretchConn { axis = axis, from = Ar.index, to = B.index, s = s, open = open, g = g, zFrom = Ar.ZExit, zTo = B.z, kind = kind, stair = stair, alleyLen = o?.alleyLen ?? 7f };
        }
        return null;
    }

    // The flat top of a climbing room along its axis (its back end), known before it is built:
    // a side exit has to leave from there, at the room's top height
    static (float a, float b) TopRange(StretchRoom R) {
        float lo = R.axis == 'x' ? R.x0 : R.y0, span = R.axis == 'x' ? R.x1 - R.x0 : R.y1 - R.y0;
        float top = R.type == "stairhall" ? 3.2f : R.type == "stairwell" ? 3f : span / 3f;
        return (lo, lo + top);
    }

    static Seg TopSeg(StretchRoom R) {
        Seg best = new Seg(0, 0, float.NegativeInfinity);
        foreach (Seg s in R.segs) {
            if (!s.Flight && s.z > best.z)
                best = s;
        }
        return best;
    }

    public static float AlleyZ(StretchConn c, float u) {
        int n = Mathf.Max(0, Mathf.RoundToInt(Mathf.Abs(c.zTo - c.zFrom) / StepRise));
        float run = n * StepRun, fa = (c.g - run) / 2f;
        if (u <= fa) return c.zFrom;
        if (u >= fa + run) return c.zTo;
        return c.zFrom + (c.zTo - c.zFrom) * (u - fa) / Mathf.Max(.01f, run);
    }

    StretchRoom NewRoom(string type, float z, float scale) {
        var (L, W) = SizeOf(type, scale);
        RoomTypeDef T = Def(type);
        var R = new StretchRoom { index = rooms.Count, type = type, def = T, z = z, L = L, W = W, scale = scale, rise = T.rise };
        if (T.rise > 0f)
            R.zTop = z + (type == "ledge" ? T.rise * 2f / 3f : T.rise);
        R.lampsLit = A.time != "morning";
        R.lit = A.lit;
        ChooseVariant(R);
        return R;
    }

    // Authored variants replace the generated interior and fix the room's size
    void ChooseVariant(StretchRoom R) {
        RoomTypeDef T = R.def;
        if (!opts.useVariants || T == null || !T.HasVariants || r.Next() >= T.variantChance)
            return;
        var list = T.variants.FindAll(v => v != null);
        RoomLayout v = pick(list);
        Rect bounds = RoomVariants.FloorBounds(v);
        if (bounds.width < 4f || bounds.height < 4f)
            return;
        R.variant = v;
        // Along / across travel: variants are authored with travel along x; rooms on the y axis swap
        R.L = bounds.width;
        R.W = bounds.height;
    }

    void Push(StretchRoom R, StretchConn c) {
        rooms.Add(R);
        foot.Add((R.Rect, R));
        if (c != null) {
            c.k = st.conns.Count;
            st.conns.Add(c);
            foot.Add((c.stair, null));
        }
    }

    StretchRoom Make(string type, float z, float scale, char axis) {
        StretchRoom R = NewRoom(type, z, scale);
        R.axis = axis;
        rooms.Add(R);
        return R;
    }

    StretchRoom PlaceAfter(StretchRoom P, string type, float scale, char prefer = '\0', AttachOpts lim = null) {
        // pick the exit axis: straight rooms keep their axis; others turn to stay centred on screen
        char[] axes;
        if (lim != null && lim.only != '\0') axes = new[] { lim.only };
        else if (Def(P.type).straight) axes = new[] { P.axis };
        else {
            float u = (P.x0 + P.x1) / 2f - (P.y0 + P.y1) / 2f;
            char first = prefer != '\0' ? prefer : u > 6f ? 'x' : u < -6f ? 'y' : (r.Next() < .5f ? 'x' : 'y');
            axes = first == 'x' ? new[] { 'x', 'y' } : new[] { 'y', 'x' };
        }
        foreach (char ax in axes) {
            for (int t = 0; t < 4; t++) {
                float dz = lim != null && lim.kind == "door" ? 0f : DzFor(type);
                StretchRoom R = NewRoom(type, P.ZExit + dz, scale);
                R.axis = ax;
                StretchConn c = null;
                if (lim == null && type != "bridge" && r.Next() < opts.alleys)
                    c = Attach(P, R, ax, dz, new AttachOpts { kind = "alley", alleyLen = rf(6f, 10f) });
                if (c == null)
                    c = Attach(P, R, ax, dz, lim);
                if (c == null) {
                    // drop the openings a failed try left behind (Attach only adds them on success)
                    continue;
                }
                Push(R, c);
                return R;
            }
        }
        return null;
    }

    // ---------------------------------------------------------------- the whole stretch

    void Run() {
        if (A == null) {
            st.notes.Add("no area " + opts.area);
            return;
        }
        char startAxis = r.Next() < .5f ? 'x' : 'y';

        if (opts.tutorial) {
            RunTutorial();
            return;
        }
        if (!string.IsNullOrEmpty(opts.single)) {
            RunSingle(opts.single);
            return;
        }

        List<PlanItem> plan = opts.flow == "spine" ? null : PlanChain(opts.rooms, opts.flow);
        StretchRoom first = opts.flow == "spine" ? Make(pick(new[] { "plaza", "court", "terrace" }), 0f, 1f, startAxis) : Make(plan[0].type, 0f, plan[0].scale, startAxis);
        var (L0, W0) = SizeOf(first.type, first.scale);
        if (first.variant != null) { L0 = first.L; W0 = first.W; }
        first.x0 = 0f; first.y0 = 0f;
        if (startAxis == 'x') { first.x1 = L0; first.y1 = W0; }
        else { first.y1 = L0; first.x1 = W0; }
        float mid = (startAxis == 'x' ? first.y1 : first.x1) / 2f;
        first.open.Add(new Opening { edge = startAxis == 'x' ? Edge.X1 : Edge.Y1, a0 = mid - 2f, a1 = mid + 2f });
        first.entryEdge = startAxis == 'x' ? Edge.X1 : Edge.Y1;
        first.entryPt = startAxis == 'x' ? new Vector2(first.x1 - 1f, first.y1 / 2f) : new Vector2(first.x1 / 2f, first.y1 - 1f);
        foot.Add((first.Rect, first));

        if (opts.flow == "fork") RunFork(first, plan);
        else if (opts.flow == "spine") RunSpine(first);
        else {
            StretchRoom P = first;
            for (int i = 1; i < plan.Count; i++) {
                StretchRoom R = plan[i].door ? PlaceAfter(P, plan[i].type, plan[i].scale, '\0', new AttachOpts { kind = "door" }) : null;
                if (R == null) R = PlaceAfter(P, plan[i].type, plan[i].scale);
                if (R != null && plan[i].door) R.run = true;
                if (R == null) R = PlaceAfter(P, "court", 1f) ?? PlaceAfter(P, "terrace", 1f);
                if (R == null) { st.notes.Add("stopped at " + P.index + ": no space for " + plan[i].type); break; }
                if (R.type != plan[i].type) st.notes.Add(plan[i].type + " did not fit after room " + P.index + "; used a " + R.type);
                P = R;
            }
        }

        AddArrival(first, startAxis);
        AddSideRooms();
        BuildAll();
    }

    // A small landing in front of the first room, joined to it by a level walk: the run starts
    // there, so the first fight begins when you step in, like every other
    void AddArrival(StretchRoom first, char axis) {
        Opening entry = first.open.Find(o => o.edge == first.entryEdge && o.conn < 0);
        if (entry == null)
            return;
        const float g = 4f, depth = 6f;
        float w = Mathf.Max(6.5f, entry.a1 - entry.a0 + 2.4f), mid = (entry.a0 + entry.a1) / 2f;
        StretchRoom L = NewRoom("landing", first.z, 1f);
        L.variant = null;
        L.axis = axis;
        GRect stair;
        if (axis == 'x') {
            L.SetRect(new GRect(first.x1 + g, mid - w / 2f, first.x1 + g + depth, mid + w / 2f));
            stair = new GRect(first.x1, entry.a0, first.x1 + g, entry.a1);
        } else {
            L.SetRect(new GRect(mid - w / 2f, first.y1 + g, mid + w / 2f, first.y1 + g + depth));
            stair = new GRect(entry.a0, first.y1, entry.a1, first.y1 + g);
        }
        foreach (var (rect, room) in foot) {
            if (room != first && (rect.Overlaps(L.Rect, 1f) || rect.Overlaps(stair, .3f)))
                return;
        }
        int k = st.conns.Count;
        L.open.Add(new Opening { edge = axis == 'x' ? Edge.X0 : Edge.Y0, a0 = entry.a0, a1 = entry.a1, conn = k });
        L.entryEdge = axis == 'x' ? Edge.X1 : Edge.Y1;
        entry.conn = k;
        rooms.Add(L);
        foot.Add((L.Rect, L));
        st.conns.Add(new StretchConn { k = k, axis = axis, from = L.index, to = first.index, s = entry.a0, open = entry.a1 - entry.a0, g = g, zFrom = L.z, zTo = first.z, kind = "level", stair = stair });
        foot.Add((stair, null));
        st.arrival = L;
    }

    void RunSingle(string type) {
        StretchRoom first = Make("landing", 0f, 1f, 'x');
        first.SetRect(new GRect(0, 0, 7, 7));
        first.open.Add(new Opening { edge = Edge.X1, a0 = 1.5f, a1 = 5.5f });
        first.entryPt = new Vector2(6f, 3.5f);
        foot.Add((first.Rect, first));
        StretchRoom R = PlaceAfter(first, type, 1f, 'x');
        if (R != null && !Def(type).end)
            PlaceAfter(R, "landing", 1f, R.axis == 'x' ? 'y' : 'x');
        BuildAll();
    }

    void RunFork(StretchRoom first, List<PlanItem> plan) {
        StretchRoom P = first;
        int i = 1, want = opts.rooms;
        while (i < want) {
            if (i % 3 == 1 && i + 2 < want + 1) {
                // fork: tight branch on one side, open branch on the other, rejoin above
                string tight = ChooseType('T', null), openT = ChooseType(r.Next() < .5f ? 'O' : 'M', null);
                // a side path through a building: one branch of the fork goes indoors
                List<string> inT = EnabledTypes('\0').FindAll(k => Def(k).indoor && k != "concourse" && !Def(k).straight);
                if (opts.indoorAs != "path" && inT.Count > 0 && r.Next() < Mathf.Min(.6f, opts.indoor * 2.5f)) tight = pick(inT);
                // a branch has to turn toward the rejoin, so climbing rooms become courts or alleys here
                string tFlat = Def(tight).straight ? (Off("alley") ? "court" : "alley") : tight;
                StretchRoom Bx = PlaceAfter(P, r.Next() < .5f ? tFlat : openT, 1f, 'x', new AttachOpts { only = 'x', crossMin = P.y0 });
                StretchRoom By = Bx != null ? PlaceAfter(P, Bx.type == tFlat ? openT : tFlat, 1f, 'y', new AttachOpts { only = 'y', crossMin = P.x0 }) : null;
                if (Bx == null) {
                    StretchRoom R = PlaceAfter(P, ChooseType('\0', null), 1f);
                    if (R == null) break;
                    P = R; i++;
                    continue;
                }
                if (By == null) { P = Bx; i++; st.notes.Add("fork at room " + Bx.index + " had no room for a second branch"); continue; }
                Bx.branch = "left"; By.branch = "right";
                // rejoin: behind both
                StretchRoom J = NewRoom(ChooseType('O', null), Mathf.Max(Bx.ZExit, By.ZExit) + (opts.climb == "steady" ? rf(2.6f, 3.6f) : rf(0f, 1.4f)), 1f);
                float g1 = GapFor(J.z - Bx.ZExit), g2 = GapFor(J.z - By.ZExit);
                J.x1 = By.x0 - g2; J.x0 = J.x1 - Mathf.Max(J.L, 12f); J.y1 = Bx.y0 - g1; J.y0 = J.y1 - Mathf.Max(J.W, 12f);
                J.axis = r.Next() < .5f ? 'x' : 'y';
                float ox0 = Mathf.Max(J.x0, Bx.x0) + 1f, ox1 = Mathf.Min(J.x1, Bx.x1) - 1f, oy0 = Mathf.Max(J.y0, By.y0) + 1f, oy1 = Mathf.Min(J.y1, By.y1) - 1f;
                bool clash = false;
                foreach (var (rect, room) in foot) {
                    if (room != Bx && room != By && rect.Overlaps(J.Rect, 1f)) { clash = true; break; }
                }
                if (ox1 - ox0 < 3.4f || oy1 - oy0 < 3.4f || clash) {
                    P = By; i += 2; Bx.deadEnd = true;
                    st.notes.Add("the branches after room " + P.index + " could not meet; the left one became a side room");
                    continue;
                }
                J.variant = null;   // the rejoin's size is set by its neighbours
                rooms.Add(J);
                foot.Add((J.Rect, J));
                float w1 = Mathf.Min(4f, ox1 - ox0), w2 = Mathf.Min(4f, oy1 - oy0), s1 = rf(ox0, ox1 - w1), s2 = rf(oy0, oy1 - w2);
                int k1 = st.conns.Count;
                Bx.open.Add(new Opening { edge = Edge.Y0, a0 = s1, a1 = s1 + w1, conn = k1 });
                J.open.Add(new Opening { edge = Edge.Y1, a0 = s1, a1 = s1 + w1, conn = k1 });
                st.conns.Add(new StretchConn { k = k1, axis = 'y', from = Bx.index, to = J.index, s = s1, open = w1, g = g1, zFrom = Bx.ZExit, zTo = J.z, kind = KindFor(J.z - Bx.ZExit), stair = new GRect(s1, Bx.y0 - g1, s1 + w1, Bx.y0) });
                int k2 = st.conns.Count;
                By.open.Add(new Opening { edge = Edge.X0, a0 = s2, a1 = s2 + w2, conn = k2 });
                J.open.Add(new Opening { edge = Edge.X1, a0 = s2, a1 = s2 + w2, conn = k2 });
                st.conns.Add(new StretchConn { k = k2, axis = 'x', from = By.index, to = J.index, s = s2, open = w2, g = g2, zFrom = By.ZExit, zTo = J.z, kind = KindFor(J.z - By.ZExit), stair = new GRect(By.x0 - g2, s2, By.x0, s2 + w2) });
                foot.Add((st.conns[k1].stair, null));
                foot.Add((st.conns[k2].stair, null));
                J.entryPt = new Vector2((J.x0 + J.x1) / 2f, J.y1 - 1f);
                J.entryEdge = Edge.Y1;
                J.rejoin = true;
                P = J; i += 3;
            } else {
                StretchRoom R = PlaceAfter(P, i < plan.Count ? plan[i].type : ChooseType('\0', null), 1f);
                if (R == null) { st.notes.Add("ran out of room after " + P.index); break; }
                P = R; i++;
            }
        }
        string endT = EndType();
        if (endT != null)
            PlaceAfter(P, endT, 1f);
    }

    void RunSpine(StretchRoom first) {
        // landings climb along one axis; terraces hang off the other back edge of each landing
        StretchRoom P = first;
        char ax = r.Next() < .5f ? 'x' : 'y';
        var used = new Dictionary<string, int>();
        for (int k = 0, tries = 0; k < opts.rooms && tries < opts.rooms * 3; tries++) {
            if (k > 0 && r.Next() < .35f) {
                List<string> segTs = new List<string> { "stairhall", "ledge" }.FindAll(t => !Off(t));
                if (segTs.Count > 0) {
                    StretchRoom Sg = NewRoom(pick(segTs), P.ZExit + rf(1f, 2f), 1f);
                    Sg.axis = ax; Sg.spine = true;
                    StretchConn cs = Attach(P, Sg, ax, Sg.z - P.ZExit, new AttachOpts { crossMin = ax == 'x' ? P.y0 : P.x0 });
                    if (cs != null) { Push(Sg, cs); P = Sg; k++; continue; }
                }
            }
            StretchRoom Lg = NewRoom("landing", P.ZExit + rf(3f, 4.2f), 1f);
            Lg.L = 6f; Lg.W = 6.5f; Lg.axis = ax; Lg.variant = null;
            StretchConn c = Attach(P, Lg, ax, Lg.z - P.ZExit, new AttachOpts { crossMin = ax == 'x' ? P.y0 : P.x0 }) ?? Attach(P, Lg, ax, Lg.z - P.ZExit, null);
            if (c == null) { ax = ax == 'x' ? 'y' : 'x'; continue; }
            Push(Lg, c);
            k++;
            // side terrace through the other back edge, at the landing's height or a few steps up
            char side = ax == 'x' ? 'y' : 'x';
            bool optional = r.Next() < .3f;
            string type = optional ? (SpecialPick(used) ?? "reward") : ChooseType(r.Next() < .5f ? 'O' : 'M', null);
            if (Def(type).straight) type = "court";
            StretchRoom S = NewRoom(type, Lg.z + rf(1f, 1.8f), 1f);
            S.axis = side; S.optional = optional;
            if (optional) used[type] = 1;
            StretchConn c2 = Attach(Lg, S, side, S.z - Lg.z, null);
            if (c2 != null) { Push(S, c2); S.side = true; Lg.gateBy = S.index; }
            P = Lg;
            if (r.Next() < .25f) ax = side;
        }
        string endT = EndType();
        if (endT != null) {
            StretchRoom R = NewRoom(endT, P.ZExit + 3.5f, 1f);
            R.axis = ax;
            StretchConn c = Attach(P, R, ax, 3.5f, null);
            if (c != null) Push(R, c);
        }
    }

    // Indoor side rooms: a door off a free stretch of a room's back edge into a building, optional and level
    void AddSideRooms() {
        if (opts.indoorAs == "path")
            return;
        float p = Mathf.Min(.6f, opts.indoor * 1.4f);
        List<string> inT = EnabledTypes('\0').FindAll(k => Def(k).indoor && k != "concourse" && !Def(k).straight);
        if (inT.Count == 0)
            return;
        var skip = new HashSet<string> { "rooftops", "buskers", "bandshell", "melody", "safe", "overlook", "bridge" };
        foreach (StretchRoom R in rooms.ToArray()) {
            RoomTypeDef T = Def(R.type);
            if (R.type == "landing" || R.side || T.indoor || T.end || T.straight || R.floor != null || skip.Contains(R.type) || r.Next() > p)
                continue;
            string type = pick(inT);
            foreach (char ax in r.Next() < .5f ? new[] { 'x', 'y' } : new[] { 'y', 'x' }) {
                StretchRoom S = NewRoom(type, R.z, .9f);
                S.axis = ax;
                StretchConn c = Attach(R, S, ax, 0f, new AttachOpts { kind = "door" });
                if (c != null) {
                    Push(S, c);
                    S.side = true; S.optional = true; S.sideOf = R.index;
                    break;
                }
            }
        }
    }

    // Tiles the mock refers to that the kit doesn't have
    static string Alias(string tile) => tile == "glassWall" ? "plasterWarm" : tile == "ac" ? "plaster" : tile;

    void BuildAll() {
        PlanCity();
        foreach (StretchRoom R in rooms) {
            StretchRoom Q = R;
            R.wallCap = e => CapFor(Q, e);
            if (R.variant != null) {
                BuildVariantRoom(R);
                continue;
            }
            if (R.type == "plaza" || R.type == "court" || R.type == "terrace" || R.type == "market" || R.type == "grand")
                PickNotch(R);
            if (r.Next() < .45f)
                R.wallFace = pick(A.facades);
            if (R.type == "landing") {
                Terrain(R, A.trim);
                Parapets(R, .55f);
                Lamp(R, R.x1 - .8f, R.y1 - .8f, R.z, R.lampsLit);
                continue;
            }
            BuildRoom(R);
            if (opts.tutorial)
                TutorialDress(R);
        }
        foreach (StretchConn c in st.conns)
            BuildConn(c);
        foreach (StretchRoom R in rooms) {
            if (opts.tutorial)
                TutorialSpawns(R);
            else if (R.type != "landing")
                Spawns(R);
        }
        BuildCity();
        foreach (GenBox b in st.boxes) {
            b.top = Alias(b.top);
            b.sx = Alias(b.sx);
            b.sy = Alias(b.sy);
        }
    }
}
