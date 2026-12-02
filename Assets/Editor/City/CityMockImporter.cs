using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Turns the lookbook mock (MockData/city_mock.json, written by tools/city_mock/export.js) into
// game data: the CityKit (palette, tiles, block types, sprites, tier presets) and one
// RoomLayout per mock scene, the five tiers and three plazas. Boxes become voxels where they
// fit the 0.5 m grid and detail boxes where they are thin or far scenery; spawns, the player
// start and the exit are placed on floor the player can actually reach.
// The mock's axes are x right-down, y left-down, z up; rooms use (x, -y, z).
public static class CityMockImporter
{
    public const string JsonPath = "Assets/Editor/City/MockData/city_mock.json";
    public const string KitPath = "Assets/Game/Resources/SynthGame/CityKit.asset";
    public const string RoomFolder = "Assets/Game/City/Rooms";
    public const string EnemyPrefabFolder = "Assets/Game/Enemies/Prefabs";
    const float S = VoxelGrid.Size;
    const float VoxelFloor = -6f;   // voxels stop this far below the ground; deeper is a detail box

    // ---------------------------------------------------------------- json

#pragma warning disable 0649
    [Serializable] class Mock { public MockPalette palette; public MockTile[] tiles; public MockSprite[] sprites; public MockScene[] scenes; }
    [Serializable] class MockPalette { public string[] keys; public string[] hex; public int[] sh; public int[] lt; public int[] emi; public MockRamp[] ramps; }
    [Serializable] class MockRamp { public string name; public string note; public string[] keys; }
    [Serializable] class MockTile { public string name; public string[] variants; }
    [Serializable] class MockSprite { public string name; public int w; public int h; public string px; }
    [Serializable] class MockBox { public float x0, y0, z0, x1, y1, z1; public string top, sx, sy; public int seed; public float vines, flood; public bool noShadow, dark; }
    [Serializable] class MockProp { public string sprite, kind; public float x, y, z; public bool anchorTop; public float shadow; }
    [Serializable] class MockWire { public float x0, y0, z0, x1, y1, z1, sag; public string c; }
    [Serializable] class MockLight { public float x, y, z, r, g, b, intensity, radius; public bool flicker; }
    [Serializable] class MockActor { public string kind; public float x, y, z; }
    [Serializable] class MockPoint { public float x, y; public string label; }
    [Serializable] class MockStop { public float t; public string hex; }
    [Serializable] class MockParts { public string kind; public int n; public string c; }
    [Serializable]
    class MockScene
    {
        public string id, name;
        public float retroK, retroBias, retroTint, aoK, aoMin;
        public float[] sunDir, sunCol, amb, fogC;
        public float fogA, fogZ, fogKz, fogD0, fogKd, fogMax;
        public MockStop[] bgStops;
        public MockParts[] parts;
        public MockBox[] boxes; public MockProp[] sprites; public MockWire[] wires; public MockLight[] lights; public MockActor[] actors;
        public bool hasPlan; public float[] planSize; public MockPoint[] entries; public MockPoint[] spawns; public float[] planPlayer;
    }
#pragma warning restore 0649

    // ---------------------------------------------------------------- room table

    // G = a pack of cornet swarmers (SwarmSize spawns), F = nyatiti flyer, Sh = bassoon
    // shooter, St = sousaphone stomper, Mb = the trombone mech (miniboss)
    const EnemyKind G = EnemyKind.Grunt, F = EnemyKind.Flyer, Sh = EnemyKind.Shooter, St = EnemyKind.Stomper, Mb = EnemyKind.Mech;
    const int SwarmSize = RunSceneBuilder.SwarmSize;

    class RoomSpec
    {
        public string id, file, name, tier;
        // Waves after the first; the first is the enemies pictured in the mock
        public EnemyKind[][] waves;
        public EnemyKind[] extraFirst = new EnemyKind[0];
    }

