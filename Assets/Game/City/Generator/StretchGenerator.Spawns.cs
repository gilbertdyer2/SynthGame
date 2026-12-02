using System.Collections.Generic;
using UnityEngine;

// Enemy spawns (gen.js spawns): a budget from the room's class and size buys enemies, placed on
// free floor away from the entry, then split into waves. Authored variants bring their own spawns.
public partial class StretchGenerator
{
    static int Cost(EnemyKind k) => k == EnemyKind.Grunt ? 3 : k == EnemyKind.Stomper ? 4 : k == EnemyKind.Mech ? 9 : 2;

    void Spawns(StretchRoom R) {
        RoomTypeDef T = R.def;
        if (!opts.fights || T == null || !T.combat || R.variant != null)
            return;
        float floorArea = (R.x1 - R.x0) * (R.y1 - R.y0);
        int budget = Mathf.RoundToInt((T.cls == 'O' ? 9 : T.cls == 'M' ? 7 : 5) * Mathf.Min(1.4f, Mathf.Max(.7f, floorArea / 260f)) * (R.scale > 0f ? R.scale : 1f) * Mathf.Max(0f, T.spawnScale));
        var want = new List<EnemyKind>();
        if (T.end) { want.Add(EnemyKind.Mech); budget -= 9; }
        if (T.cls == 'O' && budget >= 4 && r.Next() < .75f) { want.Add(EnemyKind.Stomper); budget -= 4; }
        if ((R.type == "stairhall" || R.type == "ledge") && budget >= 2) {
            want.Add(EnemyKind.Shooter); budget -= 2;
            if (budget >= 3) { want.Add(EnemyKind.Grunt); budget -= 3; }
        }
        while (budget >= 2) {
            EnemyKind k = budget >= 3 && r.Next() < .5f ? EnemyKind.Grunt : r.Next() < .55f ? EnemyKind.Flyer : EnemyKind.Shooter;
            want.Add(k);
            budget -= Cost(k);
        }
        Vector2 entry = R.entryPt ?? new Vector2((R.x0 + R.x1) / 2f, R.y1);
        var placed = new List<(EnemyKind kind, Vector2 at)>();
        foreach (EnemyKind k in want) {
            int pack = k == EnemyKind.Grunt ? 3 : 1;
            bool ok = false;
            float x = 0f, y = 0f;
            for (int tries = 0; tries < 60 && !ok; tries++) {
                if (k == EnemyKind.Shooter && R.segs != null) {
                    Seg top = TopSeg(R);
                    float u = rf(top.a + .8f, top.b - .8f);
                    if (R.axis == 'x') { x = u; y = rf(R.y0 + 1.5f, R.y1 - 1.5f); }
                    else { x = rf(R.x0 + 1.5f, R.x1 - 1.5f); y = u; }
                } else if (k == EnemyKind.Shooter) {
                    Edge e = pick(new[] { Edge.X0, Edge.Y0 });
                    var (a, b) = EdgeRange(R, e);
                    Vector2 p = EdgeAt(R, e, rf(a + 1.5f, b - 1.5f), rf(1.6f, 2.6f));
                    x = p.x; y = p.y;
                } else {
                    x = rf(R.x0 + 1.8f, R.x1 - 1.8f);
                    y = rf(R.y0 + 1.8f, R.y1 - 1.8f);
                }
                if (WalkMap.WalkZ(R, x, y) == null) continue;
                float clear = k == EnemyKind.Stomper || k == EnemyKind.Mech ? 1.4f : .7f;
                ok = Free(R, x, y, clear) && !InLow(R, x, y, clear)
                    && Vector2.Distance(new Vector2(x, y), entry) > Mathf.Min(7f, (R.x1 - R.x0 + R.y1 - R.y0) / 4f)
                    && !placed.Exists(s => Vector2.Distance(s.at, new Vector2(x, y)) < 2.2f);
            }
            if (ok)
                placed.Add((k, new Vector2(x, y)));
        }
        // waves: open and middle rooms fight in two, small tight rooms in one; the big one comes last
        int total = 0;
        foreach (var p in placed) total += Cost(p.kind);
        int waves = T.end ? 2 : T.cls == 'O' || T.cls == 'M' ? 2 : total >= 7 ? 2 : 1;
        if (R.type == "grand") waves = 3;
        var spent = new int[waves];
        // biggest first, each into the wave that has spent least (the finale's mech always last)
        placed.Sort((p, q) => Cost(q.kind).CompareTo(Cost(p.kind)));
        foreach (var (kind, at) in placed) {
            int wave = 0;
            if (kind == EnemyKind.Mech) wave = waves - 1;
            else {
                for (int w = 1; w < waves; w++) {
                    if (spent[w] < spent[wave]) wave = w;
                }
            }
            spent[wave] += Cost(kind);
            int pack = kind == EnemyKind.Grunt ? 3 : 1;
            for (int p = 0; p < pack; p++) {
                float a = p / (float)pack * Mathf.PI * 2f;
                float px = at.x + (pack > 1 ? Mathf.Cos(a) * .7f : 0f), py = at.y + (pack > 1 ? Mathf.Sin(a) * .7f : 0f);
                if (!Free(R, px, py, .35f) || InLow(R, px, py, .35f) || WalkMap.WalkZ(R, px, py) == null) { px = at.x; py = at.y; }
                float? fz = WalkMap.WalkZ(R, px, py);
                st.spawns.Add(new GenSpawn { kind = kind, x = px, y = py, z = fz ?? ZAt(R, at.x, at.y), room = R.index, wave = wave });
            }
        }
        // the first wave is never empty
        bool any0 = st.spawns.Exists(s => s.room == R.index && s.wave == 0);
        if (!any0) {
            foreach (GenSpawn s in st.spawns) {
                if (s.room == R.index) s.wave = Mathf.Max(0, s.wave - 1);
            }
        }
    }

