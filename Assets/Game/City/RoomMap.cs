using System.Collections.Generic;
using UnityEngine;

// What each ground cell of a voxel room means for gameplay, worked out from its column:
//   Obstacle  something solid in the first two metres above the ground (walls, cover, planters)
//   Floor     solid directly under the ground plane with headroom above
//   Pit       nothing to stand on (water channels, the drop off a ledge): blocks walking only
// Overhead voxels (two metres up and higher) never collide. Pure data, used by the room
// builder for colliders and by the importer/editor to place spawns on reachable floor.
public class RoomMap
{
    public enum Kind : byte { Pit, Floor, Obstacle }

    // Cells from the ground up that make a column an obstacle (4 x 0.5 m = 2 m)
    public const int ObstacleCells = 4;

    public Vector2Int Min { get; }
    public Vector2Int Dimensions { get; }
    readonly Kind[] kinds;

    public RoomMap(VoxelGrid grid, int pad = 2) {
        Min = new Vector2Int(grid.Min.x - pad, grid.Min.y - pad);
        Dimensions = new Vector2Int(grid.Dimensions.x + pad * 2, grid.Dimensions.y + pad * 2);
        kinds = new Kind[Dimensions.x * Dimensions.y];
        for (int x = 0; x < Dimensions.x; x++) {
            for (int y = 0; y < Dimensions.y; y++)
                kinds[y * Dimensions.x + x] = Classify(grid, Min.x + x, Min.y + y);
        }
    }

    public static Kind Classify(VoxelGrid grid, int x, int y) {
        for (int z = 0; z < ObstacleCells; z++) {
            if (grid.Solid(x, y, z))
                return Kind.Obstacle;
        }
        return grid.Solid(x, y, -1) ? Kind.Floor : Kind.Pit;
    }

    // The map as play sees it: the voxels plus what else gets a collider (solid props, solid
    // detail boxes and, optionally, the locked exit gate). Used to place and validate spawns.
    public static RoomMap ForPlay(RoomLayout layout, CityKit kit, bool withExit = true) {
        var map = new RoomMap(layout.LoadGrid());
        foreach (RoomLayout.Prop prop in layout.props) {
            if (!prop.solid)
                continue;
            int sprite = kit != null ? kit.SpriteIndex(prop.sprite) : -1;
            float radius = sprite >= 0 && kit.sprites[sprite].solidRadius > 0f ? kit.sprites[sprite].solidRadius : 0.3f;
            map.Block(Rect.MinMaxRect(prop.position.x - radius, prop.position.y - radius, prop.position.x + radius, prop.position.y + radius));
        }
        foreach (RoomLayout.DetailBox box in layout.boxes) {
            if (box.solid)
                map.Block(Rect.MinMaxRect(Mathf.Min(box.min.x, box.max.x), Mathf.Min(box.min.y, box.max.y), Mathf.Max(box.min.x, box.max.x), Mathf.Max(box.min.y, box.max.y)));
        }
        if (withExit && !layout.noExit) {
            bool turned = Mathf.Abs(Mathf.DeltaAngle(layout.exitRotation, 90f)) < 45f || Mathf.Abs(Mathf.DeltaAngle(layout.exitRotation, 270f)) < 45f;
            Vector2 half = turned ? new Vector2(1.2f, 0.4f) : new Vector2(0.4f, 1.2f);
            map.Block(new Rect(layout.exitPosition - half, half * 2f));
        }
        return map;
    }

    // Marks every cell the rectangle (metres) touches as an obstacle
    public void Block(Rect area) {
        for (int x = Mathf.FloorToInt(area.xMin / VoxelGrid.Size); x <= Mathf.FloorToInt((area.xMax - 1e-4f) / VoxelGrid.Size); x++) {
            for (int y = Mathf.FloorToInt(area.yMin / VoxelGrid.Size); y <= Mathf.FloorToInt((area.yMax - 1e-4f) / VoxelGrid.Size); y++) {
                if (Contains(x, y))
                    kinds[(y - Min.y) * Dimensions.x + (x - Min.x)] = Kind.Obstacle;
            }
        }
    }

    public bool Contains(int x, int y) => x >= Min.x && y >= Min.y && x < Min.x + Dimensions.x && y < Min.y + Dimensions.y;
    public Kind At(int x, int y) => Contains(x, y) ? kinds[(y - Min.y) * Dimensions.x + (x - Min.x)] : Kind.Pit;
    public static Vector2Int CellOf(Vector2 position) =>
        new Vector2Int(Mathf.FloorToInt(position.x / VoxelGrid.Size), Mathf.FloorToInt(position.y / VoxelGrid.Size));
    public static Vector2 Center(Vector2Int cell) => new Vector2((cell.x + 0.5f) * VoxelGrid.Size, (cell.y + 0.5f) * VoxelGrid.Size);

