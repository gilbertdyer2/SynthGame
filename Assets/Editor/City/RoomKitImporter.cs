using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Adds the Room Kit's Soft Stone look (MockData/room_kit.json, written by tools/room_kit/export.js
// from the Room Kit renderer) to the CityKit: the "Soft Stone" palette, its tiles as "rk/<name>",
// its prop sprites as "rk/<name>" (trees "rk/tree/<style>/<s|m|l>/<k>", bushes
// "rk/bush/<style>/<xs|s|m|l>/<k>", lamps "rk/lamp" / "rk/lampOff"), the times of day, the
// weathers and the look's shading numbers. Re-running it replaces the previous Room Kit entries
// and leaves the lookbook's alone; the lookbook importer runs it again after rewriting the kit.
public static class RoomKitImporter
{
    public const string JsonPath = "Assets/Editor/City/MockData/room_kit.json";
    public const string Prefix = "rk/";
    public const string PaletteName = "Soft Stone";

#pragma warning disable 0649
    [Serializable] class Kit { public string[] keys; public KitPalette[] palettes; public KitTile[] tiles; public KitSprite[] sprites; public KitTime[] times; public KitWeather[] weathers; public KitShade shade; }
    [Serializable] class KitPalette { public string name; public string[] hex; public int[] sh; public int[] lt; public int[] emi; }
    [Serializable] class KitTile { public string name; public string[] variants; }
    [Serializable] class KitSprite { public string name; public int w; public int h; public string px; public float solid; }
    [Serializable] class KitTime { public string name, label; public float[] sun, sunCol, amb; public string[] sky; public float stars; public string fogKey; public float lamps, lit; public string[] far; }
    [Serializable] class KitWeather { public string name, label; public float fogA, fogKd, amb, sun; public bool wet; public float snow; }
    [Serializable] class KitShade { public float k, bias, tint, aoK, aoMin; public float[] light; public float fog, dither, sat; public bool edge; }
#pragma warning restore 0649

    [MenuItem("SynthGame/City/Import Room Kit (Soft Stone)")]
    public static void ImportFromMenu() => Import();

    // tools/unity.sh method RoomKitImporter.ImportFromCommandLine
    public static void ImportFromCommandLine() => Import();

    static void Import() {
        var kit = AssetDatabase.LoadAssetAtPath<CityKit>(CityMockImporter.KitPath);
        if (kit == null) {
            Debug.LogError("Room Kit: no CityKit at " + CityMockImporter.KitPath + "; run SynthGame > City > Import Lookbook Mock first");
            return;
        }
        if (!ApplyTo(kit))
            return;
        AssetDatabase.SaveAssets();
    }