    static bool InLow(StretchRoom R, float x, float y, float rad) {
        foreach (GRect c in R.low) {
            if (c.Contains(x, y, rad)) return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- authored variants

    // A room whose interior is a hand-edited RoomLayout: the generator keeps the shell (terrain,
    // front parapets, openings) and the layout supplies voxels, boxes, props, lights and spawns
    void BuildVariantRoom(StretchRoom R) {
        RoomLayout v = R.variant;
        R.variantSwap = R.axis == 'y';
        var place = RoomVariants.Place(v, R.Rect, R.z, R.variantSwap);
        // the layout's floor layer (cells z = -1) is the room's floor; the terrain stops below it
        Box(new GenBox { x0 = R.x0, y0 = R.y0, x1 = R.x1, y1 = R.y1, z0 = Bot, z1 = R.z - VoxelGrid.Size, top = A.floor, sx = R.wallFace ?? A.retain, sy = R.wallFace ?? A.retain, grime = false, seed = R.index * 13 + 1, room = R.index });
        if (R.def != null && R.def.indoor) {
            // an indoor type keeps its building: walls, front and roof that open when you walk in
            string wall = R.type switch { "shop" => "shelvesWall", "hall" or "concourse" => "winIn", "glasshouse" => "glass", "arcade" => "shopIn", "backrooms" => "brickIn", _ => "wainscot" };
            IndoorShell(R, null, wall, R.type == "hall" ? 5f : R.type == "concourse" ? 6f : 3.8f, R.type != "glasshouse", true);
        } else
            Parapets(R);
        // keep every opening's approach clear of authored blocks
        var clear = new List<GRect>();
        foreach (Opening o in R.open) {
            float depth = 2.2f;
            GRect zone = o.edge switch {
                Edge.X0 => new GRect(R.x0, o.a0 - .3f, R.x0 + depth, o.a1 + .3f),
                Edge.X1 => new GRect(R.x1 - depth, o.a0 - .3f, R.x1, o.a1 + .3f),
                Edge.Y0 => new GRect(o.a0 - .3f, R.y0, o.a1 + .3f, R.y0 + depth),
                _ => new GRect(o.a0 - .3f, R.y1 - depth, o.a1 + .3f, R.y1),
            };
            clear.Add(zone);
        }
        st.stamps.Add(new VoxelStamp { room = R.index, layout = v, placement = place, clear = clear });
        RoomVariants.AddBlockers(R, v, place, clear);
        foreach (RoomLayout.PointLight l in v.lights) {
            Vector3 p = place.Point(l.position);
            st.lights.Add(new GenLight { x = p.x, y = p.y, z = p.z, color = l.color, intensity = l.intensity, radius = l.radius, flicker = l.flicker });
        }
        if (opts.fights && R.def != null && R.def.combat) {
            foreach (RoomLayout.Spawn s in v.spawns) {
                Vector3 p = place.Point(new Vector3(s.position.x, s.position.y, 0f));
                bool inClear = clear.Exists(c => c.Contains(p.x, p.y));
                if (inClear) continue;
                st.spawns.Add(new GenSpawn { kind = s.kind, x = p.x, y = p.y, z = R.z, room = R.index, wave = s.wave });
            }
        }
        R.feature = "authored: " + v.name;
    }
}