    // Run order climbs the tiers. Enemy HP: flyer 40, shooter 60, cornet pack 3 x 34, stomper
    // 260, mech 700 (weapons do ~45 DPS); heavy enemies below, flyers on the rooftops, and the
    // miniboss waiting at the summit.
    static readonly RoomSpec[] Rooms = {
        new RoomSpec { id = "silt", file = "01_TheSilt", name = "The Silt", tier = "The Silt", waves = new[] { new[] { St, G } } },
        new RoomSpec { id = "plazaA", file = "02_DrownedBandstand", name = "The Drowned Bandstand", tier = "The Silt",
                       waves = new[] { new[] { St, St, Sh, Sh }, new[] { G, G, G, St, Sh, Sh } } },
        new RoomSpec { id = "stilt", file = "03_StiltRow", name = "Stilt Row", tier = "Stilt Row", waves = new EnemyKind[0][] },
        new RoomSpec { id = "ledge", file = "04_HotpotStairs", name = "Hotpot Stairs", tier = "Hotpot Stairs", waves = new[] { new[] { Sh, Sh, G, G, F, F } } },
        new RoomSpec { id = "plazaB", file = "05_LanternTerraceMarket", name = "Lantern Terrace Market", tier = "Hotpot Stairs",
                       waves = new[] { new[] { Sh, Sh, Sh, F, F, F }, new[] { St, G, G, Sh, Sh, F, F } } },
        new RoomSpec { id = "line2", file = "06_Line2", name = "Line 2", tier = "Line 2", extraFirst = new[] { G }, waves = new[] { new[] { F, F, F, Sh, Sh } } },
        new RoomSpec { id = "plazaC", file = "07_DawnConcourse", name = "Dawn Concourse", tier = "Line 2",
                       waves = new[] { new[] { F, F, F, F, Sh, Sh, St }, new[] { St, St, F, F, F, F, Sh, Sh } } },
        new RoomSpec { id = "crown", file = "08_FogCrown", name = "Fog Crown", tier = "Fog Crown", extraFirst = new[] { F, F },
                       waves = new[] { new[] { Sh, Sh, F, F, F, G }, new[] { Mb, F, F, F, F, Sh, Sh } } },
    };

    // Composite facades: each 2 m cell is a window, a lit window, an AC unit or plain tile
    static readonly (string name, string[] tiles, float[] weights)[] Composites = {
        ("apt", new[] { "win", "winLit", "ac", "ceramic" }, new[] { 0.38f, 0.09f, 0.10f, 0.43f }),
        ("pinkapt", new[] { "pwin", "pwinLit", "pac", "pinkCer" }, new[] { 0.38f, 0.09f, 0.10f, 0.43f }),
        ("peachapt", new[] { "peachWin", "peachWinLit", "peachBal", "peachCer" }, new[] { 0.35f, 0.07f, 0.20f, 0.38f }),
    };

    // Props that block movement, with their collision radius
    static readonly Dictionary<string, float> SolidKinds = new Dictionary<string, float> {
        { "table", 0.65f }, { "scooter", 0.5f }, { "bench", 0.55f }, { "statue", 0.45f }, { "drums", 0.7f }, { "drum", 0.5f },
        { "tree", 0.28f }, { "keeper", 0.35f }, { "sitter", 0.35f }, { "hoop", 0.2f }, { "clock", 0.2f },
    };

    // ---------------------------------------------------------------- entry points

    [MenuItem("SynthGame/City/Import Lookbook Mock (kit + rooms)")]
    public static void ImportFromMenu() {
        if (Directory.Exists(RoomFolder) && !EditorUtility.DisplayDialog("Re-import the lookbook rooms?",
                "The eight lookbook rooms in " + RoomFolder + " are rebuilt from the mock. Edits made to them in the Room Editor are lost " +
                "(rooms you created yourself are untouched).", "Import", "Cancel"))
            return;
        Import(true);
    }

    [MenuItem("SynthGame/City/Import Lookbook Mock (kit only)")]
    public static void ImportKitFromMenu() => Import(false);

    // tools/unity.sh method CityMockImporter.ImportFromCommandLine
    public static void ImportFromCommandLine() => Import(true);

    // The kit alone (palette, tiles, sprites, tiers, enemy prefab links); rooms are left as they are
    public static void ImportKitFromCommandLine() => Import(false);

