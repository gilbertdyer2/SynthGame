using System;
using System.Collections.Generic;
using UnityEngine;

// Room builders: terrain, edges, dressing and one builder per room type (gen.js BUILD).
// Every builder works in generator space (z up) and records what blocks walking in R.obs.
public partial class StretchGenerator
{
    // Sprites that are something to walk round (a small Low blocker); radius in metres
    static readonly Dictionary<string, float> SolidProps = new Dictionary<string, float> {
        { "bin", .3f }, { "crate", .35f }, { "barrel", .35f }, { "pot", .25f }, { "bike", .45f }, { "statue", .45f },
        { "speakerPole", .2f }, { "amp", .35f }, { "drum", .35f }, { "podium", .35f }, { "table", .35f }, { "couch", .6f },
        { "turntable", .35f }, { "pedestal", .4f }, { "telescope", .3f }, { "harp", .35f }, { "speakers", .35f }, { "lantern", 0f },
        { "pole", .15f }, { "sign", .2f },
    };

    GenSprite Prop(StretchRoom R, string k, float x, float y, float z) {
        GenSprite s = Spr(k, x, y, z);
        if (R != null && SolidProps.TryGetValue(k, out float rad) && rad > 0f)
            R.obs.Add(new Blocker(new GRect(x - rad, y - rad, x + rad, y + rad), BlockKind.Low));
        return s;
    }

    // ---------------------------------------------------------------- terrain and edges

    void Terrain(StretchRoom R, string top = null) {
        var holes = new List<GRect>();
        if (R.notch.HasValue) holes.Add(R.notch.Value);
        foreach (GRect p in Subtract(R.Rect, holes)) {
            string face = R.wallFace ?? A.retain;
            Box(new GenBox { x0 = p.x0, y0 = p.y0, x1 = p.x1, y1 = p.y1, z0 = Bot, z1 = R.z, top = top ?? A.floor, sx = face, sy = face, grime = false, seed = R.index * 13 + 1, wins = .3f, room = R.index });
        }
        if (R.notch.HasValue)
            NotchFill(R);
    }

    // L-shaped rooms: a corner without openings is taken by a raised garden (side corners) or a building (the back corner)
    void PickNotch(StretchRoom R) {
        if (R.floor != null || r.Next() > .42f) return;
        float w = (R.x1 - R.x0) * rf(.28f, .4f), d = (R.y1 - R.y0) * rf(.28f, .4f);
        if (w < 4f || d < 4f) return;
        var corners = new List<(string kind, float x, float y)> { ("back", R.x0, R.y0), ("right", R.x1 - w, R.y0), ("left", R.x0, R.y1 - d) };
        corners.RemoveAll(c => {
            var n = new GRect(c.x, c.y, c.x + w, c.y + d);
            foreach (Opening o in R.open) {
                Vector2 p = EdgeAt(R, o.edge, (o.a0 + o.a1) / 2f, .5f);
                if (p.x > n.x0 - 3f && p.x < n.x1 + 3f && p.y > n.y0 - 3f && p.y < n.y1 + 3f) return true;
            }
            return false;
        });
        if (corners.Count == 0) return;
        var (kind, x, y) = pick(corners);
        R.notch = new GRect(x, y, x + w, y + d);
        R.notchKind = kind;
        R.obs.Add(new Blocker(R.notch.Value, kind == "back" ? BlockKind.Tall : BlockKind.Low));
    }

    void NotchFill(StretchRoom R) {
        GRect n = R.notch.Value;
        float z = R.z;
        if (R.notchKind == "back") {
            float h = Mathf.Min(rf(4f, 7f), R.wallCap != null ? R.wallCap(Edge.X0) : 6f);
            Box(new GenBox { x0 = n.x0, y0 = n.y0, x1 = n.x1, y1 = n.y1, z0 = Bot, z1 = z + Mathf.Max(1.2f, h), top = pick(A.roofs), sx = pick(A.facades), sy = pick(A.facades), wins = .45f, lit = R.lit, vines = .5f, shops = true, shopZ = z, seed = R.index * 7 + 2 });
            return;
        }
        float hh = rf(.7f, 1.1f);
        Box(new GenBox { x0 = n.x0, y0 = n.y0, x1 = n.x1, y1 = n.y1, z0 = Bot, z1 = z + hh, top = area == "gardens" ? "lawn" : "mossTop", sx = A.parapet, sy = A.parapet, grime = false });
        float cx = n.Cx, cy = n.Cy;
        Tree(R.notchKind == "left" ? n.x0 + 1.5f : n.x1 - 1.5f, n.y0 + 1.5f, z + hh, ri(44, 60), ri(50, 66), A.tree);
        Bush(cx, cy, z + hh, 16, 7, A.bush);
        Spr("bench", R.notchKind == "left" ? n.x1 - 1f : cx, R.notchKind == "left" ? cy : n.y1 - 1f, z + hh);
    }

    void Parapets(StretchRoom R, float h = .55f, Edge[] edges = null) {
        edges ??= new[] { Edge.X1, Edge.Y1 };
        foreach (Edge e in edges) {
            foreach (var (a, b) in FreeSegs(R, e, 0f)) {
                float z = R.floor != null ? ZAt(R, EdgeAt(R, e, (a + b) / 2f, .2f).x, EdgeAt(R, e, (a + b) / 2f, .2f).y) : R.z;
                GRect p;
                if (e == Edge.X1) p = new GRect(R.x1 - .3f, a, R.x1, b);
                else if (e == Edge.Y1) p = new GRect(a, R.y1 - .3f, b, R.y1);
                else if (e == Edge.X0) p = new GRect(R.x0, a, R.x0 + .3f, b);
                else p = new GRect(a, R.y0, b, R.y0 + .3f);
                Box(new GenBox { z0 = z - .1f, z1 = z + h, top = A.trim, sx = A.parapet, sy = A.parapet, grime = false }.At(p));
                R.obs.Add(new Blocker(p, BlockKind.Low));
            }
        }
    }

    void Lamp(StretchRoom R, float x, float y, float z, bool lit) {
        GenSprite s = Spr("lamp", x, y, z);
        s.h = 58; s.lit = lit;
        // every lamp gets its light; whether it burns follows the time of day in the game
        st.lights.Add(new GenLight { x = x, y = y + .1f, z = z + 3.2f, color = Sodium, intensity = 1.4f, radius = 2.8f, lamp = true });
        R.obs.Add(new Blocker(new GRect(x - .2f, y - .2f, x + .2f, y + .2f), BlockKind.Low));
    }

