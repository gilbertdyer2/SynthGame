using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Turns voxels and detail boxes into meshes for the CityBlock shader. Faces are split so each
// quad lies inside one 2 m tile cell: uv0 is the position inside that tile in texels (8 per
// metre, anchored to the room so tiles line up across blocks) and uv1.x the atlas slot.
// Vertex colour carries baked occlusion, contact grime and lit-roof-edge flags; uv1.yzw carry
// what the shader's vine overlay needs. The game camera never turns, so by default only the
// faces it can see (top, +X, -Y) are built; the room editor asks for all sides.
public class VoxelMesher
{
    public const int ChunkSize = 16;
    const float S = VoxelGrid.Size;
    const float TexelsPerMetre = 8f;
    const float TileMetres = 2f;
    static readonly float[] Occlusion = { 1f, 0.72f, 0.5f, 0.34f };
    static readonly float[] VineAmount = { 0f, 0.22f, 0.4f, 0.6f };

    readonly CityKit kit;
    readonly int[] topTile, sideXTile, sideYTile;

    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector3> normals = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Vector4> data = new List<Vector4>();
    readonly List<Color32> colors = new List<Color32>();
    readonly List<int> triangles = new List<int>();

    public VoxelMesher(CityKit kit) {
        this.kit = kit;
        int count = Mathf.Max(1, kit.blocks.Count);
        topTile = new int[count];
        sideXTile = new int[count];
        sideYTile = new int[count];
        for (int i = 1; i < kit.blocks.Count; i++) {
            topTile[i] = kit.TileIndex(kit.blocks[i].top);
            sideXTile[i] = kit.TileIndex(kit.blocks[i].sideX);
            sideYTile[i] = kit.TileIndex(kit.blocks[i].sideY);
        }
    }

    void Begin() {
        vertices.Clear();
        normals.Clear();
        uvs.Clear();
        data.Clear();
        colors.Clear();
        triangles.Clear();
    }

    // Writes the collected faces into `mesh` (created if null); returns null when there are none
    Mesh End(Mesh mesh, string name) {
        if (vertices.Count == 0) {
            if (mesh != null)
                mesh.Clear();
            return mesh;
        }
        if (mesh == null)
            mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, data);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static int Mod(int a, int m) => ((a % m) + m) % m;
    static int FloorDiv(int a, int m) => Mathf.FloorToInt((float)a / m);

    // ---------------------------------------------------------------- voxels

    // Mesh for the columns of chunk (cx, cy); positions are in room-local space (height = -z)
    public Mesh BuildChunk(VoxelGrid grid, int cx, int cy, bool allFaces, Mesh reuse = null) {
        Begin();
        int x0 = Mathf.Max(grid.Min.x, cx * ChunkSize), x1 = Mathf.Min(grid.Max.x, (cx + 1) * ChunkSize);
        int y0 = Mathf.Max(grid.Min.y, cy * ChunkSize), y1 = Mathf.Min(grid.Max.y, (cy + 1) * ChunkSize);
        for (int x = x0; x < x1; x++) {
            for (int y = y0; y < y1; y++) {
                for (int z = grid.Min.z; z < grid.Max.z; z++) {
                    ushort voxel = grid.Get(x, y, z);
                    int block = VoxelGrid.BlockOf(voxel);
                    if (block == 0 || block >= topTile.Length)
                        continue;
                    float vines = VineAmount[VoxelGrid.VinesOf(voxel)];
                    if (!grid.Solid(x, y, z + 1))
                        Top(grid, x, y, z, block);
                    if (!grid.Solid(x + 1, y, z))
                        Side(grid, x, y, z, block, 1, 0, vines);
                    if (!grid.Solid(x, y - 1, z))
                        Side(grid, x, y, z, block, 0, -1, vines);
                    if (allFaces) {
                        if (!grid.Solid(x - 1, y, z))
                            Side(grid, x, y, z, block, -1, 0, vines);
                        if (!grid.Solid(x, y + 1, z))
                            Side(grid, x, y, z, block, 0, 1, vines);
                    }
                }
            }
        }
        return End(reuse, "Voxel Chunk " + cx + "," + cy);
    }

    // Classic voxel occlusion: how boxed in a face corner is by its three neighbours in the
    // layer of air in front of the face
    static int Corner(bool side1, bool side2, bool corner) => side1 && side2 ? 3 : (side1 ? 1 : 0) + (side2 ? 1 : 0) + (corner ? 1 : 0);