    // True when every cell within `clearance` cells is floor
    public bool Open(int x, int y, int clearance) {
        for (int dx = -clearance; dx <= clearance; dx++) {
            for (int dy = -clearance; dy <= clearance; dy++) {
                if (At(x + dx, y + dy) != Kind.Floor)
                    return false;
            }
        }
        return true;
    }

    // Bounding rectangle of all floor cells, in metres (zero-sized when there is no floor)
    public Rect FloorBounds() {
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        for (int x = Min.x; x < Min.x + Dimensions.x; x++) {
            for (int y = Min.y; y < Min.y + Dimensions.y; y++) {
                if (At(x, y) != Kind.Floor)
                    continue;
                x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y);
                x1 = Mathf.Max(x1, x + 1); y1 = Mathf.Max(y1, y + 1);
            }
        }
        if (x0 > x1)
            return new Rect(0f, 0f, 0f, 0f);
        return Rect.MinMaxRect(x0 * VoxelGrid.Size, y0 * VoxelGrid.Size, x1 * VoxelGrid.Size, y1 * VoxelGrid.Size);
    }

    // Walking distance (in cells, 4-connected) from `start` over floor cells with the given
    // clearance; -1 where unreachable. The start snaps to the nearest open cell.
    public int[] Distances(Vector2 start, int clearance, out Vector2Int origin) {
        var distance = new int[kinds.Length];
        for (int i = 0; i < distance.Length; i++)
            distance[i] = -1;
        origin = CellOf(start);
        if (!NearestOpen(start, clearance, null, out origin))
            return distance;
        var queue = new Queue<Vector2Int>();
        distance[Index(origin)] = 0;
        queue.Enqueue(origin);
        while (queue.Count > 0) {
            Vector2Int c = queue.Dequeue();
            int d = distance[Index(c)];
            for (int n = 0; n < 4; n++) {
                var next = new Vector2Int(c.x + (n == 0 ? 1 : n == 1 ? -1 : 0), c.y + (n == 2 ? 1 : n == 3 ? -1 : 0));
                if (!Contains(next.x, next.y) || distance[Index(next)] >= 0 || !Open(next.x, next.y, clearance))
                    continue;
                distance[Index(next)] = d + 1;
                queue.Enqueue(next);
            }
        }
        return distance;
    }

    public int Index(Vector2Int cell) => (cell.y - Min.y) * Dimensions.x + (cell.x - Min.x);

    // Nearest open floor cell to a position; with `reachable` (from Distances) only cells
    // that can be walked to count
    public bool NearestOpen(Vector2 position, int clearance, int[] reachable, out Vector2Int cell) {
        cell = CellOf(position);
        float best = float.MaxValue;
        bool found = false;
        for (int x = Min.x; x < Min.x + Dimensions.x; x++) {
            for (int y = Min.y; y < Min.y + Dimensions.y; y++) {
                var c = new Vector2Int(x, y);
                if (reachable != null ? reachable[Index(c)] < 0 : !Open(x, y, clearance))
                    continue;
                float d = (Center(c) - position).sqrMagnitude;
                if (d < best) {
                    best = d;
                    cell = c;
                    found = true;
                }
            }
        }
        return found;
    }

    // Greedy cover of all cells of one kind with rectangles (cell coordinates). With
    // nearFloor > 0 only cells within that many cells of a floor cell are covered, which keeps
    // the ring of pit colliders around a room small.
    public List<RectInt> Rectangles(Kind kind, int nearFloor = 0) {
        int w = Dimensions.x, h = Dimensions.y;
        var wanted = new bool[w * h];
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                if (kinds[y * w + x] != kind)
                    continue;
                wanted[y * w + x] = nearFloor <= 0 || FloorWithin(Min.x + x, Min.y + y, nearFloor);
            }
        }
        var rects = new List<RectInt>();
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                if (!wanted[y * w + x])
                    continue;
                int width = 1;
                while (x + width < w && wanted[y * w + x + width])
                    width++;
                int height = 1;
                while (y + height < h && RowWanted(wanted, w, x, y + height, width))
                    height++;
                for (int yy = y; yy < y + height; yy++) {
                    for (int xx = x; xx < x + width; xx++)
                        wanted[yy * w + xx] = false;
                }
                rects.Add(new RectInt(Min.x + x, Min.y + y, width, height));
            }
        }
        return rects;
    }

    static bool RowWanted(bool[] wanted, int w, int x, int y, int width) {
        for (int i = 0; i < width; i++) {
            if (!wanted[y * w + x + i])
                return false;
        }
        return true;
    }

    bool FloorWithin(int x, int y, int range) {
        for (int dx = -range; dx <= range; dx++) {
            for (int dy = -range; dy <= range; dy++) {
                if (At(x + dx, y + dy) == Kind.Floor)
                    return true;
            }
        }
        return false;
    }
}