    // Benches, planters and lamps backed against the back edges that aren't exits
    void BackDress(StretchRoom R, float trees = .55f) {
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, 1.2f)) {
                float p = a + rf(.5f, 2f);
                while (p < b - 1.5f) {
                    float roll = r.Next();
                    Vector2 at = EdgeAt(R, e, p, .9f);
                    float x = at.x, y = at.y, z = ZAt(R, x, y);
                    if (roll < .34f) {
                        float w = rf(1.6f, 2.6f);
                        GRect pb = e == Edge.X0 ? new GRect(R.x0 + .3f, p, R.x0 + 1.4f, p + w) : new GRect(p, R.y0 + .3f, p + w, R.y0 + 1.4f);
                        Solid(R, new GenBox { z0 = z - .1f, z1 = z + .5f, top = "soil", sx = A.trim, sy = A.trim, grime = false }.At(pb));
                        if (r.Next() < trees) Tree(pb.Cx, pb.Cy, z + .5f, ri(40, 60), ri(48, 66), A.tree);
                        else Bush(pb.Cx, pb.Cy, z + .5f, ri(12, 18), ri(5, 8), A.bush);
                        p += w + rf(1.5f, 3.5f);
                    } else if (roll < .6f) {
                        Spr("bench", x, y, z);
                        R.obs.Add(new Blocker(new GRect(x - .7f, y - .3f, x + .7f, y + .3f), BlockKind.Low));
                        p += rf(3f, 5f);
                    } else if (roll < .75f) {
                        Lamp(R, x, y, z, R.lampsLit);
                        p += rf(3f, 5f);
                    } else if (roll < .88f) {
                        Prop(R, pick(A.props), x, y, z);
                        p += rf(2f, 4f);
                    } else p += rf(1.5f, 3f);
                }
            }
        }
    }

    void FrontLamps(StretchRoom R) {
        foreach (Edge e in new[] { Edge.X1, Edge.Y1 }) {
            foreach (var (a, b) in FreeSegs(R, e, 1f)) {
                if (b - a < 6f) continue;
                for (float p = a + 2f; p < b - 1f; p += rf(7f, 10f)) {
                    Vector2 at = EdgeAt(R, e, p, .55f);
                    Lamp(R, at.x, at.y, ZAt(R, at.x, at.y), R.lampsLit);
                }
            }
        }
    }

    void Decal(StretchRoom R, float x, float y, float w, float d, string tex) =>
        Box(new GenBox { x0 = x - w / 2f, y0 = y - d / 2f, x1 = x + w / 2f, y1 = y + d / 2f, z0 = R.z - .02f, z1 = R.z + .014f, top = tex, noShadow = true, grime = false });

    void Fountain(StretchRoom R, float cx, float cy, float s) {
        float z = R.z, h = s / 2f;
        var rims = new[] {
            new GRect(cx - h, cy - h, cx + h, cy - h + .3f), new GRect(cx - h, cy + h - .3f, cx + h, cy + h),
            new GRect(cx - h, cy - h + .3f, cx - h + .3f, cy + h - .3f), new GRect(cx + h - .3f, cy - h + .3f, cx + h, cy + h - .3f),
        };
        foreach (GRect b in rims) Box(new GenBox { z0 = z - .1f, z1 = z + .45f, top = A.trim, sx = "plaster", sy = "plaster", grime = false }.At(b));
        Box(new GenBox { x0 = cx - h + .3f, y0 = cy - h + .3f, x1 = cx + h - .3f, y1 = cy + h - .3f, z0 = z - .6f, z1 = z + .25f, top = "pool", grime = false, pool = true });
        Box(new GenBox { x0 = cx - .3f, y0 = cy - .3f, x1 = cx + .3f, y1 = cy + .3f, z0 = z, z1 = z + .7f, top = A.trim, sx = "stoneTop", sy = "stoneTop" });
        Spr("horn", cx, cy, z + .7f);
        R.obs.Add(new Blocker(new GRect(cx - h, cy - h, cx + h, cy + h), BlockKind.Low));
    }

    void FloorDress(StretchRoom R) {
        float z = R.z;
        if (R.floor != null) return;
        if (A.floor == "paving" || A.floor == "gravel") {
            var strips = new[] {
                new GRect(R.x0 + .6f, R.y0 + .6f, R.x1 - .6f, R.y0 + 1.1f), new GRect(R.x0 + .6f, R.y1 - 1.1f, R.x1 - .6f, R.y1 - .6f),
                new GRect(R.x0 + .6f, R.y0 + 1.1f, R.x0 + 1.1f, R.y1 - 1.1f), new GRect(R.x1 - 1.1f, R.y0 + 1.1f, R.x1 - .6f, R.y1 - 1.1f),
            };
            foreach (GRect s in strips) Box(new GenBox { z0 = z - .02f, z1 = z + .010f, top = A.floor == "gravel" ? "paving" : "stoneTop", noShadow = true, grime = false }.At(s));
        }
        for (int k = 0; k < 3; k++) {
            Edge e = pick(new[] { Edge.X0, Edge.Y0 });
            var (a, b) = EdgeRange(R, e);
            float p = rf(a + 1f, b - 4f);
            bool near = false;
            foreach (Opening o in OpenOn(R, e)) {
                if (p + 3f > o.a0 - 1f && p < o.a1 + 1f) { near = true; break; }
            }
            if (near) continue;
            Vector2 at = EdgeAt(R, e, p, rf(.6f, 1.6f));
            float w = rf(1.6f, 3.2f), d = rf(1f, 2.2f);
            Box(new GenBox { x0 = at.x, y0 = at.y, x1 = at.x + (e == Edge.X0 ? d : w), y1 = at.y + (e == Edge.X0 ? w : d), z0 = z - .02f, z1 = z + .018f, top = area == "gardens" ? "flowerbed" : "mossTop", noShadow = true, grime = false });
            if (r.Next() < .6f) Bush(at.x + .6f, at.y + .6f, z, ri(8, 12), ri(3, 5), A.bush);
        }
        for (int k = 0; k < 6; k++) {
            float x = rf(R.x0 + 1f, R.x1 - 1f), y = rf(R.y0 + 1f, R.y1 - 1f);
            if (Free(R, x, y, .5f)) {
                GenSprite s = Spr(pick(new[] { "sheet", "sheet2", "cassette", "cup", "bird" }), x, y, z);
                s.dz = -.2f;
            }
        }
    }

    void WornPath(StretchRoom R) {
        if (R.floor != null || R.entryPt == null) return;
        float z = R.z, w = 1.5f;
        string tex = A.floor == "gravel" ? "paving" : area == "concert" ? "stoneTop" : "worn";
        Vector2 s0 = R.entryPt.Value;
        void Seg(float x0, float y0, float x1, float y1) =>
            Box(new GenBox { x0 = Mathf.Min(x0, x1) - w / 2f, y0 = Mathf.Min(y0, y1) - w / 2f, x1 = Mathf.Max(x0, x1) + w / 2f, y1 = Mathf.Max(y0, y1) + w / 2f, z0 = z - .02f, z1 = z + .006f, top = tex, noShadow = true, grime = false });
        foreach (Opening o in R.open) {
            if (o.edge == R.entryEdge) continue;
            Vector2 ex = EdgeAt(R, o.edge, (o.a0 + o.a1) / 2f, 1f);
            if (r.Next() < .5f) { Seg(s0.x, s0.y, ex.x, s0.y); Seg(ex.x, s0.y, ex.x, ex.y); }
            else { Seg(s0.x, s0.y, s0.x, ex.y); Seg(s0.x, ex.y, ex.x, ex.y); }
        }
    }

    // Floor with a sunken (dz < 0) or raised (dz > 0) rectangle and a ring of steps
    void Carve(StretchRoom R, GRect hole, float dz, string top) {
        float z = R.z;
        if (dz < 0f) {
            foreach (GRect p in Subtract(R.Rect, new List<GRect> { hole }))
                Box(new GenBox { z0 = Bot, z1 = z, top = A.floor, sx = A.retain, sy = A.retain, grime = false, seed = R.index * 13 + 1, room = R.index }.At(p));
            Box(new GenBox { z0 = Bot, z1 = z + dz, top = top ?? A.floor, sx = "riser", sy = "riser", grime = false }.At(hole));
            for (int k = 1; k < 3; k++) {
                float i = k * .45f, hz = z + dz * (1f - k / 3f);
                foreach (GRect b in new[] { new GRect(hole.x0, hole.y0, hole.x1, hole.y0 + i), new GRect(hole.x0, hole.y1 - i, hole.x1, hole.y1), new GRect(hole.x0, hole.y0, hole.x0 + i, hole.y1), new GRect(hole.x1 - i, hole.y0, hole.x1, hole.y1) })
                    Box(new GenBox { z0 = z + dz - .1f, z1 = hz, top = A.trim, sx = "riser", sy = "riser", grime = false }.At(b));
            }
        } else {
            Terrain(R);
            Box(new GenBox { z0 = z, z1 = z + dz, top = top ?? A.trim, sx = "riser", sy = "riser", grime = false }.At(hole));
            foreach (GRect b in new[] { new GRect(hole.x1, hole.y0, hole.x1 + .45f, hole.y1), new GRect(hole.x0, hole.y1, hole.x1 + .45f, hole.y1 + .45f) })
                Box(new GenBox { z0 = z, z1 = z + dz / 2f, top = A.trim, sx = "riser", sy = "riser", grime = false }.At(b));
        }
        var inner = new GRect(hole.x0 + .9f, hole.y0 + .9f, hole.x1 - .9f, hole.y1 - .9f);
        R.floor = (x, y) => inner.Contains(x, y) ? z + dz : hole.Contains(x, y) ? z + dz / 2f : z;
        R.flatExit = true;
    }

    // Indoor rooms: full walls on the back edges, front walls and a roof that dissolve while you
    // are inside (closed version for outside, open cutaway for inside: GenBox.vis)
    void IndoorShell(StretchRoom R, string floor, string wall, float height, bool roof = true, bool noTerrain = false) {
        float z = R.z, h = Mathf.Min(height, R.side ? 3.8f : height);
        R.closable = roof;
        R.roofH = h;
        string fac = pick(A.facades);
        if (!noTerrain) Terrain(R, floor);
        R.indoor = true;
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, .2f)) {
                // walls in front of a room behind stay low enough to see it over (at least head height)
                float wh = Mathf.Min(h, Mathf.Max(2.4f, CapFor(R, e, a, b) + R.z - z));
                if (e == Edge.X0) Box(new GenBox { x0 = R.x0, y0 = a, x1 = R.x0 + .4f, y1 = b, z0 = z, z1 = z + wh, top = A.trim, sx = wall, sy = A.parapet });
                else Box(new GenBox { x0 = a, y0 = R.y0, x1 = b, y1 = R.y0 + .4f, z0 = z, z1 = z + wh, top = A.trim, sx = A.parapet, sy = wall });
            }
        }
        foreach (Edge e in new[] { Edge.X1, Edge.Y1 }) {
            foreach (var (a, b) in FreeSegs(R, e, .2f)) {
                GRect stub = e == Edge.X1 ? new GRect(R.x1 - .4f, a, R.x1, b) : new GRect(a, R.y1 - .4f, b, R.y1);
                Box(new GenBox { z0 = z, z1 = z + .55f, top = A.trim, sx = e == Edge.X1 ? fac : A.parapet, sy = e == Edge.Y1 ? fac : A.parapet, grime = false, vis = R.closable ? R.index : -1, visOpen = true }.At(stub));
                if (R.closable)
                    Box(new GenBox { z0 = z, z1 = z + h, top = A.trim, sx = e == Edge.X1 ? fac : A.parapet, sy = e == Edge.Y1 ? fac : A.parapet, wins = .45f, shops = true, lit = R.lit, vis = R.index }.At(stub));
                R.obs.Add(new Blocker(stub, BlockKind.Low));
            }
        }
        foreach (var (x, y) in new[] { (R.x1 - .5f, R.y1 - .5f), (R.x0, R.y1 - .5f), (R.x1 - .5f, R.y0) }) {
            bool front = Mathf.Approximately(x, R.x1 - .5f) && Mathf.Approximately(y, R.y1 - .5f);
            Box(new GenBox { x0 = x, y0 = y, x1 = x + .5f, y1 = y + .5f, z0 = z, z1 = z + (front ? 1.2f : h), top = A.trim, sx = A.parapet, sy = A.parapet, grime = false, vis = front && R.closable ? R.index : -1, visOpen = true });
        }
        if (roof) {
            Box(new GenBox { x0 = R.x0 - .2f, y0 = R.y0 - .2f, x1 = R.x1 + .2f, y1 = R.y1 + .2f, z0 = z + h, z1 = z + h + .3f, shadowOnly = true, top = "roofTar", vis = R.index, visOpen = true });
            Box(new GenBox { x0 = R.x0 - .2f, y0 = R.y0 - .2f, x1 = R.x1 + .2f, y1 = R.y1 + .2f, z0 = z + h, z1 = z + h + .35f, top = pick(A.roofs), sx = A.trim, sy = A.trim, grime = false, vis = R.index });
        }
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, .1f))
                R.obs.Add(new Blocker(e == Edge.X0 ? new GRect(R.x0, a, R.x0 + .45f, b) : new GRect(a, R.y0, b, R.y0 + .45f), BlockKind.Tall));
        }
        for (int k = 0; k < 4; k++) {
            float x = R.x0 + (R.x1 - R.x0) * (k % 2 == 1 ? .7f : .3f), y = R.y0 + (R.y1 - R.y0) * (k < 2 ? .3f : .7f);
            Light(x, y, z + 2.6f, Warm, 2.2f, 3.8f);
        }
    }

    GRect? CornerSpot(StretchRoom R, float w, float d) {
        foreach (var (x, y) in new[] { (R.x0 + .5f, R.y0 + .5f), (R.x1 - w - .5f, R.y0 + .5f), (R.x0 + .5f, R.y1 - d - .5f) }) {
            var b = new GRect(x, y, x + w, y + d);
            bool near = false;
            foreach (Opening o in R.open) {
                Vector2 p = EdgeAt(R, o.edge, (o.a0 + o.a1) / 2f, .5f);
                if (p.x > b.x0 - 2.5f && p.x < b.x1 + 2.5f && p.y > b.y0 - 2.5f && p.y < b.y1 + 2.5f) { near = true; break; }
            }
            if (near || HitsObs(R, b)) continue;
            return b;
        }
        return null;
    }

    GRect? BackRun(StretchRoom R, Edge e, float len, float d) {
        var (a, b) = EdgeRange(R, e);
        for (int t = 0; t < 12; t++) {
            float p = a + 1f + (b - a - 2f - len) * (t / 11f);
            GRect box = e == Edge.X0 ? new GRect(R.x0 + .4f, p, R.x0 + .4f + d, p + len) : new GRect(p, R.y0 + .4f, p + len, R.y0 + .4f + d);
            bool near = false;
            foreach (Opening o in OpenOn(R, e)) {
                if (p + len > o.a0 - 1f && p < o.a1 + 1f) { near = true; break; }
            }
            if (near || HitsObs(R, box)) continue;
            return box;
        }
        return null;
    }

    // ---------------------------------------------------------------- set-dressing kits

    // Small scenes of life left behind, placed against a back edge
    void Kit(StretchRoom R, string name) {
        float z = R.z;
        (GRect box, Edge e)? Spot(float w, float d) {
            for (int t = 0; t < 20; t++) {
                Edge e = pick(new[] { Edge.X0, Edge.Y0 });
                var (a, b) = EdgeRange(R, e);
                if (b - a < w + 2f) continue;
                float p = rf(a + 1f, b - 1f - w);
                bool near = false;
                foreach (Opening o in OpenOn(R, e)) {
                    if (p + w > o.a0 - 1.2f && p < o.a1 + 1.2f) { near = true; break; }
                }
                if (near) continue;
                GRect box = e == Edge.X0 ? new GRect(R.x0 + .4f, p, R.x0 + .4f + d, p + w) : new GRect(p, R.y0 + .4f, p + w, R.y0 + .4f + d);
                if (HitsObs(R, box)) continue;
                R.obs.Add(new Blocker(box, BlockKind.Reserve));
                return (box, e);
            }
            return null;
        }
        Vector2 At((GRect box, Edge e) s, float u, float v) => s.e == Edge.X0 ? new Vector2(s.box.x0 + v, s.box.y0 + u) : new Vector2(s.box.x0 + u, s.box.y0 + v);

        switch (name) {
            case "busker": {
                var b = Spot(3.4f, 2.2f);
                if (b == null) return;
                foreach (var (k, u, v) in new[] { ("speakerPole", .4f, .4f), ("amp", 1.2f, .6f), ("stand", 2f, 1.2f), ("caseOpen", 2.6f, 1.7f) }) {
                    Vector2 p = At(b.Value, u, v);
                    Prop(R, k, p.x, p.y, z);
                }
                Vector2 c = At(b.Value, 1.7f, 1.6f);
                Decal(R, c.x, c.y, 1.2f, 1f, "chalk");
                break;
            }
            case "cafe": {
                var b = Spot(5f, 2.6f);
                if (b == null) return;
                for (int k = 0; k < 3; k++) {
                    Vector2 p = At(b.Value, .8f + k * 1.7f, 1.2f);
                    Prop(R, "table", p.x, p.y, z);
                    Vector2 q = At(b.Value, .3f + k * 1.7f, 1.7f);
                    Spr("chair", q.x, q.y, z);
                }
                break;
            }
            case "laundry": {
                var b = Spot(6f, 1f);
                if (b == null) return;
                Vector2 p0 = At(b.Value, 0f, .3f), p1 = At(b.Value, 6f, .3f);
                Wire(new Vector3(p0.x, p0.y, z + 2.4f), new Vector3(p1.x, p1.y, z + 2.4f), .35f);
                for (int k = 1; k < 6; k++) {
                    float t = k / 6f;
                    GenSprite s = Spr("cloth" + (1 + (k + R.index) % 4), p0.x + (p1.x - p0.x) * t, p0.y + (p1.y - p0.y) * t, z + 2.4f - .35f * 4f * t * (1f - t));
                    s.hang = true; s.dz = .1f;
                }
                Prop(R, "pot", p0.x + .3f, p0.y + .3f, z);
                break;
            }
            case "crates": {
                var b = Spot(3f, 1.8f);
                if (b == null) return;
                foreach (var (k, u, v, zz) in new[] { ("crate", .5f, .5f, 0f), ("crate", 1.2f, .5f, 0f), ("crate", .8f, .5f, .22f), ("barrel", 2.2f, .8f, 0f), ("barrel", 2.6f, 1.3f, 0f) }) {
                    Vector2 p = At(b.Value, u, v);
                    if (zz > 0f) Spr(k, p.x, p.y, z + zz);
                    else Prop(R, k, p.x, p.y, z);
                }
                break;
            }
            case "rehearsal": {
                var b = Spot(6f, 4f);
                if (b == null) return;
                Vector2 pp = At(b.Value, 3f, 3.3f);
                Prop(R, "podium", pp.x, pp.y, z);
                for (int k = 0; k < 7; k++) {
                    float a = Mathf.PI * (k / 6f);
                    Vector2 p = At(b.Value, 3f + Mathf.Cos(a) * 2.6f, 3.3f - Mathf.Sin(a) * 2.6f);
                    Spr("chair", p.x, p.y, z);
                    if (k % 2 == 1) Spr("stand", p.x + (b.Value.e == Edge.X0 ? .4f : 0f), p.y + (b.Value.e == Edge.X0 ? 0f : .4f), z);
                }
                break;
            }
            case "garden": {
                var b = Spot(4f, 2f);
                if (b == null) return;
                Box(new GenBox { z0 = z, z1 = z + .45f, top = "flowerbed", sx = "hedge", sy = "hedge", grime = false }.At(b.Value.box));
                R.obs.Add(new Blocker(b.Value.box, BlockKind.Low));
                break;
            }
            case "tram": {
                const float len = 7.5f;
                var b = Spot(len + 1f, 2.6f);
                if (b == null) return;
                GRect bb = b.Value.box;
                GRect t = b.Value.e == Edge.X0 ? new GRect(bb.x0 + .2f, bb.y0 + .5f, bb.x0 + 2.6f, bb.y0 + .5f + len) : new GRect(bb.x0 + .5f, bb.y0 + .2f, bb.x0 + .5f + len, bb.y0 + 2.6f);
                Box(new GenBox { z0 = z, z1 = z + .4f, top = "stoneTop", sx = "riser", sy = "riser", grime = false }.At(t));
                Box(new GenBox { z0 = z + .4f, z1 = z + 3f, top = "roofTar", sx = "tramSide", sy = "tramSide", grime = false }.At(t));
                Bush(t.Cx, t.Cy, z + 3f, 18, 6, A.bush, R.index);
                R.obs.Add(new Blocker(t, BlockKind.Tall));
                R.feature = (R.feature.Length > 0 ? R.feature + ", " : "") + "a stopped tram";
                break;
            }
        }
    }

    void Kits(StretchRoom R, int n) {
        var list = new List<string>(A.kits != null && A.kits.Length > 0 ? A.kits : new[] { "busker", "cafe" });
        for (int k = 0; k < n && list.Count > 0; k++) {
            int i = (int)(r.Next() * list.Count);
            string name = list[i];
            list.RemoveAt(i);
            Kit(R, name);
        }
    }

    // ---------------------------------------------------------------- room types

    void BuildRoom(StretchRoom R) {
        switch (R.type) {
            case "plaza": Plaza(R); break;
            case "terrace": TerraceRoom(R); break;
            case "court": Court(R); break;
            case "street": Street(R); break;
            case "market": Market(R); break;
            case "water": Water(R); break;
            case "rooftops": Rooftops(R); break;
            case "ledge": Ledge(R); break;
            case "stairhall": Stairhall(R); break;
            case "bridge": Bridge(R); break;
            case "overlook": Overlook(R); break;
            case "buskers": Buskers(R); break;
            case "bandshell": Bandshell(R); break;
            case "melody": Melody(R); break;
            case "safe": Safe(R); break;
            case "grand": Grand(R); break;
            case "alley": AlleyRoom(R); break;
            case "club": Club(R); break;
            case "shop": Shop(R); break;
            case "hall": Hall(R); break;
            case "concourse": Concourse(R); break;
            case "glasshouse": Glasshouse(R); break;
            case "arcade": Arcade(R); break;
            case "stairwell": Stairwell(R); break;
            case "backrooms": Backrooms(R); break;
            case "reward": Reward(R); break;
            case "miniboss": Miniboss(R); break;
            case "amphi": Amphi(R); break;
            case "meadow": Meadow(R); break;
            case "workshop": Workshop(R); break;
            case "rehearsal": Rehearsal(R); break;
            case "camp": Camp(R); break;
            default:
                // a type added to the catalog without a builder of its own: an indoor or outdoor plaza shell
                if (R.def != null && R.def.indoor) { IndoorShell(R, "boards", "wainscot", 3.8f); FloorDress(R); }
                else Plaza(R);
                break;
        }
    }

    void Plaza(StretchRoom R) {
        float v = r.Next(), cx = (R.x0 + R.x1) / 2f, cy = (R.y0 + R.y1) / 2f;
        if (v >= .7f && v < .86f) {
            float h = Mathf.Min(R.x1 - R.x0, R.y1 - R.y0) * .22f;
            Carve(R, new GRect(cx - h, cy - h, cx + h, cy + h), -.6f, "mosaic");
            Spr("bell", cx, cy, R.z - .6f);
            R.feature = "sunken court (an echo of the amphitheater)";
        } else if (v >= .86f) {
            float s = 5.2f, fx = R.x1 - s - 1.6f, fy = R.y1 - s - 1.6f;
            Carve(R, new GRect(fx, fy, fx + s, fy + s), .45f, "boards");
            R.obs.Add(new Blocker(new GRect(fx, fy, fx + s, fy + s), BlockKind.Reserve));
            R.feature = "raised dais";
            Prop(R, "speakers", fx + .8f, fy + .8f, R.z + .45f);
            Spr("stand", fx + 2.5f, fy + 2f, R.z + .45f);
        } else Terrain(R);
        Parapets(R);
        Kits(R, 2);
        BackDress(R);
        FrontLamps(R);
        FloorDress(R);
        if (R.floor == null) WornPath(R);
        if (v < .28f) Fountain(R, cx, cy, 4f);
        else if (v < .48f) {
            Solid(R, new GenBox { x0 = cx - .6f, y0 = cy - .6f, x1 = cx + .6f, y1 = cy + .6f, z0 = R.z, z1 = R.z + 1.1f, top = A.trim, sx = "stoneTop", sy = "plaque" });
            Spr("statue", cx, cy, R.z + 1.1f);
        } else if (v < .6f) Decal(R, cx, cy, 6f, 6f, "mosaic");
        else if (v < .7f) {
            Solid(R, new GenBox { x0 = cx - .1f, y0 = cy - 1.2f, x1 = cx + .1f, y1 = cy - 1f, z0 = R.z, z1 = R.z + 2.6f, sx = "boards", sy = "boards", top = "boards" });
            Solid(R, new GenBox { x0 = cx - .1f, y0 = cy + 1f, x1 = cx + .1f, y1 = cy + 1.2f, z0 = R.z, z1 = R.z + 2.6f, sx = "boards", sy = "boards", top = "boards" });
            Box(new GenBox { x0 = cx - .15f, y0 = cy - 1.2f, x1 = cx + .15f, y1 = cy + 1.2f, z0 = R.z + 2.6f, z1 = R.z + 2.8f, top = "boards", sx = "boards", sy = "boards" });
            Spr("bell", cx, cy, R.z + 1.7f);
        }
        if (R.feature.Length == 0) R.feature = v < .28f ? "fountain" : v < .48f ? "statue" : v < .6f ? "mosaic" : "bell frame";
    }

    void TerraceRoom(StretchRoom R) {
        Terrain(R);
        Parapets(R);
        Kits(R, 1);
        BackDress(R, .8f);
        FrontLamps(R);
        FloorDress(R);
        WornPath(R);
        for (int k = 0; k < 2; k++) {
            float x = rf(R.x0 + 4f, R.x1 - 4f), y = rf(R.y0 + 4f, R.y1 - 4f);
            if (Free(R, x, y, 2f))
                Solid(R, new GenBox { x0 = x - .9f, y0 = y - .9f, x1 = x + .9f, y1 = y + .9f, z0 = R.z, z1 = R.z + .45f, top = "flowerbed", sx = A.trim, sy = A.trim });
        }
    }

    void BackWalls(StretchRoom R, float thick, float pad, float wins, bool solid) {
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, pad)) {
                float h = Mathf.Min(6.5f, CapFor(R, e, a, b));
                if (h < 1.5f) {
                    // a room stands right behind: a low wall keeps the corner without hiding it
                    GRect low = e == Edge.X0 ? new GRect(R.x0, a, R.x0 + .4f, b) : new GRect(a, R.y0, b, R.y0 + .4f);
                    Box(new GenBox { z0 = R.z - .1f, z1 = R.z + 1f, top = A.trim, sx = A.parapet, sy = A.parapet, grime = false }.At(low));
                    R.obs.Add(new Blocker(low, BlockKind.Low));
                    continue;
                }
                GenBox w = e == Edge.X0
                    ? new GenBox { x0 = R.x0, y0 = a, x1 = R.x0 + thick, y1 = b, z0 = R.z - .1f, z1 = R.z + h, top = A.trim, sx = pick(A.facades), sy = A.parapet, wins = wins, lit = R.lit, vines = .5f, shops = true }
                    : new GenBox { x0 = a, y0 = R.y0, x1 = b, y1 = R.y0 + thick, z0 = R.z - .1f, z1 = R.z + h, top = A.trim, sx = A.parapet, sy = pick(A.facades), wins = wins, lit = R.lit, vines = .5f, shops = true };
                if (solid) Solid(R, w);
                else Box(w);
            }
        }
    }

    void Court(StretchRoom R) {
        Terrain(R, area == "gardens" ? "paving" : A.floor);
        Parapets(R, .9f);
        BackWalls(R, .7f, .4f, .4f, true);
        Kits(R, 1);
        BackDress(R, .3f);
        WornPath(R);
        float cx = rf(R.x0 + 4.5f, R.x1 - 4.5f), cy = rf(R.y0 + 4.5f, R.y1 - 4.5f);
        Fountain(R, cx, cy, 3f);
        R.feature = "well-fountain";
    }

    void Street(StretchRoom R) {
        char ax = R.axis;
        float z = R.z;
        Terrain(R, "road");
        float W = ax == 'x' ? R.y1 - R.y0 : R.x1 - R.x0, sw = 2.2f;
        GRect Walk(int s) => ax == 'x'
            ? new GRect(R.x0, s == 1 ? R.y1 - sw : R.y0, R.x1, s == 1 ? R.y1 : R.y0 + sw)
            : new GRect(s == 1 ? R.x1 - sw : R.x0, R.y0, s == 1 ? R.x1 : R.x0 + sw, R.y1);
        for (int s = 0; s < 2; s++)
            Box(new GenBox { z0 = z - .1f, z1 = z + .15f, top = "paving", sx = A.trim, sy = A.trim, grime = false }.At(Walk(s)));
        Parapets(R, .55f);
        // pavement life: lamps, kiosk, benches, bins (back pavement), lamps + bins (front)
        float L0 = ax == 'x' ? R.x0 : R.y0, L1 = ax == 'x' ? R.x1 : R.y1;
        for (float p = L0 + 2f; p < L1 - 2f; p += rf(3f, 5f)) {
            Vector2 back = ax == 'x' ? new Vector2(p, R.y0 + 1.1f) : new Vector2(R.x0 + 1.1f, p);
            Vector2 front = ax == 'x' ? new Vector2(p, R.y1 - .8f) : new Vector2(R.x1 - .8f, p);
            if (NearOpen(R, back.x, back.y, 1.5f)) continue;
            float roll = r.Next();
            if (roll < .25f) Lamp(R, back.x, back.y, z + .15f, R.lampsLit);
            else if (roll < .45f) {
                Spr("bench", back.x, back.y, z + .15f);
                R.obs.Add(new Blocker(new GRect(back.x - .7f, back.y - .3f, back.x + .7f, back.y + .3f), BlockKind.Low));
            } else if (roll < .55f) {
                GRect k = ax == 'x' ? new GRect(p - .8f, R.y0 + .2f, p + .8f, R.y0 + 1.6f) : new GRect(R.x0 + .2f, p - .8f, R.x0 + 1.6f, p + .8f);
                Solid(R, new GenBox { z0 = z, z1 = z + 2.1f, top = "kioskTop", sx = "poster", sy = "poster" }.At(k));
                p += 2f;
            } else if (roll < .7f) Prop(R, pick(new[] { "bin", "crate" }), back.x, back.y, z + .15f);
            if (!NearOpen(R, front.x, front.y, 1.5f) && r.Next() < .2f) Lamp(R, front.x, front.y, z + .15f, R.lampsLit);
        }
        // crossing stripes
        float midL = (L0 + L1) / 2f;
        for (int k = -2; k <= 2; k++)
            Decal(R, ax == 'x' ? midL + k * .7f : (R.x0 + R.x1) / 2f, ax == 'x' ? (R.y0 + R.y1) / 2f : midL + k * .7f, ax == 'x' ? .35f : W - 2f * sw - .4f, ax == 'x' ? W - 2f * sw - .4f : .35f, "stoneTop");
    }

    void Market(StretchRoom R) {
        Terrain(R);
        Parapets(R);
        FloorDress(R);
        WornPath(R);
        float z = R.z;
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, 1f)) {
                for (float p = a + .5f; p < b - 2f; p += rf(2.4f, 3.2f)) {
                    float w = rf(1.8f, 2.2f);
                    GRect stall = e == Edge.X0 ? new GRect(R.x0 + .2f, p, R.x0 + 1.2f, p + w) : new GRect(p, R.y0 + .2f, p + w, R.y0 + 1.2f);
                    Solid(R, new GenBox { z0 = z, z1 = z + .95f, top = "boards", sx = "boards", sy = "boards" }.At(stall));
                    GRect tp = e == Edge.X0 ? new GRect(R.x0, p - .15f, R.x0 + 1.9f, p + w + .15f) : new GRect(p - .15f, R.y0, p + w + .15f, R.y0 + 1.9f);
                    Box(new GenBox { z0 = z + 2.1f, z1 = z + 2.2f, top = "tarp", sx = "tarp", sy = "tarp", seed = ri(0, 3), grime = false }.At(tp));
                    foreach (Vector2 q in new[] { new Vector2(tp.x0 + .1f, tp.y0 + .1f), new Vector2(tp.x1 - .15f, tp.y1 - .15f) })
                        Box(new GenBox { x0 = q.x, y0 = q.y, x1 = q.x + .08f, y1 = q.y + .08f, z0 = z, z1 = z + 2.1f, sx = "boards", sy = "boards", grime = false, noShadow = true });
                    if (r.Next() < .6f) Prop(R, pick(new[] { "crate", "barrel", "crate" }), e == Edge.X0 ? R.x0 + 1.7f : p + w / 2f, e == Edge.X0 ? p + w / 2f : R.y0 + 1.7f, z);
                    if (r.Next() < .4f) {
                        GenSprite s = Spr("lantern", e == Edge.X0 ? R.x0 + 1.8f : p + w / 2f, e == Edge.X0 ? p + w / 2f : R.y0 + 1.8f, z + 2.05f);
                        s.hang = true;
                    }
                }
            }
        }
        float cx = (R.x0 + R.x1) / 2f + rf(-2f, 2f), cy = (R.y0 + R.y1) / 2f + rf(-2f, 2f);
        Solid(R, new GenBox { x0 = cx - 1f, y0 = cy - .5f, x1 = cx + 1f, y1 = cy + .5f, z0 = z, z1 = z + .9f, top = "boards", sx = "boards", sy = "boards" });
        Prop(R, "crate", cx + .6f, cy + .9f, z);
        FrontLamps(R);
    }

    void Water(StretchRoom R) {
        float z = R.z;
        char ax = r.Next() < .5f ? 'x' : 'y';
        const int n = 2;
        const float w = 1.5f;
        float L0 = ax == 'x' ? R.x0 + 2f : R.y0 + 2f, L1 = ax == 'x' ? R.x1 - 2f : R.y1 - 2f;
        var chans = new List<(GRect rect, float c)>();
        for (int k = 0; k < n; k++) {
            float c = ax == 'x' ? R.y0 + (R.y1 - R.y0) * (k + 1) / (n + 1) : R.x0 + (R.x1 - R.x0) * (k + 1) / (n + 1);
            chans.Add((ax == 'x' ? new GRect(L0, c - w / 2f, L1, c + w / 2f) : new GRect(c - w / 2f, L0, c + w / 2f, L1), c));
        }
        var holes = chans.ConvertAll(ch => ch.rect);
        foreach (GRect p in Subtract(R.Rect, holes))
            Box(new GenBox { z0 = Bot, z1 = z, top = A.floor, sx = A.retain, sy = A.retain, grime = false, seed = R.index * 13 + 1, room = R.index }.At(p));
        foreach (var (rect, c) in chans) {
            Box(new GenBox { z0 = Bot, z1 = z - .45f, top = "pool", sx = "riser", sy = "riser", grime = false, pool = true }.At(rect));
            R.low.Add(rect);
            foreach (float t in new[] { .3f, .7f }) {
                float p = L0 + (L1 - L0) * t + rf(-1f, 1f);
                GRect br = ax == 'x' ? new GRect(p - .8f, c - w / 2f - .25f, p + .8f, c + w / 2f + .25f) : new GRect(c - w / 2f - .25f, p - .8f, c + w / 2f + .25f, p + .8f);
                Box(new GenBox { z0 = z - .15f, z1 = z + .12f, top = "boards", sx = "boards", sy = "boards", grime = false }.At(br));
                R.bridges.Add(br);
            }
            for (int q = 0; q < 3; q++) {
                float p = rf(L0 + 1f, L1 - 1f);
                Bush(ax == 'x' ? p : c, ax == 'x' ? c : p, z - .45f, 6, 3, "leaf", ri(1, 99));
            }
        }
        Parapets(R);
        BackDress(R, .6f);
        R.waterAxis = ax;
        R.feature = "two channels, four footbridges";
    }

    void Rooftops(StretchRoom R) {
        float z = R.z, g = 1.1f;
        float mx = (R.x0 + R.x1) / 2f + rf(-1.5f, 1.5f), my = (R.y0 + R.y1) / 2f + rf(-1.5f, 1.5f);
        // keep the gaps between roofs clear of every opening, so each doorway lands on a roof
        for (int t = 0; t < 12; t++) {
            bool bad = false;
            foreach (Opening o in R.open) {
                bool alongY = Edges.AlongY(o.edge);
                if (alongY ? (o.a0 - 1.2f < my + g && o.a1 + 1.2f > my - g) : (o.a0 - 1.2f < mx + g && o.a1 + 1.2f > mx - g)) { bad = true; break; }
            }
            if (!bad) break;
            mx = rf(R.x0 + 3f, R.x1 - 3f);
            my = rf(R.y0 + 3f, R.y1 - 3f);
        }
        var parts = new[] {
            new GRect(R.x0, R.y0, mx - g / 2f, my - g / 2f), new GRect(mx + g / 2f, R.y0, R.x1, my - g / 2f),
            new GRect(R.x0, my + g / 2f, mx - g / 2f, R.y1), new GRect(mx + g / 2f, my + g / 2f, R.x1, R.y1),
        };
        var hs = new List<float> { 0f, .6f, .6f, 1.2f };
        for (int i = hs.Count - 1; i > 0; i--) { int j = (int)(r.Next() * (i + 1)); (hs[i], hs[j]) = (hs[j], hs[i]); }
        R.roofs = new List<HeightRect>();
        // the pit between roofs
        Box(new GenBox { x0 = R.x0, y0 = R.y0, x1 = R.x1, y1 = R.y1, z0 = Bot, z1 = z - 4f, top = "roofTar", sx = A.retain, sy = A.retain });
        for (int k = 0; k < 4; k++) {
            GRect p = parts[k];
            bool keepEntry = false;
            foreach (Opening o in R.open) {
                Vector2 e = EdgeAt(R, o.edge, (o.a0 + o.a1) / 2f, .5f);
                if (p.Contains(e.x, e.y)) { keepEntry = true; break; }
            }
            float zz = keepEntry ? z : z + hs[k];
            Box(new GenBox { z0 = Bot, z1 = zz, top = "roofTar", sx = pick(A.facades), sy = pick(A.facades), wins = .3f, lit = R.lit, grime = false, room = R.index }.At(p));
            R.roofs.Add(new HeightRect { rect = p, z = zz });
        }
        List<HeightRect> roofs = R.roofs;
        R.floor = (x, y) => {
            foreach (HeightRect q in roofs)
                if (q.rect.Contains(x, y)) return q.z;
            return z - 4f;
        };
        // planks across the gaps, each in the middle of the edge the two roofs share, so every roof is reached
        R.planks = new List<HeightRect>();
        float top = (R.y0 + my - g / 2f) / 2f, bottom = (my + g / 2f + R.y1) / 2f, left = (R.x0 + mx - g / 2f) / 2f, right = (mx + g / 2f + R.x1) / 2f;
        foreach (GRect q in new[] {
            new GRect(mx - g / 2f - .1f, top - .6f, mx + g / 2f + .1f, top + .6f), new GRect(mx - g / 2f - .1f, bottom - .6f, mx + g / 2f + .1f, bottom + .6f),
            new GRect(left - .6f, my - g / 2f - .1f, left + .6f, my + g / 2f + .1f), new GRect(right - .6f, my - g / 2f - .1f, right + .6f, my + g / 2f + .1f) }) {
            Box(new GenBox { z0 = z + .45f, z1 = z + .6f, top = "boards", sx = "boards", sy = "boards", grime = false }.At(q));
            R.planks.Add(new HeightRect { rect = q, z = z + .6f });
        }
        // an AC unit on most roofs, clear of the planks and the doorways
        foreach (HeightRect roof in R.roofs) {
            if (r.Next() >= .7f) continue;
            GRect p = roof.rect;
            float axx = rf(p.x0 + 1f, p.x1 - 2f), ayy = rf(p.y0 + 1f, p.y1 - 2f);
            var unit = new GRect(axx, ayy, axx + .9f, ayy + .6f);
            if (NearOpen(R, axx, ayy, 2f) || R.planks.Exists(k => k.rect.Overlaps(unit, 1.4f))) continue;
            Solid(R, new GenBox { z0 = roof.z, z1 = roof.z + .6f, top = "stoneTop", sx = "ac", sy = "plaster" }.At(unit));
        }
        R.feature = "four roofs";
        Parapets(R, .5f);
        Wire(new Vector3(R.x0 + .5f, R.y0 + .5f, z + 3f), new Vector3(R.x0 + .5f, R.y1 - 1f, z + 2.6f), .5f);
    }

    void Ledge(StretchRoom R) {
        char ax = R.axis;
        const int n = 3;
        float rise = R.rise / (n - 1) * 2f / 3f, L0 = ax == 'x' ? R.x1 : R.y1, span = ax == 'x' ? R.x1 - R.x0 : R.y1 - R.y0, seg = span / n, z = R.z;
        // segments climb toward the back (-axis); each starts with three steps
        R.segs = new List<Seg>();
        for (int k = 0; k < n; k++) {
            float a = L0 - seg * (k + 1), b = L0 - seg * k, zz = z + rise * k;
            R.segs.Add(new Seg(a, b, zz));
            float b2 = k > 0 ? b - 1.35f : b;   // the steps up from the segment below take its first 1.35 m
            Box(new GenBox { z0 = Bot, z1 = zz, top = A.floor, sx = A.retain, sy = A.retain, grime = false, seed = R.index * 7 + k, room = R.index }
                .At(ax == 'x' ? new GRect(a, R.y0, b2, R.y1) : new GRect(R.x0, a, R.x1, b2)));
            if (k > 0) {
                for (int s = 0; s < 3; s++) {
                    float p = b - (s + 1) * .45f;
                    Box(new GenBox { z0 = Bot, z1 = z + rise * (k - 1) + rise * (s + 1) / 3f, top = A.trim, sx = "riser", sy = "riser", grime = false }
                        .At(ax == 'x' ? new GRect(p, R.y0, p + .45f, R.y1) : new GRect(R.x0, p, R.x1, p + .45f)));
                }
            }
        }
        List<Seg> segs = R.segs;
        R.floor = (x, y) => {
            float u = ax == 'x' ? x : y;
            foreach (Seg s in segs)
                if (u >= s.a - .01f && u <= s.b + .01f) return s.z;
            return z;
        };
        R.zTop = z + rise * (n - 1);
        // the wall on the back side, low parapet on the camera side
        Edge back = ax == 'x' ? Edge.Y0 : Edge.X0, front = ax == 'x' ? Edge.Y1 : Edge.X1;
        foreach (Seg s in R.segs) {
            float cap = R.wallCap != null ? R.wallCap(back) : 6f, h = Mathf.Min(5.5f, cap);
            bool blocked = false;
            foreach (Opening o in OpenOn(R, back)) {
                if (o.a1 > s.a && o.a0 < s.b) { blocked = true; break; }
            }
            if (h > 1.2f && !blocked)
                Box(new GenBox { z0 = s.z - .1f, z1 = s.z + h, top = A.trim, sx = pick(A.facades), sy = pick(A.facades), wins = .35f, lit = R.lit, vines = .6f }
                    .At(ax == 'x' ? new GRect(s.a, R.y0 - .8f, s.b, R.y0) : new GRect(R.x0 - .8f, s.a, R.x0, s.b)));
        }
        Parapets(R, .6f, new[] { front });
        foreach (Seg s in R.segs) {
            float p = (s.a + s.b) / 2f + rf(-1f, 1f);
            Vector2 at = ax == 'x' ? new Vector2(p, R.y0 + .6f) : new Vector2(R.x0 + .6f, p);
            if (r.Next() < .7f) Bush(at.x, at.y, s.z, 12, 6, A.bush, ri(1, 99));
            else Lamp(R, at.x, at.y, s.z, R.lampsLit);
        }
    }

    void Stairhall(StretchRoom R) {
        char ax = R.axis;
        float z = R.z, L0 = ax == 'x' ? R.x1 : R.y1, span = ax == 'x' ? R.x1 - R.x0 : R.y1 - R.y0;
        const float land = 3.2f;
        const int nFl = 2;
        float flRun = (span - land * (nFl + 1)) / nFl;
        int steps = Mathf.Max(4, Mathf.FloorToInt(flRun / .55f));
        float riseFl = R.rise / nFl, u = L0, zz = z;
        R.segs = new List<Seg>();
        for (int f = 0; f <= nFl; f++) {
            float a = u - land;
            Box(new GenBox { z0 = Bot, z1 = zz, top = f % 2 == 1 ? A.trim : A.floor, sx = A.retain, sy = A.retain, grime = false, room = R.index }
                .At(ax == 'x' ? new GRect(a, R.y0, u, R.y1) : new GRect(R.x0, a, R.x1, u)));
            R.segs.Add(new Seg(a, u, zz));
            u = a;
            if (f < nFl) {
                float run = flRun / steps;
                for (int s = 0; s < steps; s++) {
                    float b = u - run * s, a2 = b - run;
                    Box(new GenBox { z0 = Bot, z1 = zz + riseFl * (s + 1) / steps, top = A.trim, sx = "riser", sy = "riser", grime = false }
                        .At(ax == 'x' ? new GRect(a2, R.y0, b, R.y1) : new GRect(R.x0, a2, R.x1, b)));
                }
                R.segs.Add(new Seg(u - flRun, u, float.NaN));
                u -= flRun;
                zz += riseFl;
            }
        }
        List<Seg> segs = R.segs;
        R.floor = (x, y) => {
            float q = ax == 'x' ? x : y;
            foreach (Seg s in segs)
                if (q >= s.a - .01f && q <= s.b + .01f) return s.Flight ? (float?)null : s.z;
            return z;
        };
        R.zTop = z + R.rise;
        // balustrades: low on the camera side, broken on landings for planters
        foreach (Seg s in R.segs) {
            if (s.Flight) continue;
            GRect pb = ax == 'x' ? new GRect(s.a, R.y1 - .3f, s.b, R.y1) : new GRect(R.x1 - .3f, s.a, R.x1, s.b);
            Box(new GenBox { z0 = s.z - .1f, z1 = s.z + .6f, top = A.trim, sx = A.parapet, sy = A.parapet, grime = false }.At(pb));
            R.obs.Add(new Blocker(pb, BlockKind.Low));
            float p = (s.a + s.b) / 2f;
            Vector2 at = ax == 'x' ? new Vector2(p, R.y0 + .7f) : new Vector2(R.x0 + .7f, p);
            Solid(R, new GenBox { x0 = at.x - .6f, y0 = at.y - .6f, x1 = at.x + .6f, y1 = at.y + .6f, z0 = s.z, z1 = s.z + .5f, top = "soil", sx = A.trim, sy = A.trim });
            Bush(at.x, at.y, s.z + .5f, 14, 7, A.bush, ri(1, 99));
        }
    }

    void Bridge(StretchRoom R) {
        char ax = R.axis;
        float z = R.z;
        Box(new GenBox { x0 = R.x0, y0 = R.y0, x1 = R.x1, y1 = R.y1, z0 = z - 1.1f, z1 = z, top = area == "concert" ? "stoneTop" : "boards", sx = A.retain, sy = A.retain, grime = false, room = R.index });
        float L0 = ax == 'x' ? R.x0 : R.y0, L1 = ax == 'x' ? R.x1 : R.y1;
        foreach (float t in new[] { .33f, .67f }) {
            float p = L0 + (L1 - L0) * t;
            Box(new GenBox { z0 = Bot, z1 = z - 1.1f, sx = A.retain, sy = A.retain, top = A.trim }
                .At(ax == 'x' ? new GRect(p - .7f, R.y0 + .6f, p + .7f, R.y1 - .6f) : new GRect(R.x0 + .6f, p - .7f, R.x1 - .6f, p + .7f)));
        }
        Edge[] sides = ax == 'x' ? new[] { Edge.Y0, Edge.Y1 } : new[] { Edge.X0, Edge.X1 };
        Parapets(R, .65f, sides);
        foreach (Edge e in sides) {
            for (float p = L0 + 3f; p < L1 - 2f; p += 6f) {
                Vector2 at = EdgeAt(R, e, p, .15f);
                Lamp(R, at.x, at.y, z + .65f, R.lampsLit);
            }
        }
        R.voidBelow = true;
    }

    void Overlook(StretchRoom R) {
        Terrain(R);
        Edge back = R.open.Exists(o => o.edge == Edge.X0) ? Edge.Y0 : Edge.X0;
        Parapets(R, .6f, new[] { Edge.X1, Edge.Y1, back });
        R.view = back;
        var (ra, rb) = EdgeRange(R, back);
        Vector2 t = EdgeAt(R, back, (ra + rb) / 2f, .9f);
        Prop(R, "telescope", t.x, t.y, R.z);
        foreach (float d in new[] { -3f, 3f }) {
            Vector2 b = back == Edge.X0 ? new Vector2(t.x + 1.6f, t.y + d) : new Vector2(t.x + d, t.y + 1.6f);
            Spr("bench", b.x, b.y, R.z);
            R.obs.Add(new Blocker(new GRect(b.x - .7f, b.y - .3f, b.x + .7f, b.y + .3f), BlockKind.Low));
        }
        BackDress(R, .5f);
    }

    void Buskers(StretchRoom R) {
        Terrain(R);
        Parapets(R);
        FrontLamps(R);
        float z = R.z;
        Edge e = OpenOn(R, Edge.X0).Count > 0 ? Edge.Y0 : Edge.X0;
        var (a, b) = EdgeRange(R, e);
        float m = (a + b) / 2f;
        GRect stage = e == Edge.Y0 ? new GRect(m - 2.4f, R.y0 + .2f, m + 2.4f, R.y0 + 2.8f) : new GRect(R.x0 + .2f, m - 2.4f, R.x0 + 2.8f, m + 2.4f);
        Solid(R, new GenBox { z0 = z - .1f, z1 = z + .35f, top = "boards", sx = "boards", sy = "boards" }.At(stage));
        GRect pi = e == Edge.Y0 ? new GRect(m - .9f, R.y0 + .3f, m + .9f, R.y0 + .9f) : new GRect(R.x0 + .3f, m - .9f, R.x0 + .9f, m + .9f);
        Box(new GenBox { z0 = z + .35f, z1 = z + 1.65f, top = "lacquer", sx = e == Edge.Y0 ? "lacquer" : "pianoFront", sy = e == Edge.Y0 ? "pianoFront" : "lacquer" }.At(pi));
        void Sp(float dx, float dy, string k) => Prop(R, k, e == Edge.Y0 ? m + dx : R.x0 + 1.6f + dy, e == Edge.Y0 ? R.y0 + 1.6f + dy : m + dx, z + .35f);
        Sp(-1.6f, .6f, "stand");
        Sp(1.7f, .2f, "drum");
        Sp(1.2f, .9f, "stand");
        Sp(-2f, -.2f, "amp");
        Prop(R, "caseOpen", e == Edge.Y0 ? m - 1f : R.x0 + 4f, e == Edge.Y0 ? R.y0 + 4f : m - 1f, z);
        Decal(R, e == Edge.Y0 ? m + 3.5f : R.x0 + 5f, e == Edge.Y0 ? R.y0 + 5f : m + 3.5f, 1.4f, 1.2f, "chalk");
        BackDress(R, .4f);
        R.feature = "stage + piano";
        R.piano = new Vector2(pi.Cx, pi.Cy);
    }

    void Bandshell(StretchRoom R) {
        Terrain(R, area == "gardens" ? "gravel" : A.floor);
        Parapets(R);
        FrontLamps(R);
        float z = R.z;
        // the stage goes in a corner well clear of every doorway, the back corner if it can
        bool Clear(float x, float y) {
            foreach (Opening o in R.open) {
                Vector2 p = EdgeAt(R, o.edge, (o.a0 + o.a1) / 2f, 1f);
                if (p.x > x - 2.5f && p.x < x + 8f && p.y > y - 2.5f && p.y < y + 8f) return false;
            }
            return true;
        }
        Vector2 spot = new Vector2(R.x0 + .5f, R.y0 + .5f);
        foreach (Vector2 c in new[] { new Vector2(R.x0 + .5f, R.y0 + .5f), new Vector2(R.x1 - 6f, R.y0 + .5f), new Vector2(R.x0 + .5f, R.y1 - 6f), new Vector2(R.x1 - 6f, R.y1 - 6f) }) {
            if (Clear(c.x, c.y)) { spot = c; break; }
        }
        float cx = spot.x, cy = spot.y;
        Solid(R, new GenBox { x0 = cx, y0 = cy, x1 = cx + 5.5f, y1 = cy + 5.5f, z0 = z - .1f, z1 = z + .5f, top = "boards", sx = A.trim, sy = A.trim });
        // the shell: a ring of piers behind the stage
        for (int k = 0; k <= 8; k++) {
            float a = k / 8f * Mathf.PI / 2f, x = cx + Mathf.Cos(a) * 5.2f - .35f, y = cy + Mathf.Sin(a) * 5.2f - .35f, h = 3.8f + Mathf.Sin(k / 8f * Mathf.PI) * 1.2f;
            Solid(R, new GenBox { x0 = x - .35f, y0 = y - .35f, x1 = x + .35f, y1 = y + .35f, z0 = z, z1 = z + h, top = A.trim, sx = "plaster", sy = "plaster", grime = false });
        }
        Box(new GenBox { x0 = cx, y0 = cy, x1 = cx + .5f, y1 = cy + .5f, z0 = z, z1 = z + 5.4f, top = A.trim, sx = "plaster", sy = "plaster" });
        for (int s = 0; s < 2; s++) {
            for (int k = 0; k < 4; k++) {
                float x = s == 1 ? rf(R.x0 + 8f, R.x1 - 2f) : R.x1 - 2.2f - k * 1.1f, y = s == 1 ? R.y1 - 2.2f - k * 1.1f : rf(R.y0 + 8f, R.y1 - 2f);
                if (Free(R, x, y, .8f) && !NearOpen(R, x, y, 2f)) {
                    Spr("chairRow", x, y, z);
                    R.obs.Add(new Blocker(new GRect(x - .6f, y - .25f, x + .6f, y + .25f), BlockKind.Low));
                }
            }
        }
        Spr("harp", cx + 2f, cy + 2.2f, z + .5f);
        Spr("stand", cx + 3.2f, cy + 1.4f, z + .5f);
        R.feature = "shell stage";
    }

    void Melody(StretchRoom R) {
        Terrain(R, area == "concert" ? "marbleTile" : "paving");
        Parapets(R, .8f);
        float z = R.z;
        Edge e = OpenOn(R, Edge.X0).Count > 0 ? Edge.Y0 : Edge.X0;
        var (a, b) = EdgeRange(R, e);
        float m = (a + b) / 2f;
        GRect door = e == Edge.Y0 ? new GRect(m - 1.6f, R.y0 - .4f, m + 1.6f, R.y0 + .4f) : new GRect(R.x0 - .4f, m - 1.6f, R.x0 + .4f, m + 1.6f);
        Box(new GenBox { z0 = z, z1 = z + 4f, top = A.trim, sx = "staveStone", sy = "staveStone" }.At(door));
        R.obs.Add(new Blocker(door, BlockKind.Tall));
        foreach (int s in new[] { -1, 1 }) {
            float c = m + s * 2.2f;
            GRect col = e == Edge.Y0 ? new GRect(c - .4f, R.y0 - .4f, c + .4f, R.y0 + .5f) : new GRect(R.x0 - .4f, c - .4f, R.x0 + .5f, c + .4f);
            Box(new GenBox { z0 = z, z1 = z + 4.8f, top = A.trim, sx = "column", sy = "column" }.At(col));
            R.obs.Add(new Blocker(col, BlockKind.Tall));
        }
        Vector2 pp = EdgeAt(R, e, m, 3.2f);
        Prop(R, "pedestal", pp.x, pp.y, z);
        Light(pp.x, pp.y, z + 1.2f, Jade, .9f, 1.6f);
        R.feature = "etched door";
        BackDress(R, .2f);
    }

    void Safe(StretchRoom R) {
        float z = R.z;
        string kind = area == "low" ? "Recording studio" : area == "terraces" ? "Record shop" : area == "gardens" ? "Glasshouse" : "Luthier";
        R.feature = kind;
        Box(new GenBox { x0 = R.x0, y0 = R.y0, x1 = R.x1, y1 = R.y1, z0 = Bot, z1 = z, top = area == "gardens" ? "paving" : "boards", sx = A.retain, sy = A.retain, grime = false, room = R.index });
        Decal(R, (R.x0 + R.x1) / 2f, (R.y0 + R.y1) / 2f, (R.x1 - R.x0) * .5f, (R.y1 - R.y0) * .5f, area == "gardens" ? "lawn" : "rug");
        string wt = area == "low" ? "foam" : area == "terraces" ? "records" : area == "gardens" ? "glass" : "timber";
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, .2f)) {
                const float h = 3.6f;
                if (e == Edge.X0) Box(new GenBox { x0 = R.x0, y0 = a, x1 = R.x0 + .4f, y1 = b, z0 = z, z1 = z + h, top = A.trim, sx = wt, sy = "plasterWarm" });
                else Box(new GenBox { x0 = a, y0 = R.y0, x1 = b, y1 = R.y0 + .4f, z0 = z, z1 = z + h, top = A.trim, sx = "plasterWarm", sy = wt });
                R.obs.Add(new Blocker(e == Edge.X0 ? new GRect(R.x0, a, R.x0 + .45f, b) : new GRect(a, R.y0, b, R.y0 + .45f), BlockKind.Tall));
            }
        }
        foreach (var (x, y, k) in new[] { (R.x0 + .7f, R.y1 - 1.5f, "pot"), (R.x1 - 1.4f, R.y0 + .8f, "speakers"), (R.x1 - 2.4f, R.y1 - 1.4f, "bench") })
            Prop(R, area == "gardens" && k == "speakers" ? "pot" : k, x, y, z);
        Parapets(R, .45f);
        float bx = R.x0 + 1.4f, by = R.y0 + 1.4f;
        Solid(R, new GenBox { x0 = bx, y0 = by + 2f, x1 = bx + 1f, y1 = by + 4.2f, z0 = z, z1 = z + 1f, top = "modules", sx = "modules", sy = "boards" });
        Light(bx + .5f, by + 3f, z + 1.8f, Jade, .7f, 1.6f);
        if (area == "low") {
            Solid(R, new GenBox { x0 = bx + 2.5f, y0 = by, x1 = bx + 5f, y1 = by + 1f, z0 = z, z1 = z + .95f, top = "modules", sx = "boards", sy = "modules" });
            Solid(R, new GenBox { x0 = bx + 5.4f, y0 = by - .9f, x1 = bx + 6.3f, y1 = by - .1f, z0 = z, z1 = z + 1.6f, top = "stoneTop", sx = "speaker", sy = "speaker" });
            Prop(R, "couch", bx + 4f, by + 5.5f, z);
        } else if (area == "terraces") {
            for (int k = 0; k < 3; k++)
                Solid(R, new GenBox { x0 = bx + 2.5f + k * 2f, y0 = by + 2.5f, x1 = bx + 3.3f + k * 2f, y1 = by + 4.5f, z0 = z, z1 = z + 1.3f, top = "boards", sx = "records", sy = "records" });
            Prop(R, "turntable", bx + 6f, by + .2f, z);
        } else if (area == "gardens") {
            for (int k = 0; k < 5; k++) Bush(rf(R.x0 + 2f, R.x1 - 2f), rf(R.y0 + 2f, R.y1 - 2f), z, 16, 9, "leaf", k + 5);
            Tree(R.x0 + 2.5f, R.y0 + 6f, z, 40, 50, "leaf");
        } else {
            Solid(R, new GenBox { x0 = bx + 2.5f, y0 = by, x1 = bx + 5.5f, y1 = by + 1.1f, z0 = z, z1 = z + .95f, top = "boards", sx = "boards", sy = "boards" });
            Prop(R, "harp", bx + 6.5f, by + .4f, z);
            GenSprite g = Spr("guitarH", bx + 3.5f, by - .1f, z + 2.6f);
            g.hang = true;
        }
        foreach (var (x, y) in new[] { (R.x0 + 3f, R.y0 + 3f), (R.x1 - 3f, R.y0 + 4f), (R.x0 + 4f, R.y1 - 3f) })
            Light(x, y, z + 2.4f, Warm, 1.5f, 2.6f);
        R.warm = true;
    }

    void Grand(StretchRoom R) {
        Terrain(R);
        Parapets(R);
        Kit(R, "tram");
        Kits(R, 2);
        BackDress(R, .7f);
        FrontLamps(R);
        FloorDress(R);
        WornPath(R);
        float cx = (R.x0 + R.x1) / 2f, cy = (R.y0 + R.y1) / 2f;
        Decal(R, cx, cy, 10f, 10f, "mosaic");
        Fountain(R, cx, cy, 4.5f);
        foreach (var (dx, dy) in new[] { (-7f, -7f), (7f, -7f), (-7f, 7f), (7f, 7f) }) {
            float x = cx + dx, y = cy + dy;
            if (!Free(R, x, y, 1.2f) || NearOpen(R, x, y, 3f)) continue;
            Solid(R, new GenBox { x0 = x - .9f, y0 = y - .9f, x1 = x + .9f, y1 = y + .9f, z0 = R.z, z1 = R.z + .5f, top = "soil", sx = A.trim, sy = A.trim });
            Tree(x, y, R.z + .5f, 46, 56, A.tree);
        }
        var ct = new GRect(R.x0 + .3f, R.y0 + .3f, R.x0 + 2.6f, R.y0 + 2.6f);
        if (!NearOpen(R, R.x0 + 1.4f, R.y0 + 1.4f, 3f) && !R.notch.HasValue) {
            Box(new GenBox { z0 = R.z, z1 = R.z + Mathf.Max(3f, Mathf.Min(9f, R.wallCap != null ? R.wallCap(Edge.X0) : 9f)), top = A.trim, sx = "clock", sy = "clock", grime = false }.At(ct));
            R.obs.Add(new Blocker(ct, BlockKind.Tall));
        }
        R.feature = (R.feature.Length > 0 ? R.feature + ", " : "") + "fountain, clock tower base";
    }

    void AlleyRoom(StretchRoom R) {
        Terrain(R);
        float z = R.z;
        char ax = R.axis;
        BackWalls(R, .6f, .3f, .45f, true);
        Parapets(R, .7f);
        float L0 = ax == 'x' ? R.x0 : R.y0, L1 = ax == 'x' ? R.x1 : R.y1;
        for (float p = L0 + 1.5f; p < L1 - 1f; p += rf(2.5f, 4f)) {
            Vector2 at = ax == 'x' ? new Vector2(p, R.y0 + .9f) : new Vector2(R.x0 + .9f, p);
            if (NearOpen(R, at.x, at.y, 1.5f)) continue;
            float k = r.Next();
            if (k < .3f) Lamp(R, at.x, at.y, z, R.lampsLit);
            else if (k < .7f) Prop(R, pick(A.props), at.x, at.y, z);
            else Prop(R, "pot", at.x, at.y, z);
        }
        Vector2 w0 = ax == 'x' ? new Vector2(L0 + 2f, R.y0 + .3f) : new Vector2(R.x0 + .3f, L0 + 2f);
        Vector2 w1 = ax == 'x' ? new Vector2(L1 - 2f, R.y1 - .3f) : new Vector2(R.x1 - .3f, L1 - 2f);
        Wire(new Vector3(w0.x, w0.y, z + 4.2f), new Vector3(w1.x, w1.y, z + 3.6f), .3f);
        R.feature = "shopfronts close on one side";
    }

    void Club(StretchRoom R) {
        float z = R.z;
        IndoorShell(R, "boards", "wainscot", 3.8f);
        GRect? st0 = CornerSpot(R, 4.2f, 3.2f);
        if (st0.HasValue) {
            GRect s = st0.Value;
            Solid(R, new GenBox { z0 = z - .1f, z1 = z + .4f, top = "boards", sx = "boards", sy = "boards" }.At(s));
            Box(new GenBox { x0 = s.x0 + .3f, y0 = s.y0 + .2f, x1 = s.x0 + 1.9f, y1 = s.y0 + .8f, z0 = z + .4f, z1 = z + 1.6f, top = "lacquer", sx = "lacquer", sy = "lacquer" });
            Spr("stand", s.x0 + 2.8f, s.y0 + 1.8f, z + .4f);
            Spr("amp", s.x1 - .6f, s.y0 + .6f, z + .4f);
        }
        GRect? bar = BackRun(R, Edge.Y0, 5f, .8f);
        if (bar.HasValue) Solid(R, new GenBox { z0 = z, z1 = z + 1f, top = "boards", sx = "boards", sy = "brass" }.At(bar.Value));
        for (int k = 0; k < 5; k++) {
            float x = rf(R.x0 + 3f, R.x1 - 3f), y = rf(R.y0 + 3f, R.y1 - 3f);
            if (Free(R, x, y, 1f) && !NearOpen(R, x, y, 2f)) {
                Spr("table", x, y, z);
                Spr("chair", x + .5f, y + .4f, z);
                R.obs.Add(new Blocker(new GRect(x - .3f, y - .3f, x + .3f, y + .3f), BlockKind.Low));
            }
        }
        R.feature = "stage, bar, tables";
    }

    void Shop(StretchRoom R) {
        float z = R.z;
        IndoorShell(R, "boards", "shelvesWall", 3.6f);
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            GRect? run = BackRun(R, e, 4f, .8f);
            if (run.HasValue) Solid(R, new GenBox { z0 = z, z1 = z + 1f, top = "boards", sx = "boards", sy = "boards" }.At(run.Value));
        }
        float cx = (R.x0 + R.x1) / 2f, cy = (R.y0 + R.y1) / 2f;
        if (!NearOpen(R, cx, cy, 3f))
            Solid(R, new GenBox { x0 = cx - 1.4f, y0 = cy - .5f, x1 = cx + 1.4f, y1 = cy + .5f, z0 = z, z1 = z + 1.4f, top = "boards", sx = "shelvesWall", sy = "shelvesWall" });
        for (int k = 0; k < 3; k++) {
            float x = rf(R.x0 + 1f, R.x1 - 1f), y = R.y1 - 1.2f;
            if (Free(R, x, y, .6f)) Prop(R, pick(new[] { "crate", "crate", "barrel", "pot" }), x, y, z);
        }
        R.feature = "shelves, a counter, crates";
    }

    void Hall(StretchRoom R) {
        float z = R.z;
        IndoorShell(R, "boards", "winIn", 5f);
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            GRect? run = BackRun(R, e, 6f, .6f);
            if (!run.HasValue) continue;
            for (int q = 0; q < 6; q++)
                Spr("chair", e == Edge.X0 ? run.Value.x0 + .3f : run.Value.x0 + q + .5f, e == Edge.X0 ? run.Value.y0 + q + .5f : run.Value.y0 + .3f, z);
            R.obs.Add(new Blocker(run.Value, BlockKind.Low));
        }
        GRect? s = CornerSpot(R, 2.2f, 1.2f);
        if (s.HasValue) Solid(R, new GenBox { z0 = z, z1 = z + 1.3f, top = "lacquer", sx = "lacquer", sy = "lacquer" }.At(s.Value));
        R.feature = "chairs along the walls, an upright piano";
    }

    void Concourse(StretchRoom R) {
        float z = R.z;
        IndoorShell(R, "marbleTile", "winIn", 6f);
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            foreach (var (a, b) in FreeSegs(R, e, 1f)) {
                for (float p = a + 2f; p < b - 1f; p += 5f) {
                    Vector2 at = EdgeAt(R, e, p, .9f);
                    Solid(R, new GenBox { x0 = at.x - .35f, y0 = at.y - .35f, x1 = at.x + .35f, y1 = at.y + .35f, z0 = z, z1 = z + 6f, top = A.trim, sx = "column", sy = "column" });
                }
            }
        }
        GRect? bd = BackRun(R, Edge.X0, 4f, .3f);
        if (bd.HasValue) Box(new GenBox { z0 = z + 2.6f, z1 = z + 4f, sx = "board", sy = "board", top = "stoneTop", noShadow = true }.At(bd.Value));
        for (int k = 0; k < 4; k++) {
            float x = rf(R.x0 + 3f, R.x1 - 3f), y = R.y1 - 2f;
            if (Free(R, x, y, 1f)) {
                Spr("bench", x, y, z);
                R.obs.Add(new Blocker(new GRect(x - .7f, y - .3f, x + .7f, y + .3f), BlockKind.Low));
            }
        }
        R.feature = "departure board, pillars along the walls";
    }

    void Glasshouse(StretchRoom R) {
        float z = R.z;
        IndoorShell(R, "gravel", "glass", 4.4f, false);
        foreach (Edge e in new[] { Edge.X0, Edge.Y0 }) {
            GRect? run = BackRun(R, e, 6f, 1.6f);
            if (!run.HasValue) continue;
            Solid(R, new GenBox { z0 = z, z1 = z + .45f, top = "flowerbed", sx = "hedge", sy = "hedge" }.At(run.Value));
            Tree(run.Value.Cx, run.Value.Cy, z + .45f, 50, 60, "leaf");
        }
        GRect? s = CornerSpot(R, 2.2f, 1.2f);
        if (s.HasValue) Solid(R, new GenBox { z0 = z, z1 = z + 1.3f, top = "lacquer", sx = "lacquer", sy = "lacquer" }.At(s.Value));
        R.feature = "planting beds, a piano among the palms";
    }

    void Arcade(StretchRoom R) {
        float z = R.z;
        char ax = R.axis;
        IndoorShell(R, "marbleTile", "shopIn", 4.2f);
        float L0 = ax == 'x' ? R.x0 : R.y0, L1 = ax == 'x' ? R.x1 : R.y1, mid = ax == 'x' ? (R.y0 + R.y1) / 2f : (R.x0 + R.x1) / 2f;
        for (float p = L0 + 3f; p < L1 - 2f; p += rf(4f, 5.5f)) {
            Vector2 at = ax == 'x' ? new Vector2(p, mid + .6f) : new Vector2(mid + .6f, p);
            if (NearOpen(R, at.x, at.y, 2f)) continue;
            if (r.Next() < .5f) {
                Spr("bench", at.x, at.y, z);
                R.obs.Add(new Blocker(new GRect(at.x - .7f, at.y - .3f, at.x + .7f, at.y + .3f), BlockKind.Low));
            } else {
                Solid(R, new GenBox { x0 = at.x - .5f, y0 = at.y - .5f, x1 = at.x + .5f, y1 = at.y + .5f, z0 = z, z1 = z + .5f, top = "soil", sx = "stoneTop", sy = "stoneTop" });
                Bush(at.x, at.y, z + .5f, 12, 7, "leaf", ri(1, 99));
            }
        }
        R.feature = "shop windows, benches, planters";
    }

    void Stairwell(StretchRoom R) {
        char ax = R.axis;
        float z = R.z, L0 = ax == 'x' ? R.x1 : R.y1, span = ax == 'x' ? R.x1 - R.x0 : R.y1 - R.y0;
        const float land = 3f;
        float flRun = span - land * 2f;
        int steps = Mathf.Max(5, Mathf.RoundToInt(R.rise / .3f));
        float run = flRun / steps;
        R.segs = new List<Seg> { new Seg(L0 - land, L0, z), new Seg(L0 - land - flRun, L0 - land, float.NaN), new Seg(L0 - span, L0 - land - flRun, z + R.rise) };
        foreach (Seg s in new[] { R.segs[0], R.segs[2] })
            Box(new GenBox { z0 = Bot, z1 = s.z, top = "tileFloor", sx = A.retain, sy = A.retain, grime = false, room = R.index }
                .At(ax == 'x' ? new GRect(s.a, R.y0, s.b, R.y1) : new GRect(R.x0, s.a, R.x1, s.b)));
        for (int k = 0; k < steps; k++) {
            float b = L0 - land - run * k, a = b - run;
            Box(new GenBox { z0 = Bot, z1 = z + R.rise * (k + 1) / steps, top = "stoneTop", sx = "riser", sy = "riser", grime = false }
                .At(ax == 'x' ? new GRect(a, R.y0, b, R.y1) : new GRect(R.x0, a, R.x1, b)));
        }
        List<Seg> segs = R.segs;
        float rise = R.rise;
        R.zTop = z + R.rise;
        Func<float, float, float?> keep = (x, y) => {
            float q = ax == 'x' ? x : y;
            if (q >= segs[0].a) return z;
            if (q <= segs[2].b) return z + rise;
            return null;
        };
        R.floor = null;
        IndoorShell(R, null, "tileWall", 3.6f + R.rise, true, true);
        R.floor = keep;
        R.feature = "one flight and a landing";
    }

    void Backrooms(StretchRoom R) {
        float z = R.z;
        IndoorShell(R, "boards", "brickIn", 3.4f);
        char ax = r.Next() < .5f ? 'x' : 'y';
        for (int k = 1; k < 3; k++) {
            float p = (ax == 'x' ? R.x0 : R.y0) + (ax == 'x' ? R.x1 - R.x0 : R.y1 - R.y0) * k / 3f;
            float len = (ax == 'x' ? R.y1 - R.y0 : R.x1 - R.x0) * rf(.45f, .6f);
            float from = k % 2 == 1 ? (ax == 'x' ? R.y0 : R.x0) + .4f : (ax == 'x' ? R.y1 : R.x1) - .4f - len;
            GRect wall = ax == 'x' ? new GRect(p - .15f, from, p + .15f, from + len) : new GRect(from, p - .15f, from + len, p + .15f);
            bool near = false;
            foreach (Opening o in R.open) {
                Vector2 q = EdgeAt(R, o.edge, (o.a0 + o.a1) / 2f, .5f);
                if (q.x > wall.x0 - 2f && q.x < wall.x1 + 2f && q.y > wall.y0 - 2f && q.y < wall.y1 + 2f) { near = true; break; }
            }
            if (near) continue;
            Solid(R, new GenBox { z0 = z, z1 = z + 2.3f, top = A.trim, sx = "brickIn", sy = "brickIn" }.At(wall));
        }
        for (int k = 0; k < 5; k++) {
            float x = rf(R.x0 + 1f, R.x1 - 1f), y = rf(R.y0 + 1f, R.y1 - 1f);
            if (Free(R, x, y, .8f) && !NearOpen(R, x, y, 2f)) {
                Spr(pick(new[] { "crate", "barrel", "crate" }), x, y, z);
                R.obs.Add(new Blocker(new GRect(x - .4f, y - .4f, x + .4f, y + .4f), BlockKind.Low));
            }
        }
        GRect? sh = BackRun(R, Edge.X0, 4f, .6f);
        if (sh.HasValue) Solid(R, new GenBox { z0 = z, z1 = z + 2f, top = "boards", sx = "shelvesWall", sy = "shelvesWall" }.At(sh.Value));
        R.feature = "partitions, shelves, crates";
    }

    void Reward(StretchRoom R) {
        Terrain(R, A.trim);
        Parapets(R);
        float cx = (R.x0 + R.x1) / 2f, cy = (R.y0 + R.y1) / 2f;
        Decal(R, cx, cy, 3.2f, 3.2f, "mosaic");
        Spr("pedestal", cx, cy, R.z);
        Light(cx, cy, R.z + 1.3f, Jade, 1.1f, 1.8f);
        R.obs.Add(new Blocker(new GRect(cx - .5f, cy - .5f, cx + .5f, cy + .5f), BlockKind.Low));
        foreach (var (x, y) in new[] { (R.x0 + 1.3f, R.y0 + 1.3f), (R.x1 - 1.3f, R.y0 + 1.3f) }) {
            if (NearOpen(R, x, y, 1.8f)) continue;
            Solid(R, new GenBox { x0 = x - .8f, y0 = y - .8f, x1 = x + .8f, y1 = y + .8f, z0 = R.z, z1 = R.z + .5f, top = "soil", sx = A.trim, sy = A.trim });
            Tree(x, y, R.z + .5f, 40, 50, A.tree);
        }
        Spr("bench", cx + 2f, R.y1 - 1.2f, R.z);
        Lamp(R, R.x1 - .8f, R.y1 - .8f, R.z, true);
        R.feature = "plinth, bench, two trees";
    }

    void Miniboss(StretchRoom R) {
        Terrain(R);
        Parapets(R);
        Kit(R, area == "gardens" ? "rehearsal" : "tram");
        Kit(R, "cafe");
        FrontLamps(R);
        BackDress(R, .7f);
        FloorDress(R);
        WornPath(R);
        float cx = (R.x0 + R.x1) / 2f, cy = (R.y0 + R.y1) / 2f;
        for (int k = 0; k < 8; k++) {
            float a = k / 8f * Mathf.PI * 2f + .39f, x = cx + Mathf.Cos(a) * 7.2f, y = cy + Mathf.Sin(a) * 7.2f;
            if (NearOpen(R, x, y, 3f)) continue;
            Solid(R, new GenBox { x0 = x - .8f, y0 = y - .8f, x1 = x + .8f, y1 = y + .8f, z0 = R.z, z1 = R.z + .5f, top = "soil", sx = A.trim, sy = A.trim });
            Bush(x, y, R.z + .5f, 14, 6, A.bush, k);
        }
        Decal(R, cx, cy, 5f, 5f, "stoneTop");
    }

    void Amphi(StretchRoom R) {
        float z = R.z;
        Box(new GenBox { x0 = R.x0, y0 = R.y0, x1 = R.x1, y1 = R.y1, z0 = Bot, z1 = z, top = "marbleTile", sx = A.retain, sy = A.retain, grime = false, room = R.index });
        // tiers rise toward the back corner in quarter rings; the floor between is the arena
        float cx = R.x0 + 1f, cy = R.y0 + 1f;
        for (int t = 0; t < 5; t++) {
            float r0 = 11f + t * 1.6f, h = (t + 1) * .55f;
            for (int k = 0; k < 12; k++) {
                float a0 = k / 12f * Mathf.PI / 2f, a1 = (k + 1) / 12f * Mathf.PI / 2f, am = (a0 + a1) / 2f, x = cx + Mathf.Cos(am) * r0, y = cy + Mathf.Sin(am) * r0, s = .85f + t * .12f;
                if (x > R.x1 - 1f || y > R.y1 - 1f) continue;
                Solid(R, new GenBox { x0 = x - s, y0 = y - s, x1 = x + s, y1 = y + s, z0 = z, z1 = z + h, top = "stoneTop", sx = "riser", sy = "riser", grime = false });
            }
        }
        for (int t = 0; t < 3; t++) {
            float rr = 4f + t * 2f;
            for (int k = 0; k < 8; k++) {
                float a = (k + .5f) / 8f * Mathf.PI / 2f;
                Decal(R, cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr, .5f, .5f, "stoneTop");
            }
        }
        Parapets(R, .5f);
        R.feature = "tiers + stage";
    }
}