    void Top(VoxelGrid grid, int x, int y, int z, int block) {
        int az = z + 1;
        float h = (z + 1) * S;
        int tile = topTile[block];
        int slot = kit.SlotFor(tile, FloorDiv(x, 4), FloorDiv(y, 4), block);
        float u0 = Mod(x, 4) * 4f, v0 = Mod(y, 4) * 4f;
        // Lit edges face the camera: +X and -Y
        bool edgeX = !grid.Solid(x + 1, y, z), edgeY = !grid.Solid(x, y - 1, z);
        int start = vertices.Count;
        for (int i = 0; i < 4; i++) {
            int dx = i == 1 || i == 2 ? 1 : 0, dy = i >= 2 ? 1 : 0;
            int sx = dx * 2 - 1, sy = dy * 2 - 1;
            int level = Corner(grid.Solid(x + sx, y, az), grid.Solid(x, y + sy, az), grid.Solid(x + sx, y + sy, az));
            vertices.Add(new Vector3((x + dx) * S, (y + dy) * S, -h));
            normals.Add(new Vector3(0f, 0f, -1f));
            uvs.Add(new Vector2(u0 + dx * 4f, v0 + dy * 4f));
            data.Add(new Vector4(slot, 0f, 0f, 0f));
            colors.Add(new Color(Occlusion[level], 0f, edgeX && dx == 1 ? 1f : 0f, edgeY && dy == 0 ? 1f : 0f));
        }
        Triangles(start, new Vector3(0f, 0f, -1f));
    }

    // A vertical face with ground normal (nx, ny)
    void Side(VoxelGrid grid, int x, int y, int z, int block, int nx, int ny, float vines) {
        bool alongY = nx != 0;
        int tile = alongY ? sideXTile[block] : sideYTile[block];
        // u runs along the wall: -y for X faces, +x for Y faces (as the lookbook maps them)
        int uCell = alongY ? -(y + 1) : x;
        int slot = kit.SlotFor(tile, FloorDiv(uCell, 4), FloorDiv(z, 4), block + (alongY ? 0 : 11));
        float u0 = Mod(uCell, 4) * 4f, v0 = Mod(z, 4) * 4f;

        // How far this voxel is below the top of its wall, and how tall the wall is (vines)
        int topZ = z;
        while (topZ - z < 48 && grid.Solid(x, y, topZ + 1))
            topZ++;
        int bottomZ = z;
        while (z - bottomZ < 48 && grid.Solid(x, y, bottomZ - 1))
            bottomZ--;
        float below = (topZ - z) * S, wallHeight = Mathf.Min((topZ - bottomZ + 1) * S, 14f);
        // Grime where the wall meets something to stand on
        bool grime = grid.Solid(x + nx, y + ny, z - 1);

        int ax = x + nx, ay = y + ny;
        float px = nx > 0 ? (x + 1) * S : x * S, py = ny > 0 ? (y + 1) * S : y * S;
        var normal = new Vector3(nx, ny, 0f);
        int start = vertices.Count;
        for (int i = 0; i < 4; i++) {
            int du = i == 1 || i == 2 ? 1 : 0, dv = i >= 2 ? 1 : 0;
            int su = du * 2 - 1, sv = dv * 2 - 1;
            // Step along the wall in cell space for this corner
            int tx = alongY ? 0 : su, ty = alongY ? -su : 0;
            int level = Corner(grid.Solid(ax + tx, ay + ty, z), grid.Solid(ax, ay, z + sv), grid.Solid(ax + tx, ay + ty, z + sv));
            Vector3 position = alongY
                ? new Vector3(px, (y + 1 - du) * S, -(z + dv) * S)
                : new Vector3((x + du) * S, py, -(z + dv) * S);
            vertices.Add(position);
            normals.Add(normal);
            uvs.Add(new Vector2(u0 + du * 4f, v0 + dv * 4f));
            data.Add(new Vector4(slot, vines, below + (1 - dv) * S, wallHeight));
            colors.Add(new Color(Occlusion[level], grime && dv == 0 ? 1f : 0f, 0f, 0f));
        }
        Triangles(start, normal);
    }

