using System;
using UnityEngine;

// A block of voxels addressed in room cell coordinates: x and y on the ground, z up, each
// cell VoxelGrid.Size metres. Cell z = 0 sits on the ground plane, so z = -1 is the floor
// itself. A voxel is 16 bits: the block id (0 = empty) in the low byte and overlay flags
// (bits 8-9: vine level) in the high byte. Pure data, no scene dependencies.
public class VoxelGrid
{
    public const float Size = 0.5f;
    public const int MaxFootprint = 512;
    public const int MaxHeight = 160;
    const int GrowPadding = 8;

    public Vector3Int Min { get; private set; }
    public Vector3Int Dimensions { get; private set; }
    ushort[] cells;

    public VoxelGrid() : this(Vector3Int.zero, Vector3Int.zero) { }

    public VoxelGrid(Vector3Int min, Vector3Int dimensions) {
        Min = min;
        Dimensions = dimensions;
        cells = new ushort[dimensions.x * dimensions.y * dimensions.z];
    }

    public Vector3Int Max => Min + Dimensions;
    public bool IsEmpty => cells.Length == 0;

    int Index(int x, int y, int z) => ((x - Min.x) * Dimensions.y + (y - Min.y)) * Dimensions.z + (z - Min.z);

    public bool Contains(int x, int y, int z) =>
        x >= Min.x && y >= Min.y && z >= Min.z && x < Min.x + Dimensions.x && y < Min.y + Dimensions.y && z < Min.z + Dimensions.z;

    public ushort Get(int x, int y, int z) => Contains(x, y, z) ? cells[Index(x, y, z)] : (ushort)0;
    public ushort Get(Vector3Int c) => Get(c.x, c.y, c.z);
    public int Block(int x, int y, int z) => Get(x, y, z) & 0xFF;
    public bool Solid(int x, int y, int z) => (Get(x, y, z) & 0xFF) != 0;
    public static int BlockOf(ushort voxel) => voxel & 0xFF;
    public static int VinesOf(ushort voxel) => (voxel >> 8) & 3;
    public static ushort Make(int block, int vines = 0) => (ushort)((block & 0xFF) | ((vines & 3) << 8));

    // Sets one voxel, growing the grid when the cell lies outside it. Returns false when the
    // cell is beyond the size limits (or nothing changed).
    public bool Set(int x, int y, int z, ushort value) {
        if (!Contains(x, y, z)) {
            if (value == 0 || !Grow(new Vector3Int(x, y, z), new Vector3Int(x + 1, y + 1, z + 1)))
                return false;
        }
        int index = Index(x, y, z);
        if (cells[index] == value)
            return false;
        cells[index] = value;
        return true;
    }

    public bool Set(Vector3Int c, ushort value) => Set(c.x, c.y, c.z, value);

    // Fills the cells from min (inclusive) to max (exclusive)
    public void Fill(Vector3Int min, Vector3Int max, ushort value) {
        if (max.x <= min.x || max.y <= min.y || max.z <= min.z)
            return;
        if (value != 0 && !Grow(min, max))
            return;
        for (int x = Mathf.Max(min.x, Min.x); x < Mathf.Min(max.x, Max.x); x++) {
            for (int y = Mathf.Max(min.y, Min.y); y < Mathf.Min(max.y, Max.y); y++) {
                for (int z = Mathf.Max(min.z, Min.z); z < Mathf.Min(max.z, Max.z); z++)
                    cells[Index(x, y, z)] = value;
            }
        }
    }

    // Makes sure the box min..max (exclusive) is inside the grid
    bool Grow(Vector3Int min, Vector3Int max) {
        if (IsEmpty) {
            Vector3Int d = max - min;
            if (d.x > MaxFootprint || d.y > MaxFootprint || d.z > MaxHeight)
                return false;
            Min = min;
            Dimensions = d;
            cells = new ushort[d.x * d.y * d.z];
            return true;
        }
        if (min.x >= Min.x && min.y >= Min.y && min.z >= Min.z && max.x <= Max.x && max.y <= Max.y && max.z <= Max.z)
            return true;
        // Grow with some slack so painting outwards doesn't reallocate on every cell
        for (int pad = GrowPadding; pad >= 0; pad -= GrowPadding) {
            Vector3Int newMin = Min, newMax = Max;
            for (int a = 0; a < 3; a++) {
                int slack = a == 2 ? pad / 2 : pad;
                if (min[a] < Min[a]) newMin[a] = min[a] - slack;
                if (max[a] > Max[a]) newMax[a] = max[a] + slack;
            }
            Vector3Int d = newMax - newMin;
            if (d.x > MaxFootprint || d.y > MaxFootprint || d.z > MaxHeight)
                continue;
            Resize(newMin, d);
            return true;
        }
        return false;
    }

    void Resize(Vector3Int newMin, Vector3Int newDimensions) {
        var resized = new ushort[newDimensions.x * newDimensions.y * newDimensions.z];
        Vector3Int from = Vector3Int.Max(Min, newMin), to = Vector3Int.Min(Max, newMin + newDimensions);
        for (int x = from.x; x < to.x; x++) {
            for (int y = from.y; y < to.y; y++) {
                int source = Index(x, y, from.z);
                int target = ((x - newMin.x) * newDimensions.y + (y - newMin.y)) * newDimensions.z + (from.z - newMin.z);
                Array.Copy(cells, source, resized, target, to.z - from.z);
            }
        }
        Min = newMin;
        Dimensions = newDimensions;
        cells = resized;
    }

