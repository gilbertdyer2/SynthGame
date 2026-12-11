using System.Collections.Generic;
using UnityEngine;

// Connectors between rooms (gen.js buildConn / buildAlley): stair flights, landings, ramps, level
// walks, doors into buildings and alleys between buildings
public partial class StretchGenerator
{
    // A level walk's boards above the paving forecourt under them
    public const float WalkLift = .012f;

    void BuildConn(StretchConn c) {
        StretchRoom Ar = rooms[c.from], B = rooms[c.to];
        if (c.kind == "alley") {
            BuildAlley(c);
            return;
        }
        float dzc = c.zTo - c.zFrom, flat = c.kind == "landing" ? 2f : c.kind == "down" ? 1f : 0f;
        int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(dzc) / (c.kind == "ramp" ? .15f : StepRise)));
        float run = (c.g - flat) / n, rise = dzc / n, zCourt = Mathf.Min(c.zFrom, c.zTo);
        // forecourt at the lower room's level across the gap, then the flight
        if (c.axis == 'x') {
            float y0 = Mathf.Max(Ar.y0, B.y0), y1 = Mathf.Min(Ar.y1, B.y1);
            if (y1 > y0) Box(new GenBox { x0 = Ar.x0 - c.g, x1 = Ar.x0, y0 = y0, y1 = y1, z0 = Bot, z1 = zCourt, top = A.floor, sx = A.retain, sy = A.retain, grime = false });
        } else {
            float x0 = Mathf.Max(Ar.x0, B.x0), x1 = Mathf.Min(Ar.x1, B.x1);
            if (x1 > x0) Box(new GenBox { y0 = Ar.y0 - c.g, y1 = Ar.y0, x0 = x0, x1 = x1, z0 = Bot, z1 = zCourt, top = A.floor, sx = A.retain, sy = A.retain, grime = false });
        }
        if (c.kind == "door") {
            GRect th = c.axis == 'x' ? new GRect(Ar.x0 - c.g, c.s, Ar.x0, c.s + c.open) : new GRect(c.s, Ar.y0 - c.g, c.s + c.open, Ar.y0);
            Box(new GenBox { z0 = c.zFrom - 1f, z1 = c.zFrom + .05f, top = "boards", sx = A.trim, sy = A.trim, grime = false }.At(th));
            // the door frame: posts and a lintel, lit from above so the way in reads at a glance
            foreach (float q in new[] { c.s - .25f, c.s + c.open })
                Box(c.axis == 'x'
                    ? new GenBox { x0 = Ar.x0 - c.g, x1 = Ar.x0 - c.g + .3f, y0 = q, y1 = q + .25f, z0 = c.zFrom, z1 = c.zFrom + 2.6f, top = A.trim, sx = "boards", sy = "boards", grime = false }
                    : new GenBox { y0 = Ar.y0 - c.g, y1 = Ar.y0 - c.g + .3f, x0 = q, x1 = q + .25f, z0 = c.zFrom, z1 = c.zFrom + 2.6f, top = A.trim, sx = "boards", sy = "boards", grime = false });
            Box(c.axis == 'x'
                ? new GenBox { x0 = Ar.x0 - c.g, x1 = Ar.x0 - c.g + .3f, y0 = c.s - .25f, y1 = c.s + c.open + .25f, z0 = c.zFrom + 2.4f, z1 = c.zFrom + 2.75f, top = A.trim, sx = "boards", sy = "boards", grime = false }
                : new GenBox { y0 = Ar.y0 - c.g, y1 = Ar.y0 - c.g + .3f, x0 = c.s - .25f, x1 = c.s + c.open + .25f, z0 = c.zFrom + 2.4f, z1 = c.zFrom + 2.75f, top = A.trim, sx = "boards", sy = "boards", grime = false });
            Light(c.axis == 'x' ? Ar.x0 - .2f : c.s + c.open / 2f, c.axis == 'x' ? c.s + c.open / 2f : Ar.y0 - .2f, c.zFrom + 2.3f, Warm, 1.4f, 2.2f);
            return;
        }
        if (c.kind == "level") {
            // The walk lies on the forecourt: 12 mm up, clear of its top and its lit edge (5 mm), or
            // the GPU can't tell them apart and the boards flicker (the walk map's height is lerped)
            float walkTop = Mathf.Max(c.zTo, zCourt + WalkLift);
            if (c.axis == 'x') Box(new GenBox { x0 = Ar.x0 - c.g, x1 = Ar.x0, y0 = c.s, y1 = c.s + c.open, z0 = c.zFrom - 1f, z1 = walkTop, top = "boards", sx = A.retain, sy = A.retain, grime = false });
            else Box(new GenBox { y0 = Ar.y0 - c.g, y1 = Ar.y0, x0 = c.s, x1 = c.s + c.open, z0 = c.zFrom - 1f, z1 = walkTop, top = "boards", sx = A.retain, sy = A.retain, grime = false });
        } else {
            float off = 0f;
            for (int k = 0; k < n; k++) {
                if (flat > 0f && k == (c.kind == "down" ? 0 : n / 2)) {
                    float top0 = c.zFrom + rise * k;
                    if (c.axis == 'x') Box(new GenBox { x0 = Ar.x0 - off - flat, x1 = Ar.x0 - off, y0 = c.s, y1 = c.s + c.open, z0 = Bot, z1 = top0, top = A.trim, sx = "riser", sy = A.retain, grime = false });
                    else Box(new GenBox { y0 = Ar.y0 - off - flat, y1 = Ar.y0 - off, x0 = c.s, x1 = c.s + c.open, z0 = Bot, z1 = top0, top = A.trim, sy = "riser", sx = A.retain, grime = false });
                    off += flat;
                }
                float top = c.zFrom + rise * (k + 1);
                if (c.axis == 'x') {
                    float xb = Ar.x0 - off, xa = xb - run;
                    Box(new GenBox { x0 = xa, x1 = xb, y0 = c.s, y1 = c.s + c.open, z0 = Bot, z1 = top, top = A.trim, sx = "riser", sy = A.retain, grime = false });
                } else {
                    float yb = Ar.y0 - off, ya = yb - run;
                    Box(new GenBox { y0 = ya, y1 = yb, x0 = c.s, x1 = c.s + c.open, z0 = Bot, z1 = top, top = A.trim, sy = "riser", sx = A.retain, grime = false });
                }
                off += run;
            }
        }
        // the retaining wall beside the flight: pipes, a niche, a bronze plaque with a stave
        {
            string[] kinds = { "pipeWall", "niche", "plaque", "pipeWall" };
            float wallZ0 = c.zFrom, wallZ1 = Mathf.Min(c.zTo, c.zFrom + 2.6f);
            if (wallZ1 - wallZ0 > 1.2f) {
                for (int k = 0; k < 2; k++) {
                    float lo = c.axis == 'x' ? Mathf.Max(Ar.y0, B.y0) : Mathf.Max(Ar.x0, B.x0), hi = c.axis == 'x' ? Mathf.Min(Ar.y1, B.y1) : Mathf.Min(Ar.x1, B.x1);
                    float p = lo + (hi - lo) * (k == 1 ? .78f : .2f);
                    if (Mathf.Abs(p - (c.s + c.open / 2f)) < c.open / 2f + 1.4f) continue;
                    string kind = kinds[(c.from + k) % kinds.Length];
                    float w = kind == "pipeWall" ? .5f : 1.2f;
                    if (c.axis == 'x') Box(new GenBox { x0 = B.x1, x1 = B.x1 + .05f, y0 = p - w / 2f, y1 = p + w / 2f, z0 = wallZ0, z1 = wallZ1, sx = kind, sy = kind, grime = false, noShadow = true });
                    else Box(new GenBox { y0 = B.y1, y1 = B.y1 + .05f, x0 = p - w / 2f, x1 = p + w / 2f, z0 = wallZ0, z1 = wallZ1, sy = kind, sx = kind, grime = false, noShadow = true });
                }
            }
        }
        // a low cheek wall on the camera side of the flight
        if (c.axis == 'x') Box(new GenBox { x0 = Ar.x0 - c.g, x1 = Ar.x0, y0 = c.s + c.open, y1 = c.s + c.open + .25f, z0 = Bot, z1 = c.zFrom + .6f, top = A.trim, sx = A.parapet, sy = A.parapet, grime = false });
        else Box(new GenBox { y0 = Ar.y0 - c.g, y1 = Ar.y0, x0 = c.s + c.open, x1 = c.s + c.open + .25f, z0 = Bot, z1 = c.zFrom + .6f, top = A.trim, sx = A.parapet, sy = A.parapet, grime = false });
    }

    // The alley floor (flat, a flight in the middle, flat), buildings either side across the gap, and
    // the building on the camera side in two versions: closed (full height) and open (cut to a low
    // wall) for when the player is in the alley
    void BuildAlley(StretchConn c) {
        StretchRoom Ar = rooms[c.from], B = rooms[c.to];
        int id = 1000 + c.k;
        float dz = c.zTo - c.zFrom;
        int n = Mathf.Max(0, Mathf.RoundToInt(Mathf.Abs(dz) / StepRise));
        float run = n * StepRun, fa = (c.g - run) / 2f;
        GRect Strip(float u0, float u1, float v0, float v1) => c.axis == 'x' ? new GRect(Ar.x0 - u1, v0, Ar.x0 - u0, v1) : new GRect(v0, Ar.y0 - u1, v1, Ar.y0 - u0);
        Box(new GenBox { z0 = Bot, z1 = c.zFrom, top = "paving", sx = A.retain, sy = A.retain, grime = false }.At(Strip(0f, fa, c.s, c.s + c.open)));
        for (int k = 0; k < n; k++)
            Box(new GenBox { z0 = Bot, z1 = c.zFrom + dz * (k + 1) / n, top = A.trim, sx = "riser", sy = "riser", grime = false }.At(Strip(fa + k * StepRun, fa + (k + 1) * StepRun, c.s, c.s + c.open)));
        Box(new GenBox { z0 = Bot, z1 = c.zTo, top = "paving", sx = A.retain, sy = A.retain, grime = false }.At(Strip(fa + run, c.g, c.s, c.s + c.open)));
        float lo = c.axis == 'x' ? Mathf.Max(Ar.y0, B.y0) : Mathf.Max(Ar.x0, B.x0), hi = c.axis == 'x' ? Mathf.Min(Ar.y1, B.y1) : Mathf.Min(Ar.x1, B.x1);
        float zb = Mathf.Min(c.zFrom, c.zTo), ztop = Mathf.Max(c.zFrom, c.zTo);
        // how tall a block may stand here without hiding a room behind it
        float CapAt(GRect q) {
            float top = 99f, u0 = q.x0 - q.y1, u1 = q.x1 - q.y0, depth = q.x0 + q.y0;
            foreach (StretchRoom Q in rooms) {
                if (Q == Ar) continue;
                float fu0 = Q.x0 - Q.y1, fu1 = Q.x1 - Q.y0;
                if (fu1 < u0 || fu0 > u1 || Q.x0 + Q.y0 > q.x1 + q.y1) continue;
                top = Mathf.Min(top, Q.z + Mathf.Max(0f, depth - (Q.x1 + Q.y1)) * .53f + 2.2f);
            }
            return top;
        }
        string fac = pick(A.facades);
        GRect back = Strip(0f, c.g, lo, c.s), front = Strip(0f, c.g, c.s + c.open, hi);
        if (c.s - lo > .4f)
            Box(new GenBox { z0 = Bot, z1 = Mathf.Max(ztop + 2.4f, Mathf.Min(ztop + rf(4f, 7f), CapAt(back))), top = pick(A.roofs), sx = fac, sy = fac, wins = .45f, lit = A.lit, vines = .5f, shops = true, shopZ = zb, seed = c.k * 31 + 7 }.At(back));
        if (hi - c.s - c.open > .4f) {
            float h = ztop + rf(4f, 6.5f);
            Box(new GenBox { z0 = Bot, z1 = h, top = pick(A.roofs), sx = fac, sy = fac, wins = .45f, lit = A.lit, vines = .5f, shops = true, shopZ = zb, seed = c.k * 31 + 9, vis = id }.At(front));
            Box(new GenBox { z0 = Bot, z1 = zb + .9f, top = A.trim, sx = fac, sy = fac, grime = false, seed = c.k * 31 + 9, vis = id, visOpen = true }.At(front));
        }
        // life in the alley: a lamp at the mouth, washing across it, pots by the doors
        Vector2 l = c.axis == 'x' ? new Vector2(Ar.x0 - .6f, c.s + .4f) : new Vector2(c.s + .4f, Ar.y0 - .6f);
        GenSprite lampS = Spr("lamp", l.x, l.y, c.zFrom);
        lampS.h = 58; lampS.lit = Ar.lampsLit;
        st.lights.Add(new GenLight { x = l.x, y = l.y, z = c.zFrom + 3f, color = Sodium, intensity = 1.4f, radius = 2.6f, lamp = true });
        if (r.Next() < .7f) {
            float u = rf(1.5f, c.g - 1.5f), wz = AlleyZ(c, u) + 3.2f;
            Vector3 p0 = c.axis == 'x' ? new Vector3(Ar.x0 - u, c.s, wz) : new Vector3(c.s, Ar.y0 - u, wz);
            Vector3 p1 = c.axis == 'x' ? new Vector3(Ar.x0 - u, c.s + c.open, wz) : new Vector3(c.s + c.open, Ar.y0 - u, wz);
            Wire(p0, p1, .25f);
            for (int q = 1; q < 4; q++) {
                float t = q / 4f;
                Vector3 p = Vector3.Lerp(p0, p1, t);
                GenSprite s = Spr("cloth" + (1 + (q + c.k) % 4), p.x, p.y, p.z - .25f * 4f * t * (1f - t));
                s.hang = true; s.dz = .1f;
            }
        }
        for (int q = 0; q < 2; q++) {
            float u = rf(.8f, c.g - .8f);
            Vector2 at = c.axis == 'x' ? new Vector2(Ar.x0 - u, c.s + .35f) : new Vector2(c.s + .35f, Ar.y0 - u);
            Spr(pick(new[] { "pot", "crate", "bike" }), at.x, at.y, AlleyZ(c, u));
        }
    }

    // How tall a wall on a back edge may be without hiding a room behind it: only rooms that
    // stand behind this stretch of wall on screen count, at its level or higher
    float CapFor(StretchRoom R, Edge e) {
        var (a, b) = EdgeRange(R, e);
        return CapFor(R, e, a, b);
    }

    float CapFor(StretchRoom R, Edge e, float a, float b) {
        float cap = 9f, u0, u1, depth;
        if (e == Edge.X0) { u0 = R.x0 - b; u1 = R.x0 - a; depth = R.x0 + (a + b) / 2f; }
        else { u0 = a - R.y0; u1 = b - R.y0; depth = (a + b) / 2f + R.y0; }
        foreach (StretchRoom Q in rooms) {
            if (Q == R || Q.z < R.z - .5f) continue;
            float qu0 = Q.x0 - Q.y1, qu1 = Q.x1 - Q.y0;
            if (qu1 < u0 || qu0 > u1) continue;
            float front = Q.x1 + Q.y1;
            if (front > depth + 1f) continue;
            cap = Mathf.Min(cap, Q.z - R.z + Mathf.Max(0f, depth - front) * .53f + 1f);
        }
        return cap;
    }

    public static List<GRect> Subtract(GRect a, List<GRect> holes) {
        var parts = new List<GRect> { a };
        foreach (GRect h in holes) {
            var next = new List<GRect>();
            foreach (GRect p in parts) {
                if (!(p.x0 < h.x1 && p.x1 > h.x0 && p.y0 < h.y1 && p.y1 > h.y0)) { next.Add(p); continue; }
                if (h.x0 > p.x0) next.Add(new GRect(p.x0, p.y0, h.x0, p.y1));
                if (h.x1 < p.x1) next.Add(new GRect(h.x1, p.y0, p.x1, p.y1));
                float ix0 = Mathf.Max(p.x0, h.x0), ix1 = Mathf.Min(p.x1, h.x1);
                if (h.y0 > p.y0) next.Add(new GRect(ix0, p.y0, ix1, h.y0));
                if (h.y1 < p.y1) next.Add(new GRect(ix0, h.y1, ix1, p.y1));
            }
            parts = next;
        }
        parts.RemoveAll(p => p.x1 - p.x0 <= .05f || p.y1 - p.y0 <= .05f);
        return parts;
    }

    // ---------------------------------------------------------------- the city around the stretch

    // A hillside that rises behind the path and falls away in front, never hiding a room
    void PlanCity() {
        const float kb = .53f;   // b/c of the game camera: metres of floor hidden behind each metre of height
        float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
        foreach (StretchRoom R in rooms) {
            x0 = Mathf.Min(x0, R.x0); y0 = Mathf.Min(y0, R.y0); x1 = Mathf.Max(x1, R.x1); y1 = Mathf.Max(y1, R.y1);
        }
        x0 -= 24f; y0 -= 24f; x1 += 18f; y1 += 18f;
        var foots = new List<(GRect rect, float z, float zt)>();
        cityFoots = foots;
        var footRoom = new List<StretchRoom>();
        foreach (StretchRoom R in rooms) {
            foots.Add((R.Rect, float.IsNaN(R.zTop) ? R.z : Mathf.Min(R.z, R.zTop), R.ZExit));
            footRoom.Add(R);
        }
        foreach (StretchConn c in st.conns) {
            StretchRoom Ar = rooms[c.from], B = rooms[c.to];
            foots.Add((c.stair, c.zFrom, c.zTo));
            if (c.axis == 'x') foots.Add((new GRect(Ar.x0 - c.g, Mathf.Max(Ar.y0, B.y0), Ar.x0, Mathf.Min(Ar.y1, B.y1)), c.zFrom, c.zFrom));
            else foots.Add((new GRect(Mathf.Max(Ar.x0, B.x0), Ar.y0 - c.g, Mathf.Min(Ar.x1, B.x1), Ar.y0), c.zFrom, c.zFrom));
        }
        float Cap(GRect b, float top) {
            float u0 = b.x0 - b.y1, u1 = b.x1 - b.y0, depth = b.x0 + b.y0;
            foreach (var f in foots) {
                float fu0 = f.rect.x0 - f.rect.y1, fu1 = f.rect.x1 - f.rect.y0;
                if (fu1 < u0 || fu0 > u1) continue;
                if (f.rect.x0 + f.rect.y0 > b.x1 + b.y1) continue;
                top = Mathf.Min(top, Mathf.Min(f.z, f.zt) + (depth - (f.rect.x1 + f.rect.y1)) * kb - .15f);
            }
            return top;
        }
        const float cs = 5.2f;
        float dens = A.density;
        for (float gx = x0; gx < x1; gx += cs) {
            for (float gy = y0; gy < y1; gy += cs) {
                var cell = new GRect(gx, gy, gx + cs, gy + cs);
                float cx = gx + cs / 2f, cy = gy + cs / 2f;
                (GRect rect, float z, float zt) best = default;
                float bd = 1e9f;
                StretchRoom near = null;
                for (int fi = 0; fi < foots.Count; fi++) {
                    var f = foots[fi];
                    float dx = Mathf.Max(Mathf.Max(f.rect.x0 - cell.x1, 0f), cell.x0 - f.rect.x1), dy = Mathf.Max(Mathf.Max(f.rect.y0 - cell.y1, 0f), cell.y0 - f.rect.y1);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < bd) { bd = d; best = f; near = fi < footRoom.Count ? footRoom[fi] : null; }
                }
                if (bd > 30f) continue;
                if (near != null && near.wild) {
                    WildCell(near, cell, bd);
                    continue;
                }
                float dd = (best.rect.Cx + best.rect.Cy) - (cx + cy), fz = dd > 0f ? best.zt : best.z;
                float t = fz + Mathf.Max(-9f, Mathf.Min(5.5f, dd > 0f ? Mathf.Max(0f, dd * .2f - 1.2f) : dd * .2f)) - (dd < 0f ? bd * .12f : 0f) + (CityKit.Hash(Mathf.RoundToInt(gx), Mathf.RoundToInt(gy), 5) - .5f) * .6f;
                foreach (StretchRoom R in rooms) {
                    if (R.voidBelow && R.Rect.Overlaps(cell, 6f)) t = Mathf.Min(t, R.z - 7f);
                    if (R.view != null && R.Rect.Overlaps(cell, 16f) && (cell.x1 + cell.y1) < R.x0 + R.y0 + 2f) t = Mathf.Min(t, R.z - 1.5f);
                }
                t = Mathf.Round(Cap(cell, t) * 2f) / 2f;
                var holes = new List<GRect>();
                bool whole = true;
                foreach (var f in foots) {
                    if (f.rect.Overlaps(cell, 0f)) holes.Add(f.rect);
                    if (f.rect.Overlaps(cell, 1f)) whole = false;
                }
                List<GRect> parts = Subtract(cell, holes);
                string ground = CityKit.Hash(Mathf.RoundToInt(gx), Mathf.RoundToInt(gy), 9) < .55f ? "mossTop" : (area == "gardens" ? "lawn" : "paving");
                string face = CityKit.Hash(Mathf.RoundToInt(gx), Mathf.RoundToInt(gy), 21) < .6f ? pick(A.facades) : A.retain;
                var P = new CityCell { t = t, onLevel = false, parts = parts };
                st.plan.Add(P);
                foreach (GRect p in parts)
                    cityBoxes.Add(new GenBox { z0 = Bot, z1 = t, top = ground, sx = face, sy = face, wins = .35f, lit = A.lit, grime = false, vines = .4f }.At(p));
                if (!whole) {
                    if (parts.Count > 0 && r.Next() < .35f) {
                        GRect p = parts[0];
                        if (p.Width > 2f && p.Depth > 2f) citySprites.Add(new GenSprite { k = "bush", x = p.Cx, y = p.Cy, z = t, w = 16, h = 7, style = A.bush, seed = ri(1, 999) });
                    }
                    continue;
                }
                if (r.Next() < (dd > 0f ? dens : dens * .65f)) {
                    float ins = rf(.3f, 1.1f);
                    var b = new GRect(gx + ins, gy + ins, gx + cs - rf(.3f, 1.1f), gy + cs - rf(.3f, 1.1f));
                    float top = Mathf.Round(Cap(b, t + (dd > 0f ? rf(3f, 6.5f) : rf(2.5f, 4.5f))) * 2f) / 2f;
                    if (top - t >= 2.2f) {
                        string roof = pick(A.roofs), fac = pick(A.facades);
                        P.building = b;
                        cityBoxes.Add(new GenBox { z0 = t, z1 = top, top = roof, sx = fac, sy = fac, wins = .4f, lit = A.lit, vines = .4f, seed = ri(1, 9999), shops = bd < 5f && Mathf.Abs(t - fz) < 1.6f }.At(b));
                        if (roof == "roofGarden" && r.Next() < .5f)
                            citySprites.Add(new GenSprite { k = r.Next() < .5f ? "tree" : "bush", x = b.Cx, y = b.Cy, z = top, w = 34, h = 40, style = A.tree, seed = ri(1, 999) });
                        continue;
                    }
                }
                // overgrown lot
                if (r.Next() < .6f) citySprites.Add(new GenSprite { k = "tree", x = cx + rf(-1f, 1f), y = cy + rf(-1f, 1f), z = t, w = ri(40, 62), h = ri(46, 70), style = A.tree, seed = ri(1, 999) });
                else if (r.Next() < .6f) citySprites.Add(new GenSprite { k = "bush", x = cx, y = cy, z = t, w = ri(14, 22), h = ri(6, 9), style = A.bush, seed = ri(1, 999) });
            }
        }
    }

    List<(GRect rect, float z, float zt)> cityFoots;
    readonly List<GenBox> cityBoxes = new List<GenBox>();
    readonly List<GenSprite> citySprites = new List<GenSprite>();

    void BuildCity() {
        st.boxes.AddRange(cityBoxes);
        st.sprites.AddRange(citySprites);
    }
}
