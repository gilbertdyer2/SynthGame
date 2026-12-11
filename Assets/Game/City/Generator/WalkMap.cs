using System;
using System.Collections.Generic;
using UnityEngine;

// What can be walked on in a stretch, on a 0.25 m grid: the floor height of each cell, which room
// or connector owns it, and what stops feet or shots there. Built from the generator's rooms and
// connectors (the Room Kit mock's walk grid), so it knows stairs and ramps exactly. Gameplay stays
// on the XY plane; this map gives actors, shots and decals their height, and the stretch's colliders
// come from its blocked cells (ledges higher than a step, walls, the drop off the edge).
public class WalkMap
{
    public const float Cell = 0.25f;
    // Highest step between neighbouring cells that a walker takes without stairs
    public const float StepLimit = 0.72f;

    public enum Kind : byte { None, Floor, Low, Tall }

    public readonly float x0, y0;     // generator space
    public readonly int nx, ny;
    readonly float[] h;
    readonly short[] own;
    readonly Kind[] kind;

    WalkMap(float x0, float y0, int nx, int ny) {
        this.x0 = x0; this.y0 = y0; this.nx = nx; this.ny = ny;
        h = new float[nx * ny];
        own = new short[nx * ny];
        kind = new Kind[nx * ny];
        for (int i = 0; i < h.Length; i++) { h[i] = float.NaN; own[i] = -1; }
    }