    // Writes the palette as .gpl (GIMP / Aseprite) and the tile sheet in true colour, for
    // drawing tiles by hand: tools/unity.sh method CityMockImporter.ExportPaletteFromCommandLine
    [MenuItem("SynthGame/City/Export Palette (.gpl) and Tile Sheet")]
    public static void ExportPaletteFromCommandLine() {
        var kit = AssetDatabase.LoadAssetAtPath<CityKit>(KitPath);
        if (kit == null) {
            Debug.LogError("City mock: import the kit first");
            return;
        }
        const string folder = "docs/art-direction";
        Directory.CreateDirectory(folder);
        File.WriteAllText(folder + "/mountain-city.gpl", kit.ToGpl());
        Texture2D indices = kit.Atlas;
        var sheet = new Texture2D(indices.width, indices.height, TextureFormat.RGBA32, false);
        byte[] raw = indices.GetRawTextureData();
        var pixels = new Color32[raw.Length];
        for (int i = 0; i < raw.Length; i++)
            pixels[i] = kit.ColorOf(raw[i]);
        sheet.SetPixels32(pixels);
        File.WriteAllBytes(folder + "/tile-sheet.png", sheet.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(sheet);
        Debug.Log("City mock: wrote " + folder + "/mountain-city.gpl and tile-sheet.png");
    }

    static void Import(bool rooms) {
        var mock = JsonUtility.FromJson<Mock>(File.ReadAllText(JsonPath));
        CityKit kit = ImportKit(mock);
        // The kit was rewritten from the lookbook alone: add the Room Kit's tiles and sprites back
        RoomKitImporter.ApplyTo(kit);
        if (rooms) {
            Directory.CreateDirectory(RoomFolder);
            var run = new List<RoomLayout>();
            foreach (RoomSpec spec in Rooms) {
                MockScene scene = mock.scenes.First(s => s.id == spec.id);
                run.Add(ImportRoom(kit, spec, scene));
            }
            // Lookbook rooms first, in order; rooms the user added to the run stay after them
            foreach (RoomLayout extra in kit.runRooms) {
                if (extra != null && !run.Contains(extra))
                    run.Add(extra);
            }
            kit.runRooms = run;
        }
        kit.ClearCaches();
        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
        Debug.Log("City mock imported: " + kit.tiles.Count + " tiles, " + (kit.blocks.Count - 1) + " block types, " + kit.sprites.Count +
                  " sprites, " + kit.tiers.Count + " tiers" + (rooms ? ", " + Rooms.Length + " rooms" : ""));
    }

    // ---------------------------------------------------------------- kit

    static CityKit ImportKit(Mock mock) {
        Directory.CreateDirectory(Path.GetDirectoryName(KitPath));
        var kit = AssetDatabase.LoadAssetAtPath<CityKit>(KitPath);
        if (kit == null) {
            kit = ScriptableObject.CreateInstance<CityKit>();
            AssetDatabase.CreateAsset(kit, KitPath);
        }

        MockPalette p = mock.palette;
        kit.colorNames = p.keys;
        kit.colors = p.hex.Select(Hex).ToArray();
        kit.darker = p.sh.Select(i => (byte)i).ToArray();
        kit.lighter = p.lt.Select(i => (byte)i).ToArray();
        kit.emissive = p.emi.Select(i => i != 0).ToArray();
        kit.ramps = p.ramps.Select(r => new CityKit.Ramp { name = r.name, note = r.note, indices = r.keys.Select(k => Array.IndexOf(p.keys, k)).ToArray() }).ToList();

        kit.tiles = new List<CityKit.TileDef>();
        int slot = 1;   // slot 0 stays blank (missing tiles)
        foreach (MockTile tile in mock.tiles) {
            var pixels = new byte[tile.variants.Length * 256];
            for (int v = 0; v < tile.variants.Length; v++)
                Array.Copy(Convert.FromBase64String(tile.variants[v]), 0, pixels, v * 256, 256);
            kit.tiles.Add(new CityKit.TileDef { name = tile.name, variants = tile.variants.Length, slot = slot, pixels = pixels });
            slot += tile.variants.Length;
        }
        if (slot > CityKit.AtlasTiles * CityKit.AtlasTiles)
            Debug.LogError("City mock: " + slot + " tile variants don't fit the atlas");
        foreach (var (name, tiles, weights) in Composites)
            kit.tiles.Add(new CityKit.TileDef { name = name, variants = 0, slot = 0, mix = tiles, mixWeights = weights });

        kit.sprites = mock.sprites.Select(s => {
            string kind = s.name.Split('/')[0] == "tree" ? "tree" : s.name.Substring(s.name.IndexOf('/') + 1).Split(' ')[0];
            return new CityKit.SpriteDef {
                name = s.name, width = s.w, height = s.h, pixels = Convert.FromBase64String(s.px),
                solidRadius = SolidKinds.TryGetValue(kind, out float radius) ? radius : 0f,
            };
        }).ToList();

        if (kit.blocks.Count == 0)
            kit.blocks.Add(new CityKit.BlockDef { name = "(empty)" });

        kit.tiers = new List<CityKit.TierPreset>();
        foreach (RoomSpec spec in Rooms) {
            if (spec.id.StartsWith("plaza"))
                continue;
            kit.tiers.Add(new CityKit.TierPreset { name = spec.tier, look = LookOf(mock.scenes.First(s => s.id == spec.id)) });
        }

        var prefabs = new GameObject[Enum.GetValues(typeof(EnemyKind)).Length];
        foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            prefabs[(int)kind] = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabFolder + "/" + kind + ".prefab");
        if (prefabs.Any(prefab => prefab == null))
            Debug.LogWarning("City mock: enemy prefabs missing in " + EnemyPrefabFolder + " (build the Run Demo scene first); spawns will be empty");
        kit.enemyPrefabs = prefabs;

        kit.ClearCaches();
        EditorUtility.SetDirty(kit);
        return kit;
    }

