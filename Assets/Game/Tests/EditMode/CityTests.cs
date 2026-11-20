using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// The voxel room model: palette ramps, the voxel grid, what a column means for gameplay,
// meshing, and the lookbook rooms as imported (every start, exit and spawn must be usable)
public class CityTests
{
    static CityKit Kit {
        get {
            CityKit kit = CityKit.Default;
            if (kit == null)
                Assert.Ignore("Import the city kit first: SynthGame > City > Import Lookbook Mock");
            return kit;
        }
    }

    // ---------------------------------------------------------------- palette

    [Test]
    public void EveryPaletteIndexStaysInThePaletteWhenShifted() {
        CityKit kit = Kit;
        Assert.That(kit.ColorCount, Is.EqualTo(50));
        for (int index = 0; index < kit.ColorCount; index++) {
            for (int steps = -5; steps <= 5; steps++)
                Assert.That(kit.Shift(index, steps), Is.InRange(0, kit.ColorCount - 1), kit.colorNames[index] + " shifted " + steps);
        }
    }

    [Test]
    public void RampsDarkenIntoTwilightAndTheLutIsBuiltFromThePalette() {
        CityKit kit = Kit;
        int concrete = kit.ColorIndex("co3"), darkest = kit.ColorIndex("tw0");
        Assert.That(kit.Shift(concrete, -1), Is.EqualTo(kit.ColorIndex("co2")));
        Assert.That(kit.Shift(concrete, -8), Is.EqualTo(darkest), "shadows fall to twilight purple");
        Assert.That(kit.Shift(kit.ColorIndex("co5"), 1), Is.EqualTo(kit.ColorIndex("tw7")), "ramp ends link to other ramps");

        Texture2D lut = kit.Lut;
        for (int index = 0; index < kit.ColorCount; index++) {
            for (int steps = -5; steps <= 2; steps++) {
                Color32 pixel = lut.GetPixel(steps + CityKit.LutSteps / 2, index);
                Color32 expected = kit.ColorOf(kit.emissive[index] ? index : kit.Shift(index, steps));
                Assert.That(new Vector3(pixel.r, pixel.g, pixel.b), Is.EqualTo(new Vector3(expected.r, expected.g, expected.b)), kit.colorNames[index] + " " + steps);
                Assert.That(pixel.a > 127, Is.EqualTo(kit.emissive[index]), "alpha marks emissive entries");
            }
        }
        Assert.That(kit.ToGpl(), Does.StartWith("GIMP Palette").And.Contain("tw0"));
    }

