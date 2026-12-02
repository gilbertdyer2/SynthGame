using System.Collections.Generic;
using UnityEngine;

// Where an authored room (a RoomLayout used as a variant of a room type) lands in a stretch.
// Variants are authored like any room (floor at height 0, travel along +x: you enter from the +x
// side and leave through the back edges). A room on the y axis uses the layout mirrored across the
// screen's vertical (x and y swapped in generator space), which keeps front edges in front.
public struct VariantPlacement
{
    public Rect floor;        // the layout's floor bounds (layout space)
    public GRect room;        // the room it fills (generator space)
    public float z;
    public bool swap;

    // Layout point (x, y on the floor, z up) to generator space
    public Vector3 Point(Vector3 p) {
        float gx = p.x, gy = -p.y;
        float bx0 = floor.xMin, top = floor.yMax;
        if (!swap)
            return new Vector3(gx - bx0 + room.x0, gy + top + room.y0, p.z + z);
        return new Vector3(gy + top + room.x0, gx - bx0 + room.y0, p.z + z);
    }

    // Layout point to the game's world (height = -Z)
    public Vector3 World(Vector3 p) {
        Vector3 g = Point(p);
        return GenSpace.ToWorld(g.x, g.y, g.z);
    }

    // Translation applied to the (possibly mirrored) layout grid to put it in the world
    public Vector3 GridOffset {
        get {
            if (!swap)
                return new Vector3(room.x0 - floor.xMin, -(floor.yMax + room.y0), -z);
            return new Vector3(floor.yMax + room.x0, floor.xMin - room.y0, -z);
        }
    }

    // Layout rect (metres) to a generator-space rect
    public GRect RectOf(Rect r) {
        Vector3 a = Point(new Vector3(r.xMin, r.yMin, 0f)), b = Point(new Vector3(r.xMax, r.yMax, 0f));
        return new GRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }
}

// A variant's voxels and contents to build into the stretch (StretchWorld meshes them)
public class VoxelStamp
{
    public int room;
    public RoomLayout layout;
    public VariantPlacement placement;
    public List<GRect> clear = new List<GRect>();    // generator space: kept free of authored blocks
}

public static class RoomVariants
{
    public static Rect FloorBounds(RoomLayout layout) {
        if (layout == null)
            return new Rect();
        return new RoomMap(layout.LoadGrid()).FloorBounds();
    }

    public static VariantPlacement Place(RoomLayout layout, GRect room, float z, bool swap) =>
        new VariantPlacement { floor = FloorBounds(layout), room = room, z = z, swap = swap };

    // The layout's grid as it stands in the world (mirrored when swapped), without blocks in the
    // clear zones; positions are relative to placement.GridOffset
    public static VoxelGrid WorldGrid(RoomLayout layout, VariantPlacement place, IList<GRect> clear) {
        VoxelGrid source = layout.LoadGrid();
        var grid = new VoxelGrid();
        Vector3 offset = place.GridOffset;
        Vector3Int min = source.Min, max = source.Max;
        for (int x = min.x; x < max.x; x++) {
            for (int y = min.y; y < max.y; y++) {
                int tx = place.swap ? -y - 1 : x, ty = place.swap ? -x - 1 : y;
                // centre of the column in the world -> generator space for the clear test
                float wx = (tx + .5f) * VoxelGrid.Size + offset.x, wy = (ty + .5f) * VoxelGrid.Size + offset.y;
                bool cleared = false;
                if (clear != null) {
                    foreach (GRect c in clear) {
                        if (c.Contains(wx, -wy)) { cleared = true; break; }
                    }
                }
                for (int z = min.z; z < max.z; z++) {
                    ushort v = source.Get(x, y, z);
                    if (VoxelGrid.BlockOf(v) == 0 || (cleared && z >= 0))
                        continue;
                    grid.Set(tx, ty, z, v);
                }
            }
        }
        return grid;
    }

    // Detail boxes of the layout as they stand in the world (relative to GridOffset)
    public static List<RoomLayout.DetailBox> WorldBoxes(RoomLayout layout, VariantPlacement place) {
        var list = new List<RoomLayout.DetailBox>();
        foreach (RoomLayout.DetailBox b in layout.boxes) {
            if (!place.swap) {
                list.Add(b);
                continue;
            }
            Vector3 mn = Vector3.Min(b.min, b.max), mx = Vector3.Max(b.min, b.max);
            list.Add(new RoomLayout.DetailBox {
                min = new Vector3(-mx.y, -mx.x, mn.z), max = new Vector3(-mn.y, -mn.x, mx.z),
                top = b.top, sideX = b.sideY, sideY = b.sideX, vines = b.vines, solid = b.solid,
            });
        }
        return list;
    }

    // Layout position (z up) relative to GridOffset, mirrored when swapped, height as -Z
    public static Vector3 LocalPoint(Vector3 p, bool swap) => swap ? new Vector3(-p.y, -p.x, -p.z) : new Vector3(p.x, p.y, -p.z);

    // What blocks walking in the variant, as blockers of the room (generator space)
    public static void AddBlockers(StretchRoom R, RoomLayout layout, VariantPlacement place, List<GRect> clear) {
        CityKit kit = CityKit.Default;
        VoxelGrid grid = layout.LoadGrid();
        RoomMap map = RoomMap.ForPlay(layout, kit, false);
        Rect floor = place.floor;
        for (int x = map.Min.x; x < map.Min.x + map.Dimensions.x; x++) {
            for (int y = map.Min.y; y < map.Min.y + map.Dimensions.y; y++) {
                var cellRect = new Rect(x * VoxelGrid.Size, y * VoxelGrid.Size, VoxelGrid.Size, VoxelGrid.Size);
                if (!floor.Overlaps(cellRect))
                    continue;
                RoomMap.Kind k = map.At(x, y);
                if (k == RoomMap.Kind.Floor)
                    continue;
                GRect g = place.RectOf(cellRect);
                if (clear.Exists(c => c.Contains(g.Cx, g.Cy)))
                    continue;
                if (k == RoomMap.Kind.Pit) {
                    R.low.Add(g);
                    continue;
                }
                int solid = 0;
                for (int z = 0; z < RoomMap.ObstacleCells; z++) {
                    if (grid.Solid(x, y, z)) solid = z + 1;
                }
                R.obs.Add(new Blocker(g, solid >= 3 ? BlockKind.Tall : BlockKind.Low));
            }
        }
    }
}