    static Color32 Hex(string hex) {
        ColorUtility.TryParseHtmlString(hex, out Color colour);
        return colour;
    }

    static TierLook LookOf(MockScene s) {
        var look = new TierLook {
            rampK = s.retroK, rampBias = s.retroBias, tint = s.retroTint, aoMin = s.aoMin,
            ambient = new Vector3(s.amb[0], s.amb[1], s.amb[2]),
            sunColor = new Vector3(s.sunCol[0], s.sunCol[1], s.sunCol[2]),
            sunDirection = new Vector3(s.sunDir[0], -s.sunDir[1], s.sunDir[2]).normalized,
            fogColor = new Color(s.fogC[0], s.fogC[1], s.fogC[2]),
            fogBase = s.fogA, fogHeight = s.fogZ, fogHeightScale = s.fogKz, fogDepth = s.fogD0, fogDepthScale = s.fogKd, fogMax = s.fogMax,
            sky = s.bgStops.Select(stop => (Color)Hex(stop.hex)).ToArray(),
        };
        // The flood line: the height most flooded walls agree on
        var lines = s.boxes.Where(b => b.flood >= 0f).Select(b => Mathf.Round((b.z0 + b.flood) * 10f) / 10f).ToList();
        look.floodHeight = lines.Count > 0 ? lines.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key : -100f;
        if (s.parts != null && s.parts.Length > 0) {
            string[] rgb = s.parts[0].c.Split(',');
            look.moteColor = new Color(int.Parse(rgb[0]) / 255f, int.Parse(rgb[1]) / 255f, int.Parse(rgb[2]) / 255f, 0.85f);
            look.moteCount = Mathf.Min(70, s.parts.Sum(part => part.n));
            look.motesRise = s.parts[0].kind == "firefly" || s.parts[0].kind == "dust";
        }
        return look;
    }

    // ---------------------------------------------------------------- rooms

    static int Cell(float metres) => Mathf.RoundToInt(metres / S);
    // Heights snap down unless they are nearly a full cell: 0.35 m steps stay walkable
    static int CellZ(float metres) => Mathf.FloorToInt((metres + 0.1f) / S);