    [Test]
    public void EveryBlockAndCompositeTileResolvesToAnAtlasSlot() {
        CityKit kit = Kit;
        Assert.That(kit.blocks.Count, Is.GreaterThan(10));
        for (int i = 1; i < kit.blocks.Count; i++) {
            foreach (string tile in new[] { kit.blocks[i].top, kit.blocks[i].sideX, kit.blocks[i].sideY }) {
                int index = kit.TileIndex(tile);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), kit.blocks[i].name + ": unknown tile " + tile);
                for (int cell = 0; cell < 12; cell++)
                    Assert.That(kit.SlotFor(index, cell, cell * 3, i), Is.InRange(1, CityKit.AtlasTiles * CityKit.AtlasTiles - 1), tile);
            }
        }
        Assert.That(kit.Atlas.width, Is.EqualTo(CityKit.TileSize * CityKit.AtlasTiles));
    }

    // ---------------------------------------------------------------- voxel grid

    [Test]
    public void GridGrowsOnDemandAndSurvivesEncoding() {
        var grid = new VoxelGrid();
        Assert.That(grid.Solid(0, 0, 0), Is.False);
        grid.Set(2, 3, -1, VoxelGrid.Make(5, 2));
        grid.Set(-20, 9, 7, VoxelGrid.Make(9));
        grid.Fill(new Vector3Int(0, 0, 0), new Vector3Int(4, 4, 2), VoxelGrid.Make(3));
        Assert.That(grid.Block(2, 3, -1), Is.EqualTo(5));
        Assert.That(VoxelGrid.VinesOf(grid.Get(2, 3, -1)), Is.EqualTo(2));
        Assert.That(grid.Block(-20, 9, 7), Is.EqualTo(9));
        Assert.That(grid.CountSolid(), Is.EqualTo(34));
        Assert.That(grid.Set(100000, 0, 0, VoxelGrid.Make(1)), Is.False, "beyond the size limit");

        VoxelGrid copy = VoxelGrid.Decode(grid.Min, grid.Dimensions, grid.Encode());
        Assert.That(copy.CountSolid(), Is.EqualTo(34));
        Assert.That(copy.Get(2, 3, -1), Is.EqualTo(grid.Get(2, 3, -1)));
        Assert.That(copy.Block(3, 3, 1), Is.EqualTo(3));

        copy.Trim();
        Assert.That(copy.Min, Is.EqualTo(new Vector3Int(-20, 0, -1)));
        Assert.That(copy.CountSolid(), Is.EqualTo(34));
        Assert.That(copy.TopBelow(1, 1, 10), Is.EqualTo(1));
    }

    [Test]
    public void RaycastFindsTheFirstVoxelAndTheFaceItEntered() {
        var grid = new VoxelGrid();
        grid.Fill(new Vector3Int(0, 0, -1), new Vector3Int(8, 8, 0), VoxelGrid.Make(1));   // floor
        grid.Set(4, 4, 0, VoxelGrid.Make(2));                                             // a block on it

        Assert.That(grid.Raycast(new Vector3(1.2f, 1.2f, 5f), Vector3.back, 100f, out Vector3Int cell, out Vector3Int normal), Is.True);
        Assert.That(cell, Is.EqualTo(new Vector3Int(2, 2, -1)));
        Assert.That(normal, Is.EqualTo(new Vector3Int(0, 0, 1)), "entered through the top");

        Assert.That(grid.Raycast(new Vector3(10f, 2.25f, 0.25f), Vector3.left, 100f, out cell, out normal), Is.True);
        Assert.That(cell, Is.EqualTo(new Vector3Int(4, 4, 0)));
        Assert.That(normal, Is.EqualTo(new Vector3Int(1, 0, 0)));

        Assert.That(grid.Raycast(new Vector3(1f, 1f, 5f), Vector3.forward, 100f, out cell, out normal), Is.False, "pointing away");
    }

    // ---------------------------------------------------------------- gameplay map

    static VoxelGrid Island() {
        // 6 x 4 m of floor with a 1 m pillar, an awning overhead and a gap in the middle
        var grid = new VoxelGrid();
        grid.Fill(new Vector3Int(0, 0, -2), new Vector3Int(12, 8, 0), VoxelGrid.Make(1));
        grid.Fill(new Vector3Int(2, 2, 0), new Vector3Int(4, 4, 3), VoxelGrid.Make(2));
        grid.Fill(new Vector3Int(8, 0, 4), new Vector3Int(12, 8, 5), VoxelGrid.Make(3));
        grid.Fill(new Vector3Int(6, 0, -2), new Vector3Int(7, 6, 0), 0);
        return grid;
    }

    [Test]
    public void ColumnsBecomeFloorObstacleOrPit() {
        var map = new RoomMap(Island());
        Assert.That(map.At(0, 0), Is.EqualTo(RoomMap.Kind.Floor));
        Assert.That(map.At(2, 2), Is.EqualTo(RoomMap.Kind.Obstacle), "pillar");
        Assert.That(map.At(9, 3), Is.EqualTo(RoomMap.Kind.Floor), "overhead geometry doesn't block");
        Assert.That(map.At(6, 2), Is.EqualTo(RoomMap.Kind.Pit), "the gap");
        Assert.That(map.At(-1, 0), Is.EqualTo(RoomMap.Kind.Pit), "off the edge");
        Assert.That(map.At(500, 500), Is.EqualTo(RoomMap.Kind.Pit));
        Assert.That(map.FloorBounds(), Is.EqualTo(Rect.MinMaxRect(0f, 0f, 6f, 4f)));

        // The gap is bridged only at y >= 6: both halves are reachable, the pillar is not
        int[] reach = map.Distances(new Vector2(0.75f, 0.75f), 0, out Vector2Int start);
        Assert.That(start, Is.EqualTo(new Vector2Int(1, 1)));
        Assert.That(reach[map.Index(new Vector2Int(10, 1))], Is.GreaterThan(0));
        Assert.That(reach[map.Index(new Vector2Int(2, 2))], Is.EqualTo(-1));
        Assert.That(reach[map.Index(new Vector2Int(6, 2))], Is.EqualTo(-1));
        Assert.That(reach[map.Index(new Vector2Int(10, 1))], Is.GreaterThan(9 + 4), "has to go round by the bridge");
    }

    [Test]
    public void RectanglesCoverEachKindExactlyOnce() {
        var map = new RoomMap(Island());
        foreach (RoomMap.Kind kind in new[] { RoomMap.Kind.Floor, RoomMap.Kind.Obstacle, RoomMap.Kind.Pit }) {
            var covered = new HashSet<Vector2Int>();
            foreach (RectInt rect in map.Rectangles(kind)) {
                foreach (Vector2Int cell in rect.allPositionsWithin) {
                    Assert.That(map.At(cell.x, cell.y), Is.EqualTo(kind));
                    Assert.That(covered.Add(cell), Is.True, "cell covered twice");
                }
            }
            int expected = 0;
            for (int x = map.Min.x; x < map.Min.x + map.Dimensions.x; x++) {
                for (int y = map.Min.y; y < map.Min.y + map.Dimensions.y; y++) {
                    if (map.At(x, y) == kind) expected++;
                }
            }
            Assert.That(covered.Count, Is.EqualTo(expected), kind.ToString());
        }
        // Pit colliders are only made next to floor
        foreach (RectInt rect in map.Rectangles(RoomMap.Kind.Pit, 1)) {
            foreach (Vector2Int cell in rect.allPositionsWithin) {
                bool nearFloor = false;
                for (int dx = -1; dx <= 1; dx++) {
                    for (int dy = -1; dy <= 1; dy++)
                        nearFloor |= map.At(cell.x + dx, cell.y + dy) == RoomMap.Kind.Floor;
                }
                Assert.That(nearFloor, Is.True);
            }
        }
    }

    // ---------------------------------------------------------------- meshing

    [Test]
    public void MesherBuildsOnlyExposedFacesTheCameraCanSee() {
        var mesher = new VoxelMesher(Kit);
        var grid = new VoxelGrid();
        grid.Set(0, 0, 0, VoxelGrid.Make(1));
        Mesh one = mesher.BuildChunk(grid, 0, 0, false);
        Assert.That(one.vertexCount, Is.EqualTo(3 * 4), "top, +X and -Y");
        Mesh all = mesher.BuildChunk(grid, 0, 0, true);
        Assert.That(all.vertexCount, Is.EqualTo(5 * 4), "every side for the editor (never the underside)");

        grid.Set(1, 0, 0, VoxelGrid.Make(1));
        Mesh two = mesher.BuildChunk(grid, 0, 0, false);
        Assert.That(two.vertexCount, Is.EqualTo(5 * 4), "the shared face is hidden");
        Assert.That(two.bounds.size, Is.EqualTo(new Vector3(1f, 0.5f, 0.5f)));
        // Heights go up the -Z axis
        Assert.That(two.bounds.min.z, Is.EqualTo(-0.5f).Within(1e-5f));

        var uvs = new List<Vector2>();
        two.GetUVs(0, uvs);
        foreach (Vector2 uv in uvs) {
            Assert.That(uv.x, Is.InRange(0f, 16f));
            Assert.That(uv.y, Is.InRange(0f, 16f));
        }
        foreach (Mesh mesh in new[] { one, all, two })
            Object.DestroyImmediate(mesh);
    }

    [Test]
    public void DetailBoxesAreCutAlongTheTileGrid() {
        CityKit kit = Kit;
        var mesher = new VoxelMesher(kit);
        string tile = kit.tiles[0].name;
        var boxes = new List<RoomLayout.DetailBox> {
            new RoomLayout.DetailBox { min = new Vector3(1f, 1f, 0f), max = new Vector3(5f, 1.2f, 3f), top = tile, sideX = tile, sideY = tile },
        };
        Mesh mesh = mesher.BuildBoxes(boxes, false);
        // Top: 3 tile cells along x; +X side: 2 cells down; -Y side: 3 x 2 cells
        Assert.That(mesh.vertexCount, Is.EqualTo((3 + 2 + 6) * 4));
        Assert.That(mesh.bounds.min, Is.EqualTo(new Vector3(1f, 1f, -3f)));
        Object.DestroyImmediate(mesh);
    }

    // ---------------------------------------------------------------- lookbook rooms

    [Test]
    public void LookbookRoomsHaveReachableStartsExitsAndSpawns() {
        CityKit kit = Kit;
        Assert.That(kit.runRooms.Count, Is.GreaterThanOrEqualTo(8), "five tiers and three plazas");
        int safeZones = 0;
        foreach (RoomLayout layout in kit.runRooms) {
            Assert.That(layout, Is.Not.Null);
            VoxelGrid grid = layout.LoadGrid();
            Assert.That(grid.CountSolid(), Is.GreaterThan(500), layout.name);
            var map = new RoomMap(grid);
            Rect floor = map.FloorBounds();
            Assert.That(floor.width, Is.GreaterThan(8f), layout.name);

            // Solid props and the locked gate count, as they do in play
            int[] toExit = RoomMap.ForPlay(layout, kit, false).Distances(layout.playerStart, 1, out Vector2Int start);
            Assert.That(RoomMap.CellOf(layout.playerStart), Is.EqualTo(start), layout.name + ": start is on open floor");
            Assert.That(toExit[map.Index(RoomMap.CellOf(layout.exitPosition))], Is.GreaterThan(4), layout.name + ": exit reachable, not on top of the start");
            int[] reach = RoomMap.ForPlay(layout, kit, true).Distances(layout.playerStart, 1, out _);
            foreach (RoomLayout.Spawn spawn in layout.spawns) {
                Assert.That(reach[map.Index(RoomMap.CellOf(spawn.position))], Is.GreaterThanOrEqualTo(0), layout.name + ": spawn cut off at " + spawn.position);
                Assert.That(Vector2.Distance(spawn.position, layout.playerStart), Is.GreaterThanOrEqualTo(3.5f), layout.name);
            }
            if (layout.WaveCount == 0)
                safeZones++;
            foreach (RoomLayout.Prop prop in layout.props)
                Assert.That(kit.SpriteIndex(prop.sprite), Is.GreaterThanOrEqualTo(0), layout.name + ": unknown sprite " + prop.sprite);
            Assert.That(layout.lights.Count, Is.LessThanOrEqualTo(32), layout.name);
        }
        Assert.That(safeZones, Is.EqualTo(1), "Stilt Row is the only safe zone");
    }

    [Test]
    public void TheDrownedBandstandIsFourIslandsJoinedByBridges() {
        RoomLayout plaza = Kit.runRooms.Find(room => room.displayName == "The Drowned Bandstand");
        Assert.That(plaza, Is.Not.Null);
        var map = new RoomMap(plaza.LoadGrid());
        // Channels are pits (walking blocked, shots pass), the islands and bridges are floor
        Assert.That(map.At(RoomMap.CellOf(new Vector2(16.25f, -2.25f)).x, RoomMap.CellOf(new Vector2(16.25f, -2.25f)).y), Is.EqualTo(RoomMap.Kind.Pit), "north channel");
        Assert.That(map.At(RoomMap.CellOf(new Vector2(16.25f, -6.25f)).x, RoomMap.CellOf(new Vector2(16.25f, -6.25f)).y), Is.EqualTo(RoomMap.Kind.Floor), "north bridge");
        int[] reach = map.Distances(plaza.playerStart, 1, out _);
        foreach (Vector2 island in new[] { new Vector2(5f, -5f), new Vector2(26f, -5f), new Vector2(5f, -22f), new Vector2(26f, -22f) })
            Assert.That(reach[map.Index(RoomMap.CellOf(island))], Is.GreaterThanOrEqualTo(0), "island at " + island);
    }
}
