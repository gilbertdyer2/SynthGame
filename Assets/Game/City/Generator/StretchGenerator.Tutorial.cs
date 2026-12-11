using System;
using System.Collections.Generic;
using UnityEngine;

// The tutorial's stretch: a fixed chain of rooms instead of a planned climb. A meadow outside the
// city, a covered arcade through the outer wall, the checkpoint bridge, the first enemy's courtyard,
// the instrument workshop (the first effect), market lanes, a rehearsal room (the second effect),
// the last plaza and the camp. The ordinary room types are built as in any stretch and then dressed
// for their lesson (bells to ring, the checkpoint's pipes, where the music box hides); the four
// rooms the climb doesn't have (meadow, workshop, rehearsal, camp) are built here. Interactive
// things are only placed as data (GenProp, GenDoor): the game makes them (TutorialWorld).
public partial class StretchGenerator
{
    struct TutStep
    {
        public string type;
        public char axis;
        public float dz;
        // Entered through a doorway into a building (an indoor room)
        public bool indoors;
        // A stone door closes the way in until the music box opens it
        public bool stoneDoor;
        public float at, across;
    }

    // Between the lessons there are stretches with nothing to do but walk: a landing, a climbing
    // street, an alley, a long terrace. A stone door always closes the way out of a lesson's room,
    // so it is the in-between step after it that carries the door.
    static readonly TutStep[] TutorialSteps = {
        new TutStep { type = "arcade", axis = 'x', dz = 0f, indoors = true, stoneDoor = true, at = .42f, across = .5f },
        new TutStep { type = "landing", axis = 'x', dz = 0f, at = .5f, across = .5f },
        new TutStep { type = "bridge", axis = 'x', dz = 0f, at = .5f, across = .5f },
        new TutStep { type = "street", axis = 'x', dz = 1.5f, stoneDoor = true, at = .5f, across = .5f },
        new TutStep { type = "court", axis = 'x', dz = 1.5f, at = .5f, across = .55f },
        new TutStep { type = "workshop", axis = 'y', dz = 0f, indoors = true, stoneDoor = true, at = .35f, across = .5f },
        new TutStep { type = "alley", axis = 'y', dz = 1.6f, stoneDoor = true, at = .5f, across = .5f },
        new TutStep { type = "market", axis = 'y', dz = 1.7f, at = .5f, across = .5f },
        new TutStep { type = "rehearsal", axis = 'x', dz = 0f, indoors = true, at = .45f, across = .5f },
        new TutStep { type = "terrace", axis = 'x', dz = 1.8f, stoneDoor = true, at = .5f, across = .5f },
        new TutStep { type = "plaza", axis = 'x', dz = 1.8f, at = .5f, across = .5f },
        new TutStep { type = "overlook", axis = 'y', dz = .8f, stoneDoor = true, at = .5f, across = .5f },
        new TutStep { type = "camp", axis = 'y', dz = .7f, at = .55f, across = .45f },
    };


    // Chorus as the tutorial hands it out: three voices, wide enough that a fan from a few metres
    // away covers three things standing this far apart
    public const float TrioSpacing = 1.9f;
    // Bells hang low, so a note passing at chest height reads as striking them
    public const float BellHang = 1.55f;

    void RunTutorial() {
        sizeK = 1f;
        StretchRoom meadow = Make("meadow", 0f, 1f, 'x');
        meadow.SetRect(new GRect(0f, 0f, meadow.L, meadow.W));
        meadow.entryEdge = Edge.X1;
        meadow.wild = true;
        meadow.cliffs = new List<Edge> { Edge.Y0 };
        meadow.variant = null;
        foot.Add((meadow.Rect, meadow));
        st.chain.Add(meadow.index);

        StretchRoom P = meadow;
        foreach (TutStep step in TutorialSteps) {
            StretchRoom R = null;
            for (int t = 0; t < 12 && R == null; t++) {
                StretchRoom B = NewRoom(step.type, P.ZExit + step.dz, 1f);
                B.axis = step.axis;
                B.variant = null;
                var o = new AttachOpts { at = step.at, across = step.across };
                if (step.indoors) o.kind = "door";
                StretchConn c = Attach(P, B, step.axis, step.dz, o);
                if (c == null)
                    continue;
                Push(B, c);
                R = B;
                if (step.stoneDoor) {
                    Opening way = P.open.Find(q => q.conn == c.k);
                    st.doors.Add(new GenDoor { room = P.index, edge = way.edge, a0 = way.a0, a1 = way.a1, z = P.ZExit, conn = c.k });
                }
            }
            if (R == null) {
                st.notes.Add("the tutorial stopped at " + P.type + ": no space for " + step.type);
                break;
            }
            st.chain.Add(R.index);
            P = R;
        }
        if (P.type == "camp") {
            P.wild = true;
            P.cliffs = new List<Edge> { Edge.X0, Edge.Y0 };
        }
        BuildAll();
    }

    // ---------------------------------------------------------------- a room's own frame

    // A room measured the way you walk it: u metres in from the edge you enter by, v across
    static Vector2 In(StretchRoom R, float u, float v) => R.axis == 'x' ? new Vector2(R.x1 - u, R.y0 + v) : new Vector2(R.x0 + v, R.y1 - u);
    static float Along(StretchRoom R) => R.axis == 'x' ? R.x1 - R.x0 : R.y1 - R.y0;
    static float Across(StretchRoom R) => R.axis == 'x' ? R.y1 - R.y0 : R.x1 - R.x0;

