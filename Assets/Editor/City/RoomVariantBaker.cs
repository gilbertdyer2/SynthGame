using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Turns one room of a generated stretch into an authored variant: a RoomLayout you edit in the Room
// Editor (spawns, obstacles, props, lights) that the generator then uses for that room type. The
// layout keeps the room's interior (floor, cover, planters, props, lamps, spawns) and leaves the
// shell to the generator (edges, parapets, the building of an indoor type), because openings move
// from stretch to stretch. Travel runs along +x in the layout (you come in from the +x side), the
// generator's convention for variants.
public static class RoomVariantBaker
{
    public const string Folder = "Assets/Game/City/Variants";
    const float EdgeMargin = 0.25f;

    public static string NextPath(string type) {
        string dir = Folder + "/" + type;
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Game/City", "Variants");
        if (!AssetDatabase.IsValidFolder(dir))
            AssetDatabase.CreateFolder(Folder, type);
        for (int n = 1; ; n++) {
            string path = dir + "/" + type + "_" + n + ".asset";
            if (!File.Exists(path))
                return path;
        }
    }

    // Can this room become a variant? (rooms that climb inside themselves can't: variants are flat)
    public static string CannotBake(StretchRoom R) {
        if (R == null) return "No room";
        if (R.rise > 0f) return R.def.name + " climbs inside itself; variants are flat rooms";
        if (R.type == "rooftops") return "Rooftops are several roofs at different heights; variants are flat rooms";
        if (R.type == "landing") return "Landings are connector pieces";
        return null;
    }

    public static RoomLayout Bake(Stretch st, StretchRoom R, CityKit kit, string path) {
        var layout = ScriptableObject.CreateInstance<RoomLayout>();
        bool swap = R.axis == 'y';
        float W = swap ? R.x1 - R.x0 : R.y1 - R.y0, L = swap ? R.y1 - R.y0 : R.x1 - R.x0;
        Vector3 ToLayout(float gx, float gy, float gz) {
            float u = gx - R.x0, v = gy - R.y0;
            if (swap) (u, v) = (v, u);
            return new Vector3(u, W - v, gz - R.z);
        }
        string Tile(string name) {
            if (string.IsNullOrEmpty(name)) return null;
            if (name[0] == '=') return name.Substring(1);
            if (StretchMesher.Families.TryGetValue(name, out string[] fam)) name = fam[0];
            return kit.TileIndex("rk/" + name) >= 0 ? "rk/" + name : name;
        }

        // the floor: one layer of blocks in the room's floor tile
        string floor = st.area != null ? st.area.floor : "paving", retain = st.area != null ? st.area.retain : "retain";
        foreach (GenBox b in st.boxes) {
            if (b.room == R.index && Mathf.Abs(b.z1 - R.z) < .05f && b.z0 < R.z - 1f && !string.IsNullOrEmpty(b.top)) {
                floor = b.top;
                break;
            }
        }
        int block = kit.FindOrAddBlock(Tile(floor), Tile(retain), Tile(retain));
        EditorUtility.SetDirty(kit);
        int nx = Mathf.Max(8, Mathf.RoundToInt(L / VoxelGrid.Size)), ny = Mathf.Max(8, Mathf.RoundToInt(W / VoxelGrid.Size));
        var grid = new VoxelGrid();
        grid.Fill(new Vector3Int(0, 0, -1), new Vector3Int(nx, ny, 0), VoxelGrid.Make(block));
        layout.SaveGrid(grid);

        GRect inner = new GRect(R.x0 + EdgeMargin, R.y0 + EdgeMargin, R.x1 - EdgeMargin, R.y1 - EdgeMargin);
        bool Blocked(GRect r) {
            foreach (Blocker o in R.obs) {
                if (o.kind != BlockKind.Reserve && o.rect.Overlaps(r, -0.01f)) return true;
            }
            return false;
        }

        // cover, planters, stalls, decals: the boxes standing inside the room
        foreach (GenBox b in st.boxes) {
            if (b.vis >= 0 || b.shadowOnly) continue;
            if (b.x0 < inner.x0 || b.y0 < inner.y0 || b.x1 > inner.x1 || b.y1 > inner.y1) continue;
            if (b.z0 < R.z - .7f || b.z1 < R.z - .05f) continue;
            Vector3 a = ToLayout(b.x0, b.y0, b.z0), c = ToLayout(b.x1, b.y1, b.z1);
            layout.boxes.Add(new RoomLayout.DetailBox {
                min = Vector3.Min(a, c), max = Vector3.Max(a, c),
                top = Tile(b.top), sideX = Tile(swap ? b.sy : b.sx), sideY = Tile(swap ? b.sx : b.sy),
                vines = b.vines, solid = b.z1 - b.z0 > .2f && Blocked(new GRect(b.x0, b.y0, b.x1, b.y1)),
            });
        }
        foreach (GenSprite s in st.sprites) {
            if (!inner.Contains(s.x, s.y) || s.z < R.z - .7f || s.z > R.z + 6f) continue;
            string name = StretchWorld.SpriteNameFor(s);
            if (kit.SpriteIndex(name) < 0) continue;
            layout.props.Add(new RoomLayout.Prop {
                sprite = name, position = ToLayout(s.x, s.y, s.z), hanging = s.hang,
                solid = Blocked(new GRect(s.x - .1f, s.y - .1f, s.x + .1f, s.y + .1f)),
            });
        }
        foreach (GenLight l in st.lights) {
            if (!inner.Contains(l.x, l.y) || l.z < R.z - 1f || l.z > R.z + 8f) continue;
            layout.lights.Add(new RoomLayout.PointLight { position = ToLayout(l.x, l.y, l.z), color = l.color, intensity = l.intensity, radius = l.radius, flicker = l.flicker });
        }
        foreach (GenWire w in st.wires) {
            if (!inner.Contains(w.from.x, w.from.y) || !inner.Contains(w.to.x, w.to.y)) continue;
            layout.wires.Add(new RoomLayout.Wire { from = ToLayout(w.from.x, w.from.y, w.from.z), to = ToLayout(w.to.x, w.to.y, w.to.z), sag = w.sag });
        }
        foreach (GenSpawn s in st.spawns) {
            if (s.room != R.index) continue;
            Vector3 p = ToLayout(s.x, s.y, s.z);
            layout.spawns.Add(new RoomLayout.Spawn { kind = s.kind, wave = s.wave, position = new Vector2(p.x, p.y) });
        }

        layout.displayName = (R.def != null ? R.def.name : R.type) + " (authored)";
        layout.tier = "Soft Stone";
        AreaDef area = st.area;
        layout.look = kit.ComposeLook(Atmosphere.SoftStone, area != null ? area.time : "dusk", area != null ? area.weather : "clear");
        // you come in from the +x side
        layout.playerStart = new Vector2(nx * VoxelGrid.Size - 1f, ny * VoxelGrid.Size * 0.5f);
        layout.noExit = true;
        AssetDatabase.CreateAsset(layout, path);
        AssetDatabase.SaveAssets();
        return layout;
    }
}
