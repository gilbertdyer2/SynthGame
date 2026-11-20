using System.Collections.Generic;
using UnityEngine;

// Static scenery (walls, pillars, cover, locked doors): solid colliders without a rigidbody.
// "Low" obstacles (water channels, drops off a ledge; see LowObstacle) stop anything that walks
// but let shots and lines of fire pass over them.
public static class Obstacles
{
    static readonly HashSet<Collider2D> low = new HashSet<Collider2D>();

    public static void RegisterLow(Collider2D collider) => low.Add(collider);
    public static void UnregisterLow(Collider2D collider) => low.Remove(collider);
    public static bool IsLow(Collider2D collider) => low.Contains(collider);

    // Stops notes and enemy bullets (everything solid that isn't low)
    public static bool BlocksShots(Collider2D collider) => IsObstacle(collider) && !low.Contains(collider);

    static readonly Collider2D[] overlapBuffer = new Collider2D[16];
    static readonly RaycastHit2D[] castBuffer = new RaycastHit2D[16];

    public static bool IsObstacle(Collider2D collider) =>
        collider != null && collider.enabled && !collider.isTrigger && collider.attachedRigidbody == null;

    public static bool OverlapBox(Vector2 center, Vector2 size) {
        int count = Physics2D.OverlapBoxNonAlloc(center, size, 0f, overlapBuffer);
        for (int i = 0; i < count; i++) {
            if (IsObstacle(overlapBuffer[i]))
                return true;
        }
        return false;
    }

    public static bool OverlapCircle(Vector2 center, float radius) {
        int count = Physics2D.OverlapCircleNonAlloc(center, radius, overlapBuffer);
        for (int i = 0; i < count; i++) {
            if (IsObstacle(overlapBuffer[i]))
                return true;
        }
        return false;
    }

    // Distance along direction to the first obstacle, or maxDistance if clear.
    // shots = true ignores low obstacles (a line of fire rather than a walking path).
    public static float CircleCast(Vector2 origin, float radius, Vector2 direction, float maxDistance, bool shots = false) {
        int count = Physics2D.CircleCastNonAlloc(origin, radius, direction, castBuffer, maxDistance);
        float nearest = maxDistance;
        for (int i = 0; i < count; i++) {
            Collider2D hit = castBuffer[i].collider;
            if ((shots ? BlocksShots(hit) : IsObstacle(hit)) && castBuffer[i].distance < nearest)
                nearest = castBuffer[i].distance;
        }
        return nearest;
    }

    public static bool Clear(Vector2 from, Vector2 to, float radius, bool shots = false) {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.001f)
            return true;
        return CircleCast(from, radius, delta / distance, distance, shots) >= distance;
    }
}

// Flow field over a room: Dijkstra distances from the player's cell, so every enemy can
// path around obstacles by stepping toward its lowest-cost neighbour.
public class RoomNavGrid
{
    const int Straight = 10;
    const int Diagonal = 14;
    const int Unreached = int.MaxValue;