    // Replaces the kit's Room Kit entries with the ones in the json; false if there is no json
    public static bool ApplyTo(CityKit kit) {
        if (!File.Exists(JsonPath)) {
            Debug.LogWarning("Room Kit: " + JsonPath + " not found (node tools/room_kit/export.js writes it)");
            return false;
        }
        var data = JsonUtility.FromJson<Kit>(File.ReadAllText(JsonPath));

        // Mock palette id -> kit palette index, by name (wr0 / wr1 are the kit's fixed warning reds)
        var remap = new byte[256];
        for (int i = 0; i < remap.Length; i++)
            remap[i] = 255;
        for (int i = 0; i < data.keys.Length; i++) {
            string key = data.keys[i];
            int index = key == "wr0" ? CityKit.WarningDark : key == "wr1" ? CityKit.WarningRed : kit.ColorIndex(key);
            if (index < 0)
                Debug.LogWarning("Room Kit: palette key " + key + " is not in the kit");
            remap[i] = (byte)Mathf.Max(0, index);
        }
        int count = kit.ColorCount;
        int Map(int mockId) => mockId >= 0 && mockId < 255 ? remap[mockId] : 255;

        // Palettes: same names and order as the kit's colours
        foreach (KitPalette p in data.palettes) {
            var palette = new CityKit.Palette {
                name = p.name,
                colors = new Color32[count], darker = new byte[count], lighter = new byte[count], emissive = new bool[count],
            };
            for (int i = 0; i < p.hex.Length && i < data.keys.Length; i++) {
                int at = Map(i);
                if (at >= count)
                    continue;
                palette.colors[at] = Hex(p.hex[i]);
                palette.darker[at] = (byte)Map(p.sh[i]);
                palette.lighter[at] = (byte)Map(p.lt[i]);
                palette.emissive[at] = p.emi[i] != 0;
            }
            kit.palettes.RemoveAll(existing => existing == null || existing.name == p.name);
            kit.palettes.Add(palette);
        }

        // Tiles, appended after the lookbook's atlas slots
        kit.tiles.RemoveAll(t => t.name.StartsWith(Prefix));
        int slot = 1;
        foreach (CityKit.TileDef t in kit.tiles) {
            if (t.mix == null || t.mix.Length == 0)
                slot = Mathf.Max(slot, t.slot + t.variants);
        }
        foreach (KitTile tile in data.tiles) {
            var pixels = new byte[tile.variants.Length * 256];
            for (int v = 0; v < tile.variants.Length; v++) {
                byte[] raw = Convert.FromBase64String(tile.variants[v]);
                for (int i = 0; i < 256; i++)
                    pixels[v * 256 + i] = raw[i] == 255 ? (byte)255 : (byte)Map(raw[i]);
            }
            kit.tiles.Add(new CityKit.TileDef { name = Prefix + tile.name, variants = tile.variants.Length, slot = slot, pixels = pixels });
            slot += tile.variants.Length;
        }
        if (slot > CityKit.AtlasTiles * CityKit.AtlasTiles)
            Debug.LogError("Room Kit: " + slot + " tile variants don't fit the atlas");

        // Sprites (1 view pixel per sprite pixel)
        kit.sprites.RemoveAll(s => s.name.StartsWith(Prefix));
        foreach (CityKit.SpriteDef s in kit.sprites) {
            if (s.pixelSize <= 0f)
                s.pixelSize = 2f;
        }
        foreach (KitSprite s in data.sprites) {
            byte[] raw = Convert.FromBase64String(s.px);
            var pixels = new byte[raw.Length];
            for (int i = 0; i < raw.Length; i++)
                pixels[i] = raw[i] == 255 ? (byte)255 : (byte)Map(raw[i]);
            kit.sprites.Add(new CityKit.SpriteDef { name = Prefix + s.name, width = s.w, height = s.h, pixels = pixels, solidRadius = s.solid, pixelSize = 1f });
        }

        // Times, weathers, shading. The mock's axes are x right-down, y left-down: rooms use (x, -y, z)
        int Index(string key) => key == null ? 0 : Mathf.Max(0, kit.ColorIndex(key));
        kit.times = data.times.Select(t => new CityKit.TimeOfDay {
            name = t.name, label = t.label,
            sun = new Vector3(t.sun[0], -t.sun[1], t.sun[2]),
            sunColor = new Vector3(t.sunCol[0], t.sunCol[1], t.sunCol[2]),
            ambient = new Vector3(t.amb[0], t.amb[1], t.amb[2]),
            sky = t.sky.Select(Index).ToArray(), stars = t.stars, fogColor = Index(t.fogKey), lamps = t.lamps, lit = t.lit,
            far = (t.far ?? new string[0]).Select(Index).ToArray(),
        }).ToList();
        kit.weathers = data.weathers.Select(w => new CityKit.Weather {
            name = w.name, label = w.label, fogA = w.fogA, fogKd = w.fogKd, ambient = w.amb, sun = w.sun, wet = w.wet, snow = w.snow,
        }).ToList();
        KitShade d = data.shade;
        kit.roomKitShade = new CityKit.SoftShade {
            k = d.k, bias = d.bias, tint = d.tint, aoK = d.aoK, aoMin = d.aoMin,
            light = new Vector3(d.light[0], d.light[1], d.light[2]), fog = d.fog, dither = d.dither, sat = d.sat, edge = d.edge,
        };

        // Soft Stone blocks for the Room Editor's palette, so authored rooms can be built in the
        // generated city's materials (block ids are append-only; existing ones are reused)
        kit.ClearCaches();
        foreach (var (top, side) in SoftStoneBlocks)
            kit.FindOrAddBlock("rk/" + top, "rk/" + side, "rk/" + side);
        kit.ClearCaches();
        EditorUtility.SetDirty(kit);
        Debug.Log("Room Kit imported: palette " + string.Join(", ", data.palettes.Select(p => p.name)) + ", " + data.tiles.Length + " tiles (atlas slots to " +
                  slot + "), " + data.sprites.Length + " sprites, " + kit.times.Count + " times, " + kit.weathers.Count + " weathers");
        return true;
    }

    static readonly (string top, string side)[] SoftStoneBlocks = {
        ("paving", "retain"), ("gravel", "retain"), ("marbleTile", "marble"), ("boards", "boards"), ("stoneTop", "riser"),
        ("stoneTop", "plaster"), ("stoneTop", "plasterWarm"), ("stoneTop", "brick"), ("stoneTop", "marble"), ("soil", "stoneTop"),
        ("flowerbed", "hedge"), ("hedge", "hedge"), ("roofTar", "plaster"), ("roofGarden", "plasterWarm"), ("tileFloor", "tileWall"),
        ("boards", "shelvesWall"), ("kioskTop", "poster"), ("pool", "riser"),
    };

    static Color32 Hex(string hex) {
        ColorUtility.TryParseHtmlString(hex, out Color colour);
        return colour;
    }
}