    public int Index(int i, int j) => j * nx + i;
    public bool InGrid(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny;
    public float HeightOf(int i, int j) => InGrid(i, j) ? h[Index(i, j)] : float.NaN;
    public Kind KindOf(int i, int j) => InGrid(i, j) ? kind[Index(i, j)] : Kind.None;
    public int OwnerOf(int i, int j) => InGrid(i, j) ? own[Index(i, j)] : -1;
    public Vector2 CenterGen(int i, int j) => new Vector2(x0 + (i + .5f) * Cell, y0 + (j + .5f) * Cell);

    public (int i, int j) CellOfGen(float x, float y) => (Mathf.FloorToInt((x - x0) / Cell), Mathf.FloorToInt((y - y0) / Cell));

    // ---------------------------------------------------------------- queries in the game's ground space

    public (int i, int j) CellOf(Vector2 ground) => CellOfGen(ground.x, -ground.y);

    public Kind KindAt(Vector2 ground) {
        var (i, j) = CellOf(ground);
        return KindOf(i, j);
    }

    public bool Walkable(Vector2 ground) => KindAt(ground) == Kind.Floor;

    // Room index (or 1000 + connector) the point belongs to, -1 outside
    public int OwnerAt(Vector2 ground) {
        var (i, j) = CellOf(ground);
        return OwnerOf(i, j);
    }

    // Floor height under a ground point: smooth across a cell's neighbours on stairs and ramps,
    // the nearest real floor where the point sits on a blocked or empty cell
    public float HeightAt(Vector2 ground, float fallback = 0f) {
        float gx = ground.x, gy = -ground.y;
        float fx = (gx - x0) / Cell - .5f, fy = (gy - y0) / Cell - .5f;
        int i0 = Mathf.FloorToInt(fx), j0 = Mathf.FloorToInt(fy);
        float tx = fx - i0, ty = fy - j0;
        float a = HeightOf(i0, j0), b = HeightOf(i0 + 1, j0), c = HeightOf(i0, j0 + 1), d = HeightOf(i0 + 1, j0 + 1);
        if (!float.IsNaN(a) && !float.IsNaN(b) && !float.IsNaN(c) && !float.IsNaN(d)) {
            float lo = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)), hi = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
            if (hi - lo < StepLimit)
                return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }
        var (ci, cj) = CellOfGen(gx, gy);
        float here = HeightOf(ci, cj);
        if (!float.IsNaN(here))
            return here;
        for (int r = 1; r <= 4; r++) {
            float best = float.NaN, bd = float.MaxValue;
            for (int di = -r; di <= r; di++) {
                for (int dj = -r; dj <= r; dj++) {
                    if (Mathf.Abs(di) != r && Mathf.Abs(dj) != r) continue;
                    float v = HeightOf(ci + di, cj + dj);
                    if (float.IsNaN(v)) continue;
                    float dist = di * di + dj * dj;
                    if (dist < bd) { bd = dist; best = v; }
                }
            }
            if (!float.IsNaN(best))
                return best;
        }
        return fallback;
    }

    // ---------------------------------------------------------------- build

    public static WalkMap Build(Stretch st) {
        float bx0 = 1e9f, by0 = 1e9f, bx1 = -1e9f, by1 = -1e9f;
        foreach (StretchRoom R in st.rooms) {
            bx0 = Mathf.Min(bx0, R.x0); by0 = Mathf.Min(by0, R.y0); bx1 = Mathf.Max(bx1, R.x1); by1 = Mathf.Max(by1, R.y1);
        }
        if (st.rooms.Count == 0) { bx0 = by0 = 0f; bx1 = by1 = 1f; }
        bx0 -= 4f; by0 -= 4f; bx1 += 4f; by1 += 4f;
        var map = new WalkMap(bx0, by0, Mathf.CeilToInt((bx1 - bx0) / Cell), Mathf.CeilToInt((by1 - by0) / Cell));
        map.Fill(st);
        return map;
    }

    // Cells whose centre lies in q, or (touching) every cell q overlaps: connectors claim the
    // cells they touch so no seam is left between a room and its stairs; rooms then claim theirs
    void Each(GRect q, Action<int, int, float, float> fn, bool touching = false) {
        int a = Mathf.Max(0, Mathf.FloorToInt((q.x0 - x0) / Cell)), b = Mathf.Min(nx - 1, Mathf.FloorToInt((q.x1 - x0) / Cell));
        int c = Mathf.Max(0, Mathf.FloorToInt((q.y0 - y0) / Cell)), d = Mathf.Min(ny - 1, Mathf.FloorToInt((q.y1 - y0) / Cell));
        for (int j = c; j <= d; j++) {
            for (int i = a; i <= b; i++) {
                float x = x0 + (i + .5f) * Cell, y = y0 + (j + .5f) * Cell;
                if (!touching && (x < q.x0 || x > q.x1 || y < q.y0 || y > q.y1)) continue;
                fn(i, j, Mathf.Clamp(x, q.x0, q.x1), Mathf.Clamp(y, q.y0, q.y1));
            }
        }
    }

    void Set(int i, int j, float z, int owner, Kind k) {
        int n = Index(i, j);
        h[n] = z;
        own[n] = (short)owner;
        kind[n] = k;
    }

    void Fill(Stretch st) {
        for (int k = 0; k < st.conns.Count; k++) {
            StretchConn c = st.conns[k];
            StretchRoom A = st.rooms[c.from], B = st.rooms[c.to];
            float zc = Mathf.Min(c.zFrom, c.zTo);
            GRect court = c.axis == 'x'
                ? new GRect(A.x0 - c.g, Mathf.Max(A.y0, B.y0), A.x0, Mathf.Min(A.y1, B.y1))
                : new GRect(Mathf.Max(A.x0, B.x0), A.y0 - c.g, Mathf.Min(A.x1, B.x1), A.y0);
            int owner = 1000 + k;
            if (c.kind != "door" && c.kind != "alley")
                Each(court, (i, j, x, y) => Set(i, j, zc, owner, Kind.Floor), true);
            StretchConn cc = c;
            Each(c.stair, (i, j, x, y) => {
                float u = cc.axis == 'x' ? A.x0 - x : A.y0 - y;
                Set(i, j, ConnZ(cc, Mathf.Clamp(u, 0f, cc.g)), owner, Kind.Floor);
            }, true);
        }
        foreach (StretchRoom R in st.rooms) {
            StretchRoom Q = R;
            Each(new GRect(R.x0 + .1f, R.y0 + .1f, R.x1 - .1f, R.y1 - .1f), (i, j, x, y) => {
                Kind k = KindIn(Q, x, y, out float z);
                Set(i, j, k == Kind.None ? float.NaN : z, Q.index, k);
            });
        }
        // a step higher than a walker can take is a ledge: its top edge stops feet (shots pass)
        var ledge = new List<int>();
        for (int j = 0; j < ny; j++) {
            for (int i = 0; i < nx; i++) {
                int n = Index(i, j);
                if (kind[n] != Kind.Floor) continue;
                float z = h[n];
                for (int d = 0; d < 4; d++) {
                    int ii = i + (d == 0 ? 1 : d == 1 ? -1 : 0), jj = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (!InGrid(ii, jj)) continue;
                    int m = Index(ii, jj);
                    if (kind[m] == Kind.None || float.IsNaN(h[m])) continue;
                    if (z - h[m] > StepLimit) { ledge.Add(n); break; }
                }
            }
        }
        foreach (int n in ledge)
            kind[n] = Kind.Low;
    }

    // What a point inside room R is: floor (with its height), an obstacle, or nothing to stand on
    static Kind KindIn(StretchRoom R, float x, float y, out float z) {
        z = R.z;
        Kind blocked = Kind.None;
        foreach (Blocker b in R.obs) {
            if (b.kind == BlockKind.Reserve) continue;
            if (x > b.rect.x0 && x < b.rect.x1 && y > b.rect.y0 && y < b.rect.y1) {
                Kind k = b.kind == BlockKind.Tall ? Kind.Tall : Kind.Low;
                if (k > blocked) blocked = k;
            }
        }
        float? fz = WalkZ(R, x, y);
        if (blocked != Kind.None) {
            z = fz ?? R.z;
            return blocked;
        }
        foreach (GRect b in R.bridges) {
            if (b.Contains(x, y)) { z = R.z + .12f; return Kind.Floor; }
        }
        foreach (GRect c in R.low) {
            if (c.Contains(x, y)) { z = R.z - .45f; return Kind.Low; }
        }
        if (fz == null)
            return Kind.None;
        z = fz.Value;
        return Kind.Floor;
    }

    // Floor height in a room (gen.js walkZ without the obstacle test); null = no floor here
    public static float? WalkZ(StretchRoom R, float x, float y) {
        if (R.noFloor != null && R.noFloor(x, y))
            return null;
        if (R.type == "rooftops" && R.roofs != null) {
            if (R.planks != null) {
                foreach (HeightRect q in R.planks) if (q.rect.Contains(x, y)) return q.z;
            }
            foreach (HeightRect q in R.roofs) if (q.rect.Contains(x, y)) return q.z;
            return null;
        }
        float u = R.axis == 'x' ? x : y;
        if (R.type == "ledge" && R.segs != null) {
            float rise = (R.zTop - R.z) / 2f;
            for (int k = 0; k < R.segs.Count; k++) {
                Seg s = R.segs[k];
                if (u < s.a - .01f || u > s.b + .01f) continue;
                if (k > 0 && u > s.b - 1.35f) {
                    int stp = Mathf.Min(2, Mathf.FloorToInt((s.b - u) / .45f));
                    return R.z + rise * (k - 1) + rise * (stp + 1) / 3f;
                }
                return s.z;
            }
            return R.z;
        }
        if ((R.type == "stairhall" || R.type == "stairwell") && R.segs != null) {
            for (int k = 0; k < R.segs.Count; k++) {
                Seg s = R.segs[k];
                if (u < s.a - .01f || u > s.b + .01f) continue;
                if (!s.Flight) return s.z;
                float lo = R.segs[k - 1].z, hi = R.segs[k + 1].z;
                return lo + (hi - lo) * (s.b - u) / (s.b - s.a);
            }
            return R.z;
        }
        if (R.floor != null) {
            float? f = R.floor(x, y);
            return f ?? R.z;
        }
        return R.z;
    }

    // Height along a connector, `u` metres from the room it leaves (matches the steps BuildConn lays)
    public static float ConnZ(StretchConn c, float u) {
        if (c.kind == "alley") return StretchGenerator.AlleyZ(c, u);
        if (c.kind == "door") return c.zFrom;
        if (c.kind == "level") return Mathf.Lerp(c.zFrom, c.zTo, Mathf.Clamp01(u / Mathf.Max(.01f, c.g)));
        float dz = c.zTo - c.zFrom, flat = c.kind == "landing" ? 2f : c.kind == "down" ? 1f : 0f;
        int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(dz) / (c.kind == "ramp" ? .15f : StretchGenerator.StepRise)));
        float run = (c.g - flat) / n, rise = dz / n;
        int flatAt = c.kind == "down" ? 0 : n / 2;
        float off = 0f;
        for (int k = 0; k < n; k++) {
            if (flat > 0f && k == flatAt) {
                if (u < off + flat) return c.zFrom + rise * k;
                off += flat;
            }
            if (u < off + run) return c.zFrom + rise * k + rise * Mathf.Clamp01((u - off) / run);
            off += run;
        }
        return c.zTo;
    }

    // ---------------------------------------------------------------- colliders and checks

    // Greedy cover of the cells of one kind with rectangles (cell coordinates); with nearFloor > 0
    // only cells within that many cells of a floor cell are covered
    public List<RectInt> Rectangles(Kind which, int nearFloor) {
        var wanted = new bool[nx * ny];
        for (int j = 0; j < ny; j++) {
            for (int i = 0; i < nx; i++) {
                if (kind[Index(i, j)] != which) continue;
                wanted[Index(i, j)] = nearFloor <= 0 || FloorWithin(i, j, nearFloor);
            }
        }
        var rects = new List<RectInt>();
        for (int j = 0; j < ny; j++) {
            for (int i = 0; i < nx; i++) {
                if (!wanted[Index(i, j)]) continue;
                int w = 1;
                while (i + w < nx && wanted[Index(i + w, j)]) w++;
                int hh = 1;
                while (j + hh < ny && RowWanted(wanted, i, j + hh, w)) hh++;
                for (int jj = j; jj < j + hh; jj++)
                    for (int ii = i; ii < i + w; ii++)
                        wanted[Index(ii, jj)] = false;
                rects.Add(new RectInt(i, j, w, hh));
            }
        }
        return rects;
    }

    bool RowWanted(bool[] wanted, int i, int j, int w) {
        for (int k = 0; k < w; k++) {
            if (!wanted[Index(i + k, j)]) return false;
        }
        return true;
    }

    bool FloorWithin(int i, int j, int range) {
        for (int di = -range; di <= range; di++) {
            for (int dj = -range; dj <= range; dj++) {
                if (KindOf(i + di, j + dj) == Kind.Floor) return true;
            }
        }
        return false;
    }

    // Cells (in gen space) as a rectangle in the game's ground space
    public Rect GroundRect(RectInt cells) {
        float gx0 = x0 + cells.xMin * Cell, gx1 = x0 + cells.xMax * Cell;
        float gy0 = y0 + cells.yMin * Cell, gy1 = y0 + cells.yMax * Cell;
        return Rect.MinMaxRect(gx0, -gy1, gx1, -gy0);
    }

    // Walking distance from a ground point over floor cells (4-connected, a step at most
    // StepLimit), -1 where unreachable; `clearance` cells of floor are needed around each cell
    public int[] Reach(Vector2 ground, int clearance = 1) {
        var dist = new int[nx * ny];
        for (int n = 0; n < dist.Length; n++) dist[n] = -1;
        var (si, sj) = CellOf(ground);
        if (!Open(si, sj, clearance)) {
            bool found = false;
            for (int r = 1; r < 12 && !found; r++) {
                for (int di = -r; di <= r && !found; di++) {
                    for (int dj = -r; dj <= r && !found; dj++) {
                        if (Open(si + di, sj + dj, clearance)) { si += di; sj += dj; found = true; }
                    }
                }
            }
            if (!found) return dist;
        }
        var queue = new Queue<int>();
        dist[Index(si, sj)] = 0;
        queue.Enqueue(Index(si, sj));
        while (queue.Count > 0) {
            int n = queue.Dequeue(), i = n % nx, j = n / nx;
            for (int d = 0; d < 4; d++) {
                int ii = i + (d == 0 ? 1 : d == 1 ? -1 : 0), jj = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (!InGrid(ii, jj)) continue;
                int m = Index(ii, jj);
                if (dist[m] >= 0 || !Open(ii, jj, clearance) || Mathf.Abs(h[m] - h[n]) > StepLimit) continue;
                dist[m] = dist[n] + 1;
                queue.Enqueue(m);
            }
        }
        return dist;
    }

    // Where to steer from `ground` to follow a Reach field down to its source: a few cells along
    // the steepest way down (map-local ground points; `target` itself once it is close, or when
    // the field can't be read here)
    public Vector2 Toward(int[] field, Vector2 ground, Vector2 target, int steps = 5) {
        if (field == null) return target;
        var (i, j) = CellOf(ground);
        if (!InGrid(i, j) || field[Index(i, j)] < 0) {
            // off the field (inside a prop's cell): the nearest cell that is on it
            int bi = -1, bj = -1, best = int.MaxValue;
            for (int di = -3; di <= 3; di++) {
                for (int dj = -3; dj <= 3; dj++) {
                    if (!InGrid(i + di, j + dj)) continue;
                    int f = field[Index(i + di, j + dj)];
                    if (f < 0) continue;
                    int cost = f + (Mathf.Abs(di) + Mathf.Abs(dj)) * 3;
                    if (cost < best) { best = cost; bi = i + di; bj = j + dj; }
                }
            }
            if (bi < 0) return target;
            i = bi; j = bj;
        }
        for (int n = 0; n < steps; n++) {
            int here = field[Index(i, j)];
            if (here <= 1) return target;
            int ni = i, nj = j, low = here;
            for (int d = 0; d < 8; d++) {
                int di = d < 4 ? (d == 0 ? 1 : d == 1 ? -1 : 0) : (d == 4 || d == 5 ? 1 : -1);
                int dj = d < 4 ? (d == 2 ? 1 : d == 3 ? -1 : 0) : (d == 4 || d == 6 ? 1 : -1);
                if (!InGrid(i + di, j + dj)) continue;
                int f = field[Index(i + di, j + dj)];
                if (f < 0 || f >= low) continue;
                // a diagonal only between two open neighbours (no corner cutting)
                if (d >= 4 && (field[Index(i + di, j)] < 0 || field[Index(i, j + dj)] < 0)) continue;
                low = f; ni = i + di; nj = j + dj;
            }
            if (ni == i && nj == j) break;
            i = ni; j = nj;
        }
        Vector2 c = CenterGen(i, j);
        return GenSpace.ToGround(c.x, c.y);
    }

    bool Open(int i, int j, int clearance) {
        for (int di = -clearance; di <= clearance; di++) {
            for (int dj = -clearance; dj <= clearance; dj++) {
                if (KindOf(i + di, j + dj) != Kind.Floor) return false;
            }
        }
        return true;
    }

    // Nearest floor cell centre (ground space) to a point, within `range` metres
    public bool NearestFloor(Vector2 ground, float range, out Vector2 floor) {
        var (ci, cj) = CellOf(ground);
        int r = Mathf.CeilToInt(range / Cell);
        float bd = float.MaxValue;
        floor = ground;
        bool found = false;
        for (int di = -r; di <= r; di++) {
            for (int dj = -r; dj <= r; dj++) {
                if (!Open(ci + di, cj + dj, 1)) continue;
                float d = di * di + dj * dj;
                if (d < bd) {
                    bd = d;
                    Vector2 c = CenterGen(ci + di, cj + dj);
                    floor = GenSpace.ToGround(c.x, c.y);
                    found = true;
                }
            }
        }
        return found;
    }
}