    static GRect InRect(StretchRoom R, float u0, float v0, float u1, float v1) {
        Vector2 a = In(R, u0, v0), b = In(R, u1, v1);
        return new GRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    // The way a room is walked (generator space): from its entry toward its far end
    static Vector2 Forward(StretchRoom R) => R.axis == 'x' ? new Vector2(-1f, 0f) : new Vector2(0f, -1f);

    // Where the doorway you enter by sits across the room
    static float EntryAcross(StretchRoom R) {
        Opening o = R.open.Find(q => q.edge == R.entryEdge);
        if (o == null) return Across(R) / 2f;
        return (o.a0 + o.a1) / 2f - (R.axis == 'x' ? R.y0 : R.x0);
    }

    Opening ExitOf(StretchRoom R) {
        foreach (Opening o in R.open) {
            if (o.conn >= 0 && o.conn < st.conns.Count && st.conns[o.conn].from == R.index)
                return o;
        }
        return null;
    }

    GenProp PropAt(string kind, StretchRoom R, Vector2 at, float z, string tag = "", int n = 0) {
        var p = new GenProp { kind = kind, x = at.x, y = at.y, z = z, room = R.index, tag = tag, n = n };
        st.props.Add(p);
        return p;
    }

    void Mark(StretchRoom R, string tag, Vector2 at) => PropAt("mark", R, at, ZAt(R, at.x, at.y), tag);

    // A free spot near `want` (spiralling out), for something `clear` metres across
    Vector2 FreeNear(StretchRoom R, Vector2 want, float clear) {
        for (float rad = 0f; rad < 6f; rad += .5f) {
            int n = rad <= 0f ? 1 : Mathf.CeilToInt(rad * 8f);
            for (int k = 0; k < n; k++) {
                float a = k / (float)n * Mathf.PI * 2f, x = want.x + Mathf.Cos(a) * rad, y = want.y + Mathf.Sin(a) * rad;
                if (Free(R, x, y, clear) && !InLow(R, x, y, clear) && WalkMap.WalkZ(R, x, y) != null)
                    return new Vector2(x, y);
            }
        }
        return want;
    }

    void Block(StretchRoom R, GRect rect, BlockKind kind) => R.obs.Add(new Blocker(rect, kind));

    static GRect Around(Vector2 c, float halfX, float halfY) => new GRect(c.x - halfX, c.y - halfY, c.x + halfX, c.y + halfY);

    // A footprint across the room's travel (wide along v) or along it, as a generator rectangle
    static GRect Footprint(StretchRoom R, Vector2 c, float across, float along) =>
        R.axis == 'x' ? Around(c, along / 2f, across / 2f) : Around(c, across / 2f, along / 2f);

    // ---------------------------------------------------------------- dressing the ordinary rooms

    void TutorialDress(StretchRoom R) {
        if (!st.chain.Contains(R.index))
            return;
        float L = Along(R), W = Across(R), z = R.z;
        switch (R.type) {
            case "arcade": {
                // the arcade runs through the old outer wall: its street side is ivy and stone, not shopfronts
                foreach (GenBox b in st.boxes) {
                    if (b.vis != R.index || b.visOpen || b.z1 - b.z0 < 2f) continue;
                    if (StretchMesher.Families.ContainsKey(b.sx ?? "")) b.sx = "retain";
                    if (StretchMesher.Families.ContainsKey(b.sy ?? "")) b.sy = "retain";
                    b.shops = false; b.wins = 0f; b.vines = .8f;
                }
                // bells hang along the wall you walk beside: something to play a note at
                float side = 1.05f;
                int n = 0;
                for (float u = 3.6f; u < L - 3f; u += 3.4f) {
                    Vector2 at = In(R, u, side);
                    if (NearOpen(R, at.x, at.y, 1.6f)) continue;
                    PropAt("bell", R, at, z + BellHang, "arcade", n++);
                    // each on a little gallows against the wall
                    Vector2 post = In(R, u, side - .38f);
                    Box(new GenBox { z0 = z, z1 = z + BellHang + .22f, top = "boards", sx = "boards", sy = "boards", grime = false, noShadow = true }.At(Around(post, .07f, .07f)));
                    Box(new GenBox { x0 = Mathf.Min(post.x, at.x) - .06f, y0 = Mathf.Min(post.y, at.y) - .06f, x1 = Mathf.Max(post.x, at.x) + .06f, y1 = Mathf.Max(post.y, at.y) + .06f, z0 = z + BellHang + .04f, z1 = z + BellHang + .16f, top = "boards", sx = "boards", sy = "boards", grime = false, noShadow = true });
                }
                Mark(R, "wait", In(R, L * .45f, W * .5f));
                break;
            }
            case "bridge": {
                // the checkpoint: a row of sentry pipes near the far end firing back down the deck
                // five across: their shots leave no gap a player fits through, so the way is the dash
                const int pipes = 5;
                float row = L - 3f;
                Vector2 back = -Forward(R);
                for (int k = 0; k < pipes; k++) {
                    float v = Mathf.Lerp(1.15f, W - 1.15f, k / (pipes - 1f));
                    GenProp p = PropAt("pipe", R, In(R, row, v), z, "", k);
                    p.dx = back.x; p.dy = back.y;
                    R.obs.Add(new Blocker(Around(In(R, row, v), .3f, .3f), BlockKind.Reserve));
                }
                GenProp lane = PropAt("lane", R, In(R, .9f, W * .5f), z);
                // a danger sign at the near end, off to the side: shots come down this deck
                Vector2 danger = In(R, 1.1f, W - .45f);
                PropAt("danger", R, danger, z, "DANGER: SHOTS AHEAD");
                R.obs.Add(new Blocker(Around(danger, .25f, .25f), BlockKind.Reserve));
                lane.rect = InRect(R, 2.2f, .4f, row - .2f, W - .4f);
                lane.dx = back.x; lane.dy = back.y;
                Mark(R, "wait", In(R, L - 1.3f, W * .5f + .9f));
                Mark(R, "safe", In(R, L - 1.3f, W * .5f - .7f));
                break;
            }
            case "court":
            case "market":
            case "plaza":
                HideSpot(R);
                break;
        }
    }

    // Where the music box cowers while this room fights: just inside the way in, off to one side,
    // behind a couple of crates
    void HideSpot(StretchRoom R) {
        float W = Across(R), ve = EntryAcross(R);
        Opening o = R.open.Find(q => q.edge == R.entryEdge);
        float half = o != null ? (o.a1 - o.a0) / 2f : 2f;
        foreach (float side in new[] { 1f, -1f }) {
            float v = ve + side * (half + 1.2f);
            if (v < 1.2f || v > W - 1.2f) continue;
            Vector2 spot = In(R, 1.15f, v);
            if (!Free(R, spot.x, spot.y, .45f)) continue;
            R.hide = spot;
            Vector2 c0 = In(R, 2.05f, v - side * .1f), c1 = In(R, 1.85f, v + side * .6f);
            if (Free(R, c0.x, c0.y, .4f)) { Prop(R, "crate", c0.x, c0.y, R.z); Spr("crate", c0.x + .05f, c0.y + .05f, R.z + .22f); }
            if (Free(R, c1.x, c1.y, .4f)) Prop(R, "crate", c1.x, c1.y, R.z);
            return;
        }
        R.hide = In(R, 1.1f, Mathf.Clamp(ve + half + 1f, 1f, W - 1f));
    }

    // ---------------------------------------------------------------- the tutorial's enemies

    void AddSpawn(StretchRoom R, EnemyKind kind, Vector2 at, int wave) =>
        st.spawns.Add(new GenSpawn { kind = kind, x = at.x, y = at.y, z = WalkMap.WalkZ(R, at.x, at.y) ?? R.z, room = R.index, wave = wave });

    void AddPack(StretchRoom R, Vector2 centre, int wave) {
        for (int p = 0; p < 3; p++) {
            float a = p / 3f * Mathf.PI * 2f + .5f;
            Vector2 at = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .75f;
            if (!Free(R, at.x, at.y, .35f) || WalkMap.WalkZ(R, at.x, at.y) == null) at = centre;
            AddSpawn(R, EnemyKind.Grunt, at, wave);
        }
    }

    // One enemy that shows its warning clearly, then a crowd for the first effect, then a big one
    void TutorialSpawns(StretchRoom R) {
        if (!opts.fights || !st.chain.Contains(R.index))
            return;
        float L = Along(R), W = Across(R);
        switch (R.type) {
            case "court":
                AddSpawn(R, EnemyKind.Shooter, FreeNear(R, In(R, L * .62f, W * .5f), .9f), 0);
                break;
            case "market": {
                AddPack(R, FreeNear(R, In(R, L * .5f, W * .5f), 1.2f), 0);
                // the second pack walks in through a gate; this is where it gathers once inside
                Opening exit = ExitOf(R);
                Vector2 inside = exit != null ? EdgeAt(R, exit.edge, (exit.a0 + exit.a1) / 2f, 2.6f) : In(R, L - 3f, W * .5f);
                AddPack(R, FreeNear(R, inside, 1.2f), 1);
                break;
            }
            case "plaza":
                AddSpawn(R, EnemyKind.Stomper, FreeNear(R, In(R, L * .56f, W * .5f), 1.5f), 0);
                break;
        }
    }

    // ---------------------------------------------------------------- open country round the wild rooms

    // A city cell whose nearest room is open country: nothing at all past the room's cliff edges
    // (the sky and the far city show there), meadow falling gently away everywhere else
    void WildCell(StretchRoom R, GRect cell, float distance) {
        var holes = new List<GRect>();
        foreach (var f in cityFoots) {
            if (f.rect.Overlaps(cell, 0f)) holes.Add(f.rect);
        }
        float cx = cell.Cx, cy = cell.Cy;
        int hx = Mathf.RoundToInt(cell.x0), hy = Mathf.RoundToInt(cell.y0);
        foreach (GRect p in Subtract(cell, holes)) {
            bool beyond = false;
            // (past a corner where two cliffs meet there is nothing either: it would stand in the view)
            bool corner = R.cliffs.Contains(Edge.X0) && R.cliffs.Contains(Edge.Y0);
            foreach (Edge e in R.cliffs) {
                if (e == Edge.Y0 && p.y1 <= R.y0 + .01f && (corner || p.x1 > R.x0 - 3f)) beyond = true;
                if (e == Edge.X0 && p.x1 <= R.x0 + .01f && (corner || p.y1 > R.y0 - 3f)) beyond = true;
            }
            if (beyond) continue;
            float t = Mathf.Round((R.z - .4f - distance * .16f - CityKit.Hash(hx, hy, 5) * .5f) * 2f) / 2f;
            cityBoxes.Add(new GenBox { z0 = Bot, z1 = t, top = CityKit.Hash(hx, hy, 9) < .8f ? "lawn" : "mossTop", sx = "retain", sy = "retain", grime = false, vines = .7f, wins = 0f }.At(p));
            if (p.Width < 2.4f || p.Depth < 2.4f) continue;
            float roll = CityKit.Hash(hx, hy, 13);
            if (roll < .55f) citySprites.Add(new GenSprite { k = "tree", x = p.Cx + (CityKit.Hash(hx, hy, 14) - .5f) * 1.6f, y = p.Cy + (CityKit.Hash(hx, hy, 15) - .5f) * 1.6f, z = t, w = 46 + (int)(CityKit.Hash(hx, hy, 16) * 18f), h = 54 + (int)(CityKit.Hash(hx, hy, 17) * 16f), style = roll < .12f ? "blossom" : "leaf", seed = hx * 7 + hy });
            else if (roll < .8f) citySprites.Add(new GenSprite { k = "bush", x = cx, y = cy, z = t, w = 16, h = 7, style = roll < .68f ? "leaf" : "flowers", seed = hx + hy * 3 });
        }
    }

    // ---------------------------------------------------------------- meadow

    // The stepped line of a cliff along one edge: how far in from that edge the ground starts at `a`
    static float CliffLine(float a, int seed) => Mathf.Round((1.1f + Mathf.Sin(a * .45f + seed) * 1f + CityKit.Hash(Mathf.FloorToInt(a / 2f), seed, 5) * .8f) * 2f) / 2f;

    void Road(StretchRoom R, Vector2 a, Vector2 b, float w = 1.9f) =>
        Box(new GenBox { x0 = Mathf.Min(a.x, b.x) - w / 2f, y0 = Mathf.Min(a.y, b.y) - w / 2f, x1 = Mathf.Max(a.x, b.x) + w / 2f, y1 = Mathf.Max(a.y, b.y) + w / 2f, z0 = R.z - .02f, z1 = R.z + .006f, top = "gravel", noShadow = true, grime = false, seed = 12 });

    void Flowers(StretchRoom R, float x, float y, float w, float d) =>
        Box(new GenBox { x0 = x, y0 = y, x1 = x + w, y1 = y + d, z0 = R.z - .02f, z1 = R.z + .012f, top = "flowerbed", noShadow = true, grime = false, seed = Mathf.RoundToInt(x * 3f + y) });

    // A low hedge along the front edges: the meadow goes on, the room does not
    void Hedges(StretchRoom R) {
        foreach (Edge e in new[] { Edge.X1, Edge.Y1 }) {
            foreach (var (a, b) in FreeSegs(R, e, .4f)) {
                for (float p = a; p < b - .2f; p += 4f) {
                    float q = Mathf.Min(b, p + 4f - (CityKit.Hash(Mathf.RoundToInt(p), (int)e, 3) < .3f ? 1f : 0f));
                    GRect h = e == Edge.X1 ? new GRect(R.x1 - .6f, p, R.x1, q) : new GRect(p, R.y1 - .6f, q, R.y1);
                    Box(new GenBox { z0 = R.z - .1f, z1 = R.z + .7f, top = "hedge", sx = "hedge", sy = "hedge", grime = false, seed = Mathf.RoundToInt(p) }.At(h));
                }
                Block(R, e == Edge.X1 ? new GRect(R.x1 - .6f, a, R.x1, b) : new GRect(a, R.y1 - .6f, b, R.y1), BlockKind.Low);
            }
        }
    }

    // A broken length of old wall: as tall as it may be without hiding a room behind it
    void OldWall(StretchRoom R, Edge e, float a, float b, string tex, float tall, int seed) {
        for (float p = a; p < b - .1f; p += 2f) {
            float q = Mathf.Min(b, p + 2f);
            float cap = CapFor(R, e, p, q), h = cap < 1.6f ? .9f : Mathf.Min(tall + (CityKit.Hash(Mathf.RoundToInt(p), seed, 7) - .5f) * .8f, cap);
            GRect w = e == Edge.X0 ? new GRect(R.x0, p, R.x0 + .7f, q) : new GRect(p, R.y0, q, R.y0 + .7f);
            Box(new GenBox { z0 = R.z - .1f, z1 = R.z + h, top = "mossTop", sx = tex, sy = tex, vines = .8f, wins = 0f, seed = seed + Mathf.RoundToInt(p) }.At(w));
            Block(R, w, h > 1.3f ? BlockKind.Tall : BlockKind.Low);
        }
    }

    // A room's lawn up to a ragged cliff along its y0 side: one big sheet (so no seams cross the
    // grass) and a fringe of strips, merged where the cliff line runs straight
    void Lawn(StretchRoom R, float fromX, Func<float, float> edge, int seed) {
        const float fringe = 3.5f;
        GenBox Sheet(float x0, float y0, float x1, float y1, int s) =>
            Box(new GenBox { x0 = x0, y0 = y0, x1 = x1, y1 = y1, z0 = Bot, z1 = R.z, top = "lawn", sx = "retain", sy = "retain", vines = .75f, wins = 0f, grime = false, seed = s, room = R.index });
        Sheet(fromX, R.y0 + fringe, R.x1, R.y1, seed);
        float start = R.x0, last = edge(R.x0);
        for (float x = R.x0 + 2f; x < R.x1 + 1.99f; x += 2f) {
            float e = x < R.x1 - .01f ? edge(x) : float.NaN;
            if (e == last) continue;
            Sheet(Mathf.Max(start, fromX), last, Mathf.Min(R.x1, x), R.y0 + fringe, seed + Mathf.RoundToInt(start));
            start = x;
            last = e;
        }
    }

    void Meadow(StretchRoom R) {
        float z = R.z;
        // lawn out to the cliff on the y0 side: one sheet, and a ragged fringe of two-metre strips at the edge
        float Edge0(float x) => R.y0 + CliffLine(x - R.x0, 3);
        Lawn(R, R.x0, Edge0, 40);
        // the overlook: a stone terrace at the cliff with a broken balustrade, a bench and a telescope
        float ox = R.x0 + R.L * .56f;
        var terrace = new GRect(ox - 3.2f, R.y0 + .8f, ox + 3.4f, R.y0 + 6.4f);
        Box(new GenBox { z0 = Bot, z1 = z + .15f, top = "stoneTop", sx = "retain", sy = "retain", vines = .5f, grime = false, seed = 5 }.At(terrace));
        foreach (var (a, b) in new[] { (terrace.x0, terrace.x0 + 1.7f), (terrace.x0 + 2.5f, terrace.x0 + 3.9f), (terrace.x0 + 4.9f, terrace.x1) }) {
            var rail = new GRect(a, terrace.y0, b, terrace.y0 + .35f);
            Box(new GenBox { z0 = z + .15f, z1 = z + .75f, top = "stoneTop", sx = "plaster", sy = "plaster", grime = false }.At(rail));
            Block(R, rail, BlockKind.Low);
        }
        Prop(R, "telescope", terrace.x1 - .9f, terrace.y0 + 1.1f, z + .15f);
        Spr("bench", terrace.x0 + 1.4f, terrace.y1 - .7f, z + .15f);
        Block(R, new GRect(terrace.x0 + .7f, terrace.y1 - 1f, terrace.x0 + 2.1f, terrace.y1 - .4f), BlockKind.Low);
        R.noFloor = (x, y) => !terrace.Contains(x, y) && y < Edge0(Mathf.Floor((x - R.x0) / 2f) * 2f + R.x0) + .25f;
        R.floor = (x, y) => terrace.Contains(x, y) ? z + .15f : z;
        R.view = Edge.Y0;

        // the old outer wall along the x0 side, the doorway through it left clear
        foreach (var (a, b) in FreeSegs(R, Edge.X0, .5f))
            OldWall(R, Edge.X0, Mathf.Max(a, Edge0(R.x0) + .2f), b, "retain", 3.6f, 61);
        Hedges(R);

        // the old road: in from the front of the meadow, round to the door, a spur to the overlook
        Opening door = ExitOf(R);
        float dy = door != null ? (door.a0 + door.a1) / 2f : R.y0 + R.W * .45f;
        float rx = R.x1 - 6f, ry = Mathf.Min(R.y1 - 4f, dy + 6.4f), mx = ox - .6f;
        Road(R, new Vector2(rx, R.y1 - .7f), new Vector2(rx, ry));
        Road(R, new Vector2(rx, ry), new Vector2(mx, ry));
        Road(R, new Vector2(mx, ry), new Vector2(mx, dy));
        Road(R, new Vector2(mx, dy), new Vector2(R.x0 + .7f, dy));
        Road(R, new Vector2(mx, dy), new Vector2(mx, terrace.y1), 1.5f);
        var start = new Vector2(rx, R.y1 - 2.2f);
        R.entryPt = start;
        st.startOverride = start;
        Mark(R, "start", start);
        Mark(R, "box", new Vector2(terrace.x0 + 3.9f, terrace.y0 + 2.9f));
        Mark(R, "overlook", new Vector2(terrace.x0 + 3f, terrace.y0 + 4f));
        Mark(R, "door", new Vector2(R.x0 + 1.6f, dy));
        // a sign by the door: where the city begins
        var sign = new Vector2(R.x0 + 2.5f, dy - 1.6f);
        Prop(R, "sign", sign.x, sign.y, z);
        PropAt("sign", R, sign, z, "OUTER CITY LIMITS");

        // flowers, trees and what was dropped on the way out
        bool OnRoad(float x, float y) => (Mathf.Abs(x - rx) < 1.6f && y > ry - 1.6f) || (Mathf.Abs(y - ry) < 1.6f && x > mx - 1.6f && x < rx + 1.6f)
            || (Mathf.Abs(x - mx) < 1.6f && y < ry + 1.6f) || (Mathf.Abs(y - dy) < 1.6f && x < mx + 1.6f);
        for (int k = 0; k < 9; k++) {
            float w = rf(2.6f, 4.6f), d = rf(2.4f, 4.2f), x = rf(R.x0 + 1.4f, R.x1 - w - 1.2f), y = rf(R.y0 + 3f, R.y1 - d - 1.2f);
            if (OnRoad(x + w / 2f, y + d / 2f) || OnRoad(x, y) || OnRoad(x + w, y + d) || terrace.Overlaps(new GRect(x, y, x + w, y + d), .4f)) continue;
            Flowers(R, x, y, w, d);
        }
        int trees = 0;
        for (int k = 0; k < 40 && trees < 7; k++) {
            float x = rf(R.x0 + 2f, R.x1 - 2f), y = rf(R.y0 + 4f, R.y1 - 2f);
            if (OnRoad(x, y) || terrace.Contains(x, y, 2f) || !Free(R, x, y, 1.6f)) continue;
            // nothing tall on the camera's side of the overlook or the door: they have to be seen
            if (x + y > terrace.x1 + terrace.y1 - 4f && x - y > terrace.x0 - terrace.y1 - 2f && x - y < terrace.x1 - terrace.y0 + 2f && x + y < terrace.x1 + terrace.y1 + 9f) continue;
            Tree(x, y, z, ri(46, 60), ri(54, 68), r.Next() < .3f ? "blossom" : "leaf");
            Block(R, Around(new Vector2(x, y), .3f, .3f), BlockKind.Low);
            R.obs.Add(new Blocker(Around(new Vector2(x, y), 1.6f, 1.6f), BlockKind.Reserve));
            trees++;
        }
        for (int k = 0; k < 10; k++) {
            float x = rf(R.x0 + 1.2f, R.x1 - 1.2f), y = rf(R.y0 + 3f, R.y1 - 1.2f);
            if (OnRoad(x, y) || !Free(R, x, y, .8f) || terrace.Contains(x, y, .6f)) continue;
            Bush(x, y, z, ri(12, 18), ri(5, 8), pick(new[] { "flowers", "fern", "leaf" }));
        }
        Spr("caseOpen", rx - 1.4f, ry + 2.2f, z);
        Prop(R, "crate", mx + 1.3f, ry + 1.4f, z);
        Spr("standDown", mx - 1.5f, dy + 1.3f, z);
        Spr("bike", R.x0 + 1.5f, dy + 2f, z);
        foreach (var (x, y) in new[] { (rx + .5f, ry + 3.5f), (rx - 2.6f, ry + .4f), (mx + .4f, dy + 3f), (R.x0 + 5.4f, dy + .5f), (mx + .3f, dy - 1.6f) }) {
            GenSprite s = Spr(r.Next() < .5f ? "sheet" : "sheet2", x, y, z);
            s.dz = -.2f;
        }
        R.feature = "the old road, an overlook, the outer wall and its stone door";
    }

    // ---------------------------------------------------------------- camp

    void Camp(StretchRoom R) {
        float z = R.z;
        float EdgeY(float x) => R.y0 + CliffLine(x - R.x0, 1);
        float EdgeX(float y) => R.x0 + CliffLine(y - R.y0, 4);
        Lawn(R, R.x0 + .5f, EdgeY, 20);
        R.noFloor = (x, y) => y < EdgeY(Mathf.Floor((x - R.x0) / 2f) * 2f + R.x0) + .25f || x < R.x0 + .75f || (x - R.x0) + (y - R.y0) < 3.4f;
        R.view = Edge.Y0;
        Hedges(R);

        // the way in from the plaza, then round the fire to the cliff
        Opening entry = R.open.Find(q => q.edge == R.entryEdge);
        Vector2 gate = entry != null ? EdgeAt(R, entry.edge, (entry.a0 + entry.a1) / 2f, .6f) : In(R, .6f, Across(R) / 2f);
        var fire = new Vector2(R.x0 + R.W * .55f, R.y0 + R.L * .5f);
        var lookout = new Vector2(R.x0 + 4.4f, R.y0 + 4.6f);
        Road(R, gate, new Vector2(gate.x, fire.y + 3.4f));
        Road(R, new Vector2(gate.x, fire.y + 3.4f), new Vector2(fire.x - 4.4f, fire.y + 3.4f));
        Road(R, new Vector2(fire.x - 4.4f, fire.y + 3.4f), new Vector2(fire.x - 4.4f, lookout.y + .4f), 1.6f);
        Road(R, new Vector2(fire.x - 4.4f, lookout.y + .4f), new Vector2(lookout.x, lookout.y + .4f), 1.6f);
        Box(new GenBox { x0 = fire.x - 3.2f, y0 = fire.y - 3f, x1 = fire.x + 3.2f, y1 = fire.y + 3f, z0 = z - .02f, z1 = z + .010f, top = "worn", noShadow = true, grime = false, seed = 3 });

        // ruins: broken walls, a row of columns at the cliff, a dry pool
        void Ruin(float x0, float y0, float x1, float y1, float[] hs, string tex, int seed) {
            bool along = x1 - x0 > y1 - y0;
            for (int k = 0; k < hs.Length; k++) {
                if (hs[k] <= 0f) continue;
                float a = k / (float)hs.Length, b = (k + 1) / (float)hs.Length;
                GRect q = along ? new GRect(Mathf.Lerp(x0, x1, a), y0, Mathf.Lerp(x0, x1, b), y1) : new GRect(x0, Mathf.Lerp(y0, y1, a), x1, Mathf.Lerp(y0, y1, b));
                Box(new GenBox { z0 = z - .1f, z1 = z + hs[k], top = "mossTop", sx = tex, sy = tex, vines = .7f, wins = 0f, seed = seed + k }.At(q));
                Block(R, q, hs[k] > 1.3f ? BlockKind.Tall : BlockKind.Low);
            }
        }
        Ruin(fire.x - 5.6f, fire.y - 5.6f, fire.x + 2f, fire.y - 5.1f, new[] { 1f, 2.2f, 2.9f, 0f, 0f, 1.2f, 2.6f, 1.5f }, "brick", 100);
        Ruin(fire.x + 6.6f, fire.y - 3.4f, fire.x + 7.1f, fire.y + 4.4f, new[] { 1.2f, 2.4f, 2.8f, 1.4f, 0f, .9f }, "plaster", 140);
        Ruin(R.x0 + 3.6f, fire.y + 5.4f, R.x0 + 8.4f, fire.y + 5.9f, new[] { 1.5f, .8f, 0f, 1.1f, 2f }, "plaster", 160);
        foreach (var (cx, cy, h) in new[] { (lookout.x - .9f, lookout.y + 2.6f, 3.2f), (lookout.x + 2.6f, lookout.y - 1.1f, 2.6f), (lookout.x + 6.2f, lookout.y - 1.9f, 1.3f), (lookout.x - 1.8f, lookout.y + 6.4f, 3.4f) }) {
            var c = Around(new Vector2(cx, cy), .3f, .3f);
            Box(new GenBox { z0 = z, z1 = z + h, top = "stoneTop", sx = "column", sy = "column", grime = false, seed = Mathf.RoundToInt(cx) }.At(c));
            Box(new GenBox { z0 = z, z1 = z + .18f, top = "stoneTop", sx = "plaster", sy = "plaster", grime = false }.At(Around(new Vector2(cx, cy), .42f, .42f)));
            Block(R, c, BlockKind.Tall);
        }
        // a doorway left standing in the ruins, a stone door in it: the way back into the city
        float gx0 = fire.x + 2.5f, gx1 = fire.x + 4.3f, gy0 = fire.y - 5.75f, gy1 = fire.y - 5.2f;
        foreach (var (a, b) in new[] { (gx0 - .45f, gx0), (gx1, gx1 + .45f) })
            Box(new GenBox { x0 = a, y0 = gy0, x1 = b, y1 = gy1, z0 = z - .1f, z1 = z + 2.75f, top = "mossTop", sx = "brick", sy = "brick", vines = .6f, wins = 0f, seed = 91 });
        Box(new GenBox { x0 = gx0 - .45f, y0 = gy0, x1 = gx1 + .45f, y1 = gy1, z0 = z + 2.3f, z1 = z + 2.9f, top = "mossTop", sx = "brick", sy = "brick", vines = .7f, wins = 0f, seed = 92 });
        Box(new GenBox { x0 = gx0, y0 = gy0 + .12f, x1 = gx1, y1 = gy1 - .06f, z0 = z, z1 = z + 2.3f, top = "stoneTop", sx = "retain", sy = "staveStone", grime = false, wins = 0f, seed = 93 });
        Block(R, new GRect(gx0 - .45f, gy0, gx1 + .45f, gy1), BlockKind.Tall);
        R.obs.Add(new Blocker(new GRect(gx0 - .6f, gy1, gx1 + .6f, gy1 + 2.2f), BlockKind.Reserve));
        Road(R, new Vector2((gx0 + gx1) / 2f, gy1 + .5f), new Vector2((gx0 + gx1) / 2f, fire.y - 3f), 1.5f);
        PropAt("cityDoor", R, new Vector2((gx0 + gx1) / 2f, gy1 + .9f), z);

        var pool = new GRect(R.x1 - 7f, R.y0 + 4.6f, R.x1 - 3f, R.y0 + 8f);
        Box(new GenBox { z0 = z - .1f, z1 = z + .3f, top = "stoneTop", sx = "plaster", sy = "plaster", grime = false }.At(pool));
        Box(new GenBox { x0 = pool.x0 + .4f, y0 = pool.y0 + .4f, x1 = pool.x1 - .4f, y1 = pool.y1 - .4f, z0 = z - .6f, z1 = z + .14f, top = "pool", grime = false, pool = true });
        Block(R, pool, BlockKind.Low);

        // the camp itself: tents, the fire, the workbench, what its people gathered
        Spr("logs", fire.x, fire.y, z);
        Block(R, Around(fire, .5f, .5f), BlockKind.Low);
        st.lights.Add(new GenLight { x = fire.x, y = fire.y + .1f, z = z + .7f, color = Hex(0xff9a4a), intensity = 2.4f, radius = 4.2f, flicker = true });
        Mark(R, "fire", fire);
        Mark(R, "lookout", lookout);
        Mark(R, "gate", gate);
        foreach (var (k, x, y) in new[] { ("tentA", fire.x - 2.8f, fire.y - 3.9f), ("tentB", fire.x + 5.4f, fire.y - 3f), ("tentC", fire.x + 4.6f, fire.y + 4.9f) }) {
            GenSprite t = Spr(k, x, y, z);
            t.dz = .9f;
            Block(R, Around(new Vector2(x, y), 1f, .8f), BlockKind.Low);
        }
        var bench = new GRect(fire.x - 5.4f, fire.y - 2.4f, fire.x - 4.4f, fire.y + .8f);
        Box(new GenBox { z0 = z, z1 = z + .95f, top = "boards", sx = "modules", sy = "timber", grime = false, seed = 2 }.At(bench));
        Block(R, bench, BlockKind.Low);
        Spr("turntable", bench.Cx, bench.y0 + .6f, z + .95f);
        Prop(R, "sign", bench.x1 + .4f, bench.y1 + .5f, z);
        Mark(R, "workbench", new Vector2(bench.x1 + 1.1f, bench.Cy));
        Prop(R, "couch", fire.x + 2.4f, fire.y - 1.3f, z);
        Prop(R, "drum", fire.x - 2f, fire.y + 1.4f, z);
        Prop(R, "amp", fire.x + 1.9f, fire.y + 2.1f, z);
        Spr("stand", fire.x - .8f, fire.y - 2.3f, z);
        Prop(R, "crate", fire.x + 6.8f, fire.y - 1.5f + 6.8f, z);
        Prop(R, "barrel", fire.x - 4f, fire.y - 2.7f, z);
        Prop(R, "pot", fire.x + 3.6f, fire.y + 3.7f, z);
        Spr("caseOpen", fire.x + 1.4f, fire.y - 2.6f, z);
        Spr("chair", fire.x - 1.4f, fire.y - 1.1f, z);
        Spr("bench", lookout.x - .6f, lookout.y - .8f, z);
        // lanterns on a line strung between poles
        var posts = new[] { new Vector2(fire.x - 4.6f, fire.y - 3.3f), new Vector2(fire.x + 4.6f, fire.y - 3.9f), new Vector2(fire.x + 5.4f, fire.y + 3.3f), new Vector2(fire.x - 3.8f, fire.y + 4.7f) };
        for (int k = 0; k < posts.Length; k++) {
            Vector2 a = posts[k], b = posts[(k + 1) % posts.Length];
            Prop(R, "pole", a.x, a.y, z);
            if (k < posts.Length - 1) Wire(new Vector3(a.x, a.y, z + 2.05f), new Vector3(b.x, b.y, z + 2.05f), .35f);
            GenSprite lantern = Spr("lantern", a.x + .1f, a.y + .1f, z + 1.95f);
            lantern.hang = true; lantern.dz = .5f;
            st.lights.Add(new GenLight { x = a.x, y = a.y + .1f, z = z + 1.7f, color = Warm, intensity = 1.5f, radius = 3f });
        }
        // planting: nothing tall on the camera's side of the lookout
        int trees = 0;
        for (int k = 0; k < 60 && trees < 7; k++) {
            float x = rf(R.x0 + 3f, R.x1 - 2f), y = rf(R.y0 + 3f, R.y1 - 2f);
            if (!Free(R, x, y, 1.8f) || Vector2.Distance(new Vector2(x, y), fire) < 6.5f || Mathf.Abs(x - gate.x) < 2.2f) continue;
            if (x + y < lookout.x + lookout.y + 11f && Mathf.Abs((x - y) - (lookout.x - lookout.y)) < 5f) continue;
            if (R.noFloor(x, y) || R.noFloor(x - 1f, y - 1f)) continue;
            Tree(x, y, z, ri(46, 60), ri(54, 68), pick(new[] { "leaf", "blossom", "leaf", "ginkgo" }));
            Block(R, Around(new Vector2(x, y), .3f, .3f), BlockKind.Low);
            R.obs.Add(new Blocker(Around(new Vector2(x, y), 1.8f, 1.8f), BlockKind.Reserve));
            trees++;
        }
        for (int k = 0; k < 12; k++) {
            float x = rf(R.x0 + 2f, R.x1 - 1.4f), y = rf(R.y0 + 2f, R.y1 - 1.4f);
            if (!Free(R, x, y, .8f) || R.noFloor(x, y) || Vector2.Distance(new Vector2(x, y), fire) < 3.6f) continue;
            Bush(x, y, z, ri(12, 18), ri(5, 8), pick(new[] { "flowers", "fern", "leaf", "flowers" }));
        }
        for (int k = 0; k < 6; k++) {
            float w = rf(2.6f, 4.2f), d = rf(2.4f, 3.6f), x = rf(R.x0 + 2.4f, R.x1 - w - 1.2f), y = rf(R.y0 + 2.4f, R.y1 - d - 1.2f);
            if (Vector2.Distance(new Vector2(x + w / 2f, y + d / 2f), fire) < 6f || R.noFloor(x, y) || Mathf.Abs(x + w / 2f - gate.x) < 3f) continue;
            Flowers(R, x, y, w, d);
        }
        R.feature = "tents round a fire, a workbench, ruins, the city across the valley";
    }

    // ---------------------------------------------------------------- workshop (the first effect)

    // Three of something in a row across the room, TrioSpacing apart: what a three-voice Chorus answers
    void Trio(StretchRoom R, string kind, float u, float vMid, float z, string tag, bool acrossRoom = true) {
        for (int k = -1; k <= 1; k++) {
            Vector2 at = acrossRoom ? In(R, u, vMid + k * TrioSpacing) : In(R, u + k * TrioSpacing, vMid);
            PropAt(kind, R, at, z, tag, k + 1);
        }
    }

    void Workshop(StretchRoom R) {
        float z = R.z, L = Along(R), W = Across(R), ve = EntryAcross(R);
        IndoorShell(R, "boards", "shelvesWall", 3.8f);
        Opening exit = ExitOf(R);
        Vector2 exitAt = exit != null ? EdgeAt(R, exit.edge, (exit.a0 + exit.a1) / 2f, .5f) : In(R, L - .5f, W / 2f);
        bool Clear(Vector2 p, float rad) => Free(R, p.x, p.y, rad) && !NearOpen(R, p.x, p.y, rad + 1.1f);

        // the module on a plinth just inside, on a rug
        Vector2 plinth = In(R, 2.5f, ve);
        Decal(R, plinth.x, plinth.y, 3.6f, 3.6f, "rug");
        PropAt("pickup", R, plinth, z, "chorus");
        R.obs.Add(new Blocker(Around(plinth, 1f, 1f), BlockKind.Reserve));

        // three bookcases in a row across the room: equally spaced, each breaks in ten hits
        float rowU = Mathf.Min(L - 2.6f, 10.2f);
        Trio(R, "bookcase", rowU, ve, z, "books");
        for (int k = -1; k <= 1; k++)
            Block(R, Footprint(R, In(R, rowU, ve + k * TrioSpacing), 1.4f, .5f), BlockKind.Low);
        Mark(R, "trio", In(R, rowU - 4.6f, ve));

        // three bells on a rack along one side wall: a triad, so a split note rings a chord
        float bellV = ve < W / 2f ? W - 1.2f : 1.2f;
        Trio(R, "bell", L * .5f, bellV, z + BellHang, "triad", false);
        for (int k = -1; k <= 1; k += 2) {
            Vector2 post = In(R, L * .5f + k * (TrioSpacing + .8f), bellV);
            Box(new GenBox { z0 = z, z1 = z + BellHang + .2f, top = "boards", sx = "boards", sy = "boards", grime = false, noShadow = true }.At(Around(post, .08f, .08f)));
        }
        Vector2 r0 = In(R, L * .5f - TrioSpacing - .8f, bellV), r1 = In(R, L * .5f + TrioSpacing + .8f, bellV);
        Box(new GenBox { x0 = Mathf.Min(r0.x, r1.x) - .08f, y0 = Mathf.Min(r0.y, r1.y) - .08f, x1 = Mathf.Max(r0.x, r1.x) + .08f, y1 = Mathf.Max(r0.y, r1.y) + .08f, z0 = z + BellHang + .04f, z1 = z + BellHang + .16f, top = "boards", sx = "boards", sy = "boards", grime = false, noShadow = true });
        Block(R, Footprint(R, In(R, L * .5f, bellV), .5f, TrioSpacing * 2f + 2f), BlockKind.Reserve);

        // the workbench along the other side wall, with its stool and lamp
        float benchV = bellV > W / 2f ? .6f : W - 1.5f;
        GRect bench = InRect(R, 2.2f, benchV, 5.6f, benchV + .9f);
        if (!NearOpen(R, bench.Cx, bench.Cy, 2.2f)) {
            Solid(R, new GenBox { z0 = z, z1 = z + .95f, top = "modules", sx = R.axis == 'x' ? "boards" : "modules", sy = R.axis == 'x' ? "modules" : "boards", grime = false, seed = 4 }.At(bench));
            Vector2 stool = In(R, 3.9f, benchV > W / 2f ? benchV - .7f : benchV + 1.6f);
            if (Clear(stool, .3f)) Spr("chair", stool.x, stool.y, z);
            Light(bench.Cx, bench.Cy, z + 1.9f, Jade, .8f, 1.8f);
        }
        // things waiting to be mended: some of them break when played at
        var fill = new (string k, float u, float v, bool breakable)[] {
            ("harp", L - 1.4f, bellV > W / 2f ? 1.4f : W - 1.4f, false), ("crate", 1.2f, bellV > W / 2f ? W - 1.3f : 1.3f, true),
            ("pot", 1.5f, bellV > W / 2f ? W - 2.4f : 2.4f, true), ("amp", L - 1.5f, W / 2f + 3.6f, false), ("drum", rowU + 2.2f, benchV > W / 2f ? W - 2.2f : 2.2f, false),
            ("barrel", L - 1.3f, W / 2f - 3.6f, true), ("stand", rowU - 2.4f, benchV > W / 2f ? W - 2.6f : 2.6f, false), ("pot", 6.6f, benchV > W / 2f ? .9f : W - .9f, true),
            ("crate", rowU + 1.4f, bellV > W / 2f ? W - 3.2f : 3.2f, true), ("speakers", 1.1f, benchV > W / 2f ? W - .9f : .9f, false),
        };
        foreach (var (k, u, v, breakable) in fill) {
            Vector2 at = In(R, Mathf.Clamp(u, .9f, L - .9f), Mathf.Clamp(v, .9f, W - .9f));
            if (!Clear(at, .5f) || Vector2.Distance(at, exitAt) < 2.2f) continue;
            if (breakable) {
                PropAt("breakable", R, at, z, k);
                R.obs.Add(new Blocker(Around(at, .4f, .4f), BlockKind.Reserve));
            } else Prop(R, k, at.x, at.y, z);
        }
        foreach (float u in new[] { 2.4f, L - 2.4f }) {
            Vector2 at = In(R, u, bellV > W / 2f ? .5f : W - .5f);
            if (NearOpen(R, at.x, at.y, 1.6f)) continue;
            GenSprite g = Spr("guitarH", at.x, at.y, z + 2.6f);
            g.hang = true;
        }
        for (int k = 0; k < 5; k++) {
            Vector2 at = In(R, rf(1.5f, L - 1.5f), rf(1.5f, W - 1.5f));
            if (!Clear(at, .4f)) continue;
            GenSprite s = Spr(pick(new[] { "sheet", "sheet2", "cassette" }), at.x, at.y, z);
            s.dz = -.2f;
        }
        Light(plinth.x, plinth.y, z + 1.6f, Jade, .9f, 1.8f);
        R.warm = true;
        R.feature = "a bench of modules, three bookcases, three bells";
    }

    // ---------------------------------------------------------------- rehearsal room (the second effect)

    void Rehearsal(StretchRoom R) {
        float z = R.z, L = Along(R), W = Across(R), ve = EntryAcross(R);
        IndoorShell(R, "boards", "winIn", 4.6f);
        bool Clear(Vector2 p, float rad) => Free(R, p.x, p.y, rad) && !NearOpen(R, p.x, p.y, rad + 1.1f);

        Vector2 plinth = In(R, 2.5f, ve);
        Decal(R, plinth.x, plinth.y, 3.2f, 3.2f, "rug");
        PropAt("pickup", R, plinth, z, "distortion");
        R.obs.Add(new Blocker(Around(plinth, 1f, 1f), BlockKind.Reserve));

        // three practice targets in a row: what the order of two effects does shows in their numbers
        float rowU = Mathf.Min(L - 3.2f, 10.4f);
        Trio(R, "target", rowU, ve, z, "practice");
        for (int k = -1; k <= 1; k++)
            Block(R, Around(In(R, rowU, ve + k * TrioSpacing), .3f, .3f), BlockKind.Low);
        Mark(R, "trio", In(R, rowU - 4.8f, ve));

        // an upright piano against a side wall, chairs and stands pushed to the walls
        float side = ve < W / 2f ? W - 1.1f : .5f;
        GRect piano = InRect(R, 4.4f, side, 6.2f, side + .6f);
        if (!NearOpen(R, piano.Cx, piano.Cy, 2f))
            Solid(R, new GenBox { z0 = z, z1 = z + 1.3f, top = "lacquer", sx = R.axis == 'x' ? "lacquer" : "pianoFront", sy = R.axis == 'x' ? "pianoFront" : "lacquer", grime = false }.At(piano));
        for (int q = 0; q < 6; q++) {
            Vector2 at = In(R, 1.6f + q * 1.9f, ve < W / 2f ? .8f : W - .8f);
            if (!Clear(at, .3f)) continue;
            Spr("chair", at.x, at.y, z);
            if (q % 2 == 1) Spr("stand", at.x + (R.axis == 'x' ? 0f : .5f), at.y + (R.axis == 'x' ? .5f : 0f), z);
        }
        foreach (var (k, u, v) in new[] { ("podium", rowU + 2.4f, W / 2f), ("amp", L - 1.3f, 1.4f), ("stand", L - 1.6f, W - 1.6f), ("drum", 1.4f, W - 1.5f) }) {
            Vector2 at = In(R, u, v);
            if (Clear(at, .5f)) Prop(R, k, at.x, at.y, z);
        }
        Light(plinth.x, plinth.y, z + 1.6f, Hex(0xffb080), .9f, 1.8f);
        R.warm = true;
        R.feature = "an upright piano, stands, three practice targets";
    }
}