    // Shrinks the grid to the voxels in use
    public void Trim() {
        Vector3Int lo = Max, hi = Min;
        bool any = false;
        for (int x = Min.x; x < Max.x; x++) {
            for (int y = Min.y; y < Max.y; y++) {
                for (int z = Min.z; z < Max.z; z++) {
                    if (cells[Index(x, y, z)] == 0)
                        continue;
                    any = true;
                    lo = Vector3Int.Min(lo, new Vector3Int(x, y, z));
                    hi = Vector3Int.Max(hi, new Vector3Int(x + 1, y + 1, z + 1));
                }
            }
        }
        if (!any) {
            Min = Vector3Int.zero;
            Dimensions = Vector3Int.zero;
            cells = new ushort[0];
        }
        else if (lo != Min || hi != Max)
            Resize(lo, hi - lo);
    }

    public int CountSolid() {
        int count = 0;
        foreach (ushort cell in cells) {
            if ((cell & 0xFF) != 0)
                count++;
        }
        return count;
    }

    // Highest solid cell in a column at or below `from` (exclusive top), or int.MinValue
    public int TopBelow(int x, int y, int from) {
        for (int z = Mathf.Min(from, Max.z) - 1; z >= Min.z; z--) {
            if (Solid(x, y, z))
                return z;
        }
        return int.MinValue;
    }

    // ---------------------------------------------------------------- storage

    // Run-length encoding in storage order (columns are contiguous, so rooms compress well):
    // repeated [value lo, value hi, count lo, count hi]
    public byte[] Encode() {
        var bytes = new System.Collections.Generic.List<byte>(4096);
        int i = 0;
        while (i < cells.Length) {
            ushort value = cells[i];
            int run = 1;
            while (i + run < cells.Length && cells[i + run] == value && run < 65535)
                run++;
            bytes.Add((byte)value);
            bytes.Add((byte)(value >> 8));
            bytes.Add((byte)run);
            bytes.Add((byte)(run >> 8));
            i += run;
        }
        return bytes.ToArray();
    }

    public static VoxelGrid Decode(Vector3Int min, Vector3Int dimensions, byte[] data) {
        var grid = new VoxelGrid(min, dimensions);
        if (data == null)
            return grid;
        int i = 0;
        for (int p = 0; p + 3 < data.Length; p += 4) {
            ushort value = (ushort)(data[p] | (data[p + 1] << 8));
            int run = data[p + 2] | (data[p + 3] << 8);
            if (i + run > grid.cells.Length)
                run = grid.cells.Length - i;
            if (value != 0) {
                for (int n = 0; n < run; n++)
                    grid.cells[i + n] = value;
            }
            i += run;
        }
        return grid;
    }

    // ---------------------------------------------------------------- picking

    // Walks a ray (origin and direction in metres, room space with z up) through the grid.
    // On a hit, `cell` is the solid voxel and `normal` the face that was entered.
    public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out Vector3Int cell, out Vector3Int normal) {
        cell = Vector3Int.zero;
        normal = Vector3Int.zero;
        if (IsEmpty || direction.sqrMagnitude < 1e-12f)
            return false;
        direction.Normalize();

        // Clip to the grid's box first so far-away cameras don't walk thousands of cells
        Vector3 lo = (Vector3)Min * Size, hi = (Vector3)Max * Size;
        float tEnter = 0f, tExit = maxDistance;
        for (int a = 0; a < 3; a++) {
            if (Mathf.Abs(direction[a]) < 1e-9f) {
                if (origin[a] < lo[a] || origin[a] > hi[a])
                    return false;
                continue;
            }
            float t0 = (lo[a] - origin[a]) / direction[a], t1 = (hi[a] - origin[a]) / direction[a];
            if (t0 > t1) (t0, t1) = (t1, t0);
            tEnter = Mathf.Max(tEnter, t0);
            tExit = Mathf.Min(tExit, t1);
        }
        if (tEnter > tExit)
            return false;

        Vector3 p = (origin + direction * (tEnter + 1e-4f)) / Size;
        var c = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
        var step = new Vector3Int(direction.x > 0 ? 1 : -1, direction.y > 0 ? 1 : -1, direction.z > 0 ? 1 : -1);
        Vector3 tMax = Vector3.zero, tDelta = Vector3.zero;
        for (int a = 0; a < 3; a++) {
            if (Mathf.Abs(direction[a]) < 1e-9f) {
                tMax[a] = float.PositiveInfinity;
                tDelta[a] = float.PositiveInfinity;
            }
            else {
                float boundary = c[a] + (step[a] > 0 ? 1 : 0);
                tMax[a] = (boundary - p[a]) / direction[a];
                tDelta[a] = Mathf.Abs(1f / direction[a]);
            }
        }

        float limit = (tExit - tEnter) / Size + 2f;
        Vector3Int entered = Vector3Int.zero;
        float travelled = 0f;
        while (travelled <= limit) {
            if (Solid(c.x, c.y, c.z)) {
                cell = c;
                normal = entered;
                return true;
            }
            int axis = tMax.x < tMax.y ? (tMax.x < tMax.z ? 0 : 2) : (tMax.y < tMax.z ? 1 : 2);
            travelled = tMax[axis];
            tMax[axis] += tDelta[axis];
            c[axis] += step[axis];
            entered = Vector3Int.zero;
            entered[axis] = -step[axis];
        }
        return false;
    }
}