    // Two triangles for the last four vertices, wound to face `normal`, split along the
    // diagonal that keeps the occlusion gradient smooth
    void Triangles(int start, Vector3 normal) {
        Vector3 a = vertices[start], b = vertices[start + 1], c = vertices[start + 2];
        bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
        bool diagonal = colors[start].r + colors[start + 2].r < colors[start + 1].r + colors[start + 3].r;
        int[] order = diagonal ? new[] { 1, 2, 3, 1, 3, 0 } : new[] { 0, 1, 2, 0, 2, 3 };
        for (int i = 0; i < 6; i += 3) {
            triangles.Add(start + order[i]);
            triangles.Add(start + order[flip ? i + 2 : i + 1]);
            triangles.Add(start + order[flip ? i + 1 : i + 2]);
        }
    }

    // ---------------------------------------------------------------- detail boxes

    public Mesh BuildBoxes(IList<RoomLayout.DetailBox> boxes, bool allFaces, Mesh reuse = null) {
        Begin();
        for (int i = 0; i < boxes.Count; i++) {
            RoomLayout.DetailBox box = boxes[i];
            Vector3 min = Vector3.Min(box.min, box.max), max = Vector3.Max(box.min, box.max);
            if (max.x - min.x < 0.001f || max.y - min.y < 0.001f || max.z - min.z < 0.001f)
                continue;
            int seed = 31 + i * 7;
            int top = kit.TileIndex(box.top), sideX = kit.TileIndex(box.sideX), sideY = kit.TileIndex(box.sideY);
            float height = max.z - min.z;
            if (top >= 0)
                BoxFace(top, seed, min.x, max.x, min.y, max.y, (u, v) => new Vector3(u, v, -max.z), new Vector3(0f, 0f, -1f), false, 0f, 0f);
            if (sideX >= 0) {
                // u = -y, v = metres below the top
                BoxFace(sideX, seed, -max.y, -min.y, 0f, height, (u, v) => new Vector3(max.x, -u, -(max.z - v)), Vector3.right, true, box.vines, height);
                if (allFaces)
                    BoxFace(sideX, seed + 5, -max.y, -min.y, 0f, height, (u, v) => new Vector3(min.x, -u, -(max.z - v)), Vector3.left, true, box.vines, height);
            }
            if (sideY >= 0) {
                BoxFace(sideY, seed + 11, min.x, max.x, 0f, height, (u, v) => new Vector3(u, min.y, -(max.z - v)), Vector3.down, true, box.vines, height);
                if (allFaces)
                    BoxFace(sideY, seed + 16, min.x, max.x, 0f, height, (u, v) => new Vector3(u, max.y, -(max.z - v)), Vector3.up, true, box.vines, height);
            }
        }
        return End(reuse, "Detail Boxes");
    }

    // One face of a box, cut along the 2 m tile grid. (u, v) are metres on the face; for
    // sides v counts down from the top so facades hang from the roofline.
    void BoxFace(int tile, int seed, float u0, float u1, float v0, float v1, System.Func<float, float, Vector3> place, Vector3 normal,
                 bool side, float vines, float wallHeight) {
        for (int cu = Mathf.FloorToInt(u0 / TileMetres); cu * TileMetres < u1; cu++) {
            float a = Mathf.Max(u0, cu * TileMetres), b = Mathf.Min(u1, (cu + 1) * TileMetres);
            if (b - a < 0.0005f)
                continue;
            for (int cv = Mathf.FloorToInt(v0 / TileMetres); cv * TileMetres < v1; cv++) {
                float c = Mathf.Max(v0, cv * TileMetres), d = Mathf.Min(v1, (cv + 1) * TileMetres);
                if (d - c < 0.0005f)
                    continue;
                int slot = kit.SlotFor(tile, cu, cv, seed);
                int start = vertices.Count;
                for (int i = 0; i < 4; i++) {
                    float u = i == 1 || i == 2 ? b : a, v = i >= 2 ? d : c;
                    vertices.Add(place(u, v));
                    normals.Add(normal);
                    float tu = (u - cu * TileMetres) * TexelsPerMetre, tv = (v - cv * TileMetres) * TexelsPerMetre;
                    // Tile rows count down from the top on sides; the atlas stores them bottom-up
                    uvs.Add(new Vector2(tu, side ? 16f - tv : tv));
                    data.Add(new Vector4(slot, vines, v, wallHeight));
                    colors.Add(new Color(1f, 0f, 0f, 0f));
                }
                Triangles(start, normal);
            }
        }
    }
}