    static readonly Vector2Int[] Neighbours = {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    readonly Vector2 origin;
    readonly float cellSize;
    readonly int width;
    readonly int height;
    readonly bool[] blocked;
    readonly int[] cost;
    readonly MinHeap open = new MinHeap();
    Vector2Int targetCell = new Vector2Int(-1, -1);

    public int Width => width;
    public int Height => height;
    public float CellSize => cellSize;

    // clearance inflates obstacles so most enemies don't scrape corners
    public RoomNavGrid(Rect bounds, float cellSize, float clearance) {
        this.cellSize = cellSize;
        origin = bounds.min;
        width = Mathf.Max(1, Mathf.CeilToInt(bounds.width / cellSize));
        height = Mathf.Max(1, Mathf.CeilToInt(bounds.height / cellSize));
        blocked = new bool[width * height];
        cost = new int[width * height];

        Vector2 probe = Vector2.one * (cellSize + clearance * 2f) * 0.95f;
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++)
                blocked[y * width + x] = Obstacles.OverlapBox(CellCenter(x, y), probe);
        }
        for (int i = 0; i < cost.Length; i++)
            cost[i] = Unreached;
    }

    public Vector2 CellCenter(int x, int y) => origin + new Vector2((x + 0.5f) * cellSize, (y + 0.5f) * cellSize);

    public Vector2Int CellOf(Vector2 position) {
        Vector2 local = (position - origin) / cellSize;
        return new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(local.x), 0, width - 1),
                              Mathf.Clamp(Mathf.FloorToInt(local.y), 0, height - 1));
    }

    public bool IsBlocked(Vector2 position) {
        Vector2Int cell = CellOf(position);
        return blocked[cell.y * width + cell.x];
    }

    public bool IsReachable(Vector2 position) {
        Vector2Int cell = CellOf(position);
        return cost[cell.y * width + cell.x] != Unreached;
    }

    // Recomputes the field only when the target moves to a different cell
    public void SetTarget(Vector2 position, bool force = false) {
        Vector2Int cell = CellOf(position);
        if (!force && cell == targetCell)
            return;
        targetCell = cell;

        for (int i = 0; i < cost.Length; i++)
            cost[i] = Unreached;
        open.Clear();

        // Seed the target and its open neighbours: the player may stand inside the
        // inflated margin next to a wall
        Seed(cell.x, cell.y);
        foreach (var offset in Neighbours)
            Seed(cell.x + offset.x, cell.y + offset.y);

        while (open.Count > 0) {
            open.Pop(out int index, out int distance);
            if (distance > cost[index])
                continue;
            int cx = index % width, cy = index / width;
            for (int n = 0; n < Neighbours.Length; n++) {
                int nx = cx + Neighbours[n].x, ny = cy + Neighbours[n].y;
                if (!Passable(nx, ny))
                    continue;
                bool diagonal = n >= 4;
                // No corner cutting
                if (diagonal && (!Passable(cx + Neighbours[n].x, cy) || !Passable(cx, cy + Neighbours[n].y)))
                    continue;
                int next = distance + (diagonal ? Diagonal : Straight);
                int nIndex = ny * width + nx;
                if (next < cost[nIndex]) {
                    cost[nIndex] = next;
                    open.Push(nIndex, next);
                }
            }
        }
    }

    void Seed(int x, int y) {
        if (x < 0 || y < 0 || x >= width || y >= height)
            return;
        int index = y * width + x;
        if (blocked[index] && (x != targetCell.x || y != targetCell.y))
            return;
        cost[index] = 0;
        open.Push(index, 0);
    }

    bool Passable(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && !blocked[y * width + x];

    // Unit direction toward the target along the field; zero if this spot can't reach it
    public Vector2 DirectionToTarget(Vector2 position) {
        Vector2Int cell = CellOf(position);
        int best = cost[cell.y * width + cell.x];
        Vector2 bestCenter = Vector2.zero;
        bool found = false;
        for (int n = 0; n < Neighbours.Length; n++) {
            int nx = cell.x + Neighbours[n].x, ny = cell.y + Neighbours[n].y;
            if (!Passable(nx, ny))
                continue;
            if (n >= 4 && (!Passable(cell.x + Neighbours[n].x, cell.y) || !Passable(cell.x, cell.y + Neighbours[n].y)))
                continue;
            int c = cost[ny * width + nx];
            if (c < best) {
                best = c;
                bestCenter = CellCenter(nx, ny);
                found = true;
            }
        }
        if (!found)
            return Vector2.zero;
        return (bestCenter - position).normalized;
    }

    class MinHeap
    {
        readonly List<int> items = new List<int>();
        readonly List<int> keys = new List<int>();

        public int Count => items.Count;

        public void Clear() {
            items.Clear();
            keys.Clear();
        }

        public void Push(int item, int key) {
            items.Add(item);
            keys.Add(key);
            int i = items.Count - 1;
            while (i > 0) {
                int parent = (i - 1) / 2;
                if (keys[parent] <= keys[i])
                    break;
                Swap(i, parent);
                i = parent;
            }
        }

        public void Pop(out int item, out int key) {
            item = items[0];
            key = keys[0];
            int last = items.Count - 1;
            items[0] = items[last];
            keys[0] = keys[last];
            items.RemoveAt(last);
            keys.RemoveAt(last);
            int i = 0;
            while (true) {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < items.Count && keys[left] < keys[smallest]) smallest = left;
                if (right < items.Count && keys[right] < keys[smallest]) smallest = right;
                if (smallest == i)
                    break;
                Swap(i, smallest);
                i = smallest;
            }
        }

        void Swap(int a, int b) {
            (items[a], items[b]) = (items[b], items[a]);
            (keys[a], keys[b]) = (keys[b], keys[a]);
        }
    }
}