    static RoomLayout ImportRoom(CityKit kit, RoomSpec spec, MockScene scene) {
        string path = RoomFolder + "/" + spec.file + ".asset";
        var layout = AssetDatabase.LoadAssetAtPath<RoomLayout>(path);
        if (layout == null) {
            layout = ScriptableObject.CreateInstance<RoomLayout>();
            AssetDatabase.CreateAsset(layout, path);
        }
        layout.displayName = spec.name;
        layout.tier = spec.tier;
        layout.look = LookOf(scene);
        layout.boxes.Clear();
        layout.props.Clear();
        layout.lights.Clear();
        layout.wires.Clear();
        layout.spawns.Clear();

        // The playable footprint: the plan for plazas, otherwise where the actors stand
        Rect play;
        if (scene.hasPlan)
            play = Rect.MinMaxRect(0f, 0f, scene.planSize[0], scene.planSize[1]);
        else {
            MockBox ground = scene.boxes.Where(b => !string.IsNullOrEmpty(b.top) && b.z1 > -0.3f && b.z1 < 0.4f && !b.top.StartsWith("water"))
                                        .OrderByDescending(b => (b.x1 - b.x0) * (b.y1 - b.y0)).First();
            play = Rect.MinMaxRect(ground.x0, ground.y0, ground.x1, ground.y1);
        }
        const float reach = 12f;   // scenery this far outside the footprint is still voxels

        var grid = new VoxelGrid();
        foreach (MockBox b in scene.boxes) {
            float dx = b.x1 - b.x0, dy = b.y1 - b.y0, dz = b.z1 - b.z0;
            bool far = b.x0 < play.xMin - reach || b.x1 > play.xMax + reach || b.y0 < play.yMin - reach || b.y1 > play.yMax + reach || b.z1 <= -3f;
            bool thin = Mathf.Min(dx, dy) < 0.3f || dz < 0.3f;
            int z0 = CellZ(Mathf.Max(b.z0, VoxelFloor)), z1 = CellZ(b.z1);
            if (far || thin || z1 <= z0) {
                layout.boxes.Add(Detail(b, b.z0, b.z1, !far && Mathf.Min(dx, dy) >= 0.3f && b.z0 <= 0.5f && b.z1 >= 0.8f));
                continue;
            }
            int x0 = Cell(b.x0), x1 = Mathf.Max(x0 + 1, Cell(b.x1));
            int y0 = Cell(-b.y1), y1 = Mathf.Max(y0 + 1, Cell(-b.y0));
            int vines = b.vines < 0.1f ? 0 : b.vines < 0.3f ? 1 : b.vines < 0.5f ? 2 : 3;
            grid.Fill(new Vector3Int(x0, y0, z0), new Vector3Int(x1, y1, z1), VoxelGrid.Make(kit.FindOrAddBlock(b.top, b.sx, b.sy), vines));
            if (b.z0 < VoxelFloor - 0.01f) {
                // The part too deep for voxels, snapped to the same footprint
                var deep = Detail(b, b.z0, VoxelFloor, false);
                deep.min = new Vector3(x0 * S, y0 * S, b.z0);
                deep.max = new Vector3(x1 * S, y1 * S, VoxelFloor);
                deep.vines = 0f;
                layout.boxes.Add(deep);
            }
        }
        layout.SaveGrid(grid);
        var map = new RoomMap(grid);

        foreach (MockProp s in scene.sprites) {
            var position = new Vector3(s.x, -s.y, s.z);
            if (!s.anchorTop) {
                // Stand on whatever the voxel grid made of the surface it was on
                Vector2Int cell = RoomMap.CellOf(position);
                int top = grid.TopBelow(cell.x, cell.y, CellZ(s.z) + 2);
                if (top != int.MinValue && Mathf.Abs((top + 1) * S - s.z) <= 0.6f)
                    position.z = (top + 1) * S;
            }
            bool solid = SolidKinds.ContainsKey(s.kind) && !s.anchorTop && Mathf.Abs(position.z) < 0.3f
                         && map.At(RoomMap.CellOf(position).x, RoomMap.CellOf(position).y) == RoomMap.Kind.Floor;
            layout.props.Add(new RoomLayout.Prop { sprite = s.sprite, position = position, hanging = s.anchorTop, solid = solid });
        }
        foreach (MockWire w in scene.wires)
            layout.wires.Add(new RoomLayout.Wire { from = new Vector3(w.x0, -w.y0, w.z0), to = new Vector3(w.x1, -w.y1, w.z1), sag = w.sag });
        foreach (MockLight l in scene.lights) {
            layout.lights.Add(new RoomLayout.PointLight {
                position = new Vector3(l.x, -l.y, l.z), color = new Vector3(l.r, l.g, l.b), intensity = l.intensity, radius = l.radius, flicker = l.flicker,
            });
        }

        PlaceMarkers(kit, layout, spec, scene);
        EditorUtility.SetDirty(layout);
        return layout;
    }

    static RoomLayout.DetailBox Detail(MockBox b, float z0, float z1, bool solid) => new RoomLayout.DetailBox {
        min = new Vector3(b.x0, -b.y1, z0), max = new Vector3(b.x1, -b.y0, z1),
        top = b.top, sideX = string.IsNullOrEmpty(b.sx) ? b.sy : b.sx, sideY = string.IsNullOrEmpty(b.sy) ? b.sx : b.sy,
        vines = b.vines, solid = solid,
    };

    // Player start, exit and spawns, all snapped to floor reachable from the start
    static void PlaceMarkers(CityKit kit, RoomLayout layout, RoomSpec spec, MockScene scene) {
        // Solid props count as obstacles here, as they will in play
        layout.noExit = true;
        RoomMap map = RoomMap.ForPlay(layout, kit, false);
        MockActor player = scene.actors.First(a => a.kind == "player");
        Vector2 wanted = scene.hasPlan ? new Vector2(scene.planPlayer[0], -scene.planPlayer[1]) : new Vector2(player.x, -player.y);
        int[] reach = map.Distances(wanted, 1, out Vector2Int startCell);
        layout.playerStart = RoomMap.Center(startCell);

        // Exit: the plan's last entrance for plazas, otherwise the far end of the room. The gate
        // wants open floor around it, so look for 2 m of clearance first and settle for less.
        Vector2Int exitCell = startCell;
        MockPoint entry = scene.hasPlan ? scene.entries[scene.entries.Length - 1] : null;
        for (int clearance = 4; clearance >= 1; clearance--) {
            float best = float.MaxValue;
            ForEachReachable(map, reach, cell => {
                if (!map.Open(cell.x, cell.y, clearance) || reach[map.Index(cell)] < 8)
                    return;
                float score = entry != null ? (RoomMap.Center(cell) - new Vector2(entry.x, -entry.y)).sqrMagnitude : -reach[map.Index(cell)];
                if (score < best) { best = score; exitCell = cell; }
            });
            if (best < float.MaxValue)
                break;
        }
        if (entry != null)
            layout.exitRotation = entry.x < 0f || entry.x > scene.planSize[0] ? 0f : 90f;
        else {
            Vector2 offset = RoomMap.Center(exitCell) - layout.playerStart;
            layout.exitRotation = Mathf.Abs(offset.x) >= Mathf.Abs(offset.y) ? 0f : 90f;
        }
        layout.exitPosition = RoomMap.Center(exitCell);
        layout.noExit = false;
        // Enemies have to get round the locked gate too
        map = RoomMap.ForPlay(layout, kit, true);
        reach = map.Distances(layout.playerStart, 1, out startCell);

        var taken = new List<Vector2>();
        Vector2? AddOne(EnemyKind kind, int wave, Vector2? near, int salt, float spacing) {
            Vector2Int best = startCell;
            float bestScore = float.MaxValue;
            // The mech is big: it wants open floor round its spawn
            int clearance = kind == Mb ? 3 : 1;
            ForEachReachable(map, reach, cell => {
                Vector2 p = RoomMap.Center(cell);
                if ((p - layout.playerStart).magnitude < 4f || (p - layout.exitPosition).magnitude < 2f || taken.Any(t => (t - p).magnitude < spacing))
                    return;
                if (clearance > 1 && !map.Open(cell.x, cell.y, clearance))
                    return;
                float score = near.HasValue ? (p - near.Value).sqrMagnitude : CityKit.Hash(cell.x, cell.y, salt);
                if (score < bestScore) { bestScore = score; best = cell; }
            });
            if (bestScore == float.MaxValue)
                return null;
            taken.Add(RoomMap.Center(best));
            layout.spawns.Add(new RoomLayout.Spawn { kind = kind, wave = wave, position = RoomMap.Center(best) });
            return RoomMap.Center(best);
        }
        // Swarmers spawn as a pack: the rest gather round the first
        void Add(EnemyKind kind, int wave, Vector2? near, int salt) {
            Vector2? first = AddOne(kind, wave, near, salt, 1.4f);
            for (int k = 1; kind == G && first.HasValue && k < SwarmSize; k++)
                AddOne(kind, wave, first, salt * 31 + k, 0.9f);
        }

        if (spec.waves.Length == 0 && spec.extraFirst.Length == 0)
            return;   // safe zone
        int salt = 100;
        foreach (MockActor actor in scene.actors) {
            if (actor.kind != "player")
                Add(actor.kind == "flyer" ? F : G, 0, new Vector2(actor.x, -actor.y), salt++);
        }
        foreach (EnemyKind kind in spec.extraFirst)
            Add(kind, 0, null, salt++);
        for (int w = 0; w < spec.waves.Length; w++) {
            taken.Clear();
            for (int i = 0; i < spec.waves[w].Length; i++) {
                // Plazas cluster later waves around the plan's spawn points
                Vector2? near = null;
                if (scene.hasPlan && scene.spawns.Length > 0) {
                    MockPoint anchor = scene.spawns[(i + w) % scene.spawns.Length];
                    near = new Vector2(anchor.x, -anchor.y) + new Vector2(CityKit.Hash(i, w, 5) - 0.5f, CityKit.Hash(i, w, 6) - 0.5f) * 5f;
                }
                Add(spec.waves[w][i], w + 1, near, salt++);
            }
        }
    }

    static void ForEachReachable(RoomMap map, int[] reach, Action<Vector2Int> visit) {
        for (int x = map.Min.x; x < map.Min.x + map.Dimensions.x; x++) {
            for (int y = map.Min.y; y < map.Min.y + map.Dimensions.y; y++) {
                var cell = new Vector2Int(x, y);
                if (reach[map.Index(cell)] >= 0)
                    visit(cell);
            }
        }
    }
}
