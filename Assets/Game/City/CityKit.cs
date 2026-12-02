using System;
using System.Collections.Generic;
using UnityEngine;

// Grunt = E-3 cornet swarmer, Flyer = E-2 nyatiti, Shooter = E-4 bassoon, Stomper = E-1
// sousaphone, Mech = MB-1 trombone mech (see docs/enemy-rework). The names are the classes'
// and are stored in room layouts by number: append only.
public enum EnemyKind { Grunt, Flyer, Shooter, Stomper, Mech }

// Lighting and atmosphere of one tier of the city (see docs/art-direction). Light values are
// the lookbook's: plain numbers used in palette space, not Unity colours.
[Serializable]
public class TierLook
{
    [Tooltip("Name of the CityKit palette to light with (empty = the kit's default, Mountain City)")]
    public string palette = "";
    [Tooltip("Ramp steps per doubling of brightness")]
    public float rampK = 1.7f;
    [Tooltip("Shifts everything lighter (+) or darker (-) along the ramps")]
    public float rampBias = 0f;
    [Tooltip("How much the light's colour tints the palette colour (0 = pure palette)")]
    [Range(0f, 1f)] public float tint = 0.55f;
    [Range(0f, 1f)] public float aoMin = 0.18f;
    public Vector3 ambient = new Vector3(0.4f, 0.34f, 0.52f);
    public Vector3 sunColor = new Vector3(1f, 0.72f, 0.5f);
    [Tooltip("Direction towards the sun in room space (x, y on the ground, z up)")]
    public Vector3 sunDirection = new Vector3(0.5f, 0.62f, 0.5f);
    public Color fogColor = new Color(0.37f, 0.29f, 0.43f);
    [Tooltip("fog = base + (height - h) * heightScale + (depth - d) * depthScale, capped at max; d grows towards the camera")]
    public float fogBase = 0f;
    public float fogHeight = -0.6f;
    public float fogHeightScale = 0.07f;
    public float fogDepth = -8f;
    public float fogDepthScale = 0.02f;
    public float fogMax = 0.85f;
    [Tooltip("Sky gradient, top of the screen to the bottom")]
    public Color[] sky = { new Color(0.12f, 0.09f, 0.19f), new Color(0.26f, 0.2f, 0.34f), new Color(0.49f, 0.4f, 0.52f) };
    [Tooltip("Side faces below this height (m) are stained by flood water; below -50 = off")]
    public float floodHeight = -100f;
    public Color moteColor = new Color(1f, 0.86f, 0.7f, 0.8f);
    [Tooltip("Drifting motes (fireflies, dust, petals) around the camera")]
    public int moteCount = 30;
    [Tooltip("Motes rise (fireflies) instead of falling (leaves, petals)")]
    public bool motesRise = true;

    public TierLook Clone() {
        var copy = (TierLook)MemberwiseClone();
        copy.sky = (Color[])sky.Clone();
        return copy;
    }
}

// Everything the voxel rooms are made from, imported from the lookbook mock: the 50-colour
// palette with its ramp links, the tile sheet, block types (a tile per face), prop sprites,
// tier presets and the enemy prefabs spawns refer to. Lives in Resources so rooms, tests and
// the room editor can all reach it; textures and materials are built from the data on demand.
public class CityKit : ScriptableObject
{
    public const string ResourcePath = "SynthGame/CityKit";
    public const int TileSize = 16;
    public const int AtlasTiles = 32;   // slots per atlas row (32 x 32 slots of 16 x 16 texels)
    public const int LutSteps = 16;       // columns: ramp shift -8 .. +7
    public const int LutRows = 64;
    // Two LUT rows past the lookbook's 50 colours: the attack-warning reds (rose neon blended
    // into the upper tiers' floors). Flat colours for actors, e.g. the collar of enemy shots.
    public const int WarningDark = 50;
    public const int WarningRed = 51;
    static readonly Color32[] Extras = { new Color32(0x96, 0x30, 0x3e, 255), new Color32(0xe2, 0x50, 0x4c, 255) };
    // World size of one sprite pixel: two pixels of the 270-line pixel view
    public const float SpritePixel = 2f / PixelView.PixelsPerMetre;

    [Serializable]
    public class Ramp
    {
        public string name;
        public string note;
        public int[] indices;
    }

    // Another set of colours over the same 50 names and ramps (e.g. the Room Kit's Soft Stone);
    // a TierLook picks one by name and the ramp LUT is built from it
    [Serializable]
    public class Palette
    {
        public string name;
        public Color32[] colors = new Color32[0];
        public byte[] darker = new byte[0];
        public byte[] lighter = new byte[0];
        public bool[] emissive = new bool[0];
    }

    // Room Kit time of day (tools/room_kit/looks.js TIMES). Colours are palette indices; the
    // sun is in room space (x, y on the ground, z up), already mirrored from the mock's axes.
    [Serializable]
    public class TimeOfDay
    {
        public string name;
        public string label;
        public Vector3 sun;
        public Vector3 sunColor;
        public Vector3 ambient;
        [Tooltip("Palette indices, top of the sky to the bottom")]
        public int[] sky = new int[0];
        public float stars;
        public int fogColor;
        [Tooltip("How strongly lamps burn (0 = off by day)")]
        public float lamps;
        [Tooltip("Share of windows lit")]
        public float lit;
        [Tooltip("Palette indices of the far city layers, far to near")]
        public int[] far = new int[0];
    }

    // Room Kit weather (looks.js WEATHERS): multipliers on the time's light, extra fog, wet / snow
    [Serializable]
    public class Weather
    {
        public string name;
        public string label;
        public float fogA;
        public float fogKd = 1f;
        public float ambient = 1f;
        public float sun = 1f;
        public bool wet;
        public float snow;
    }

    // The Room Kit look's shading numbers (looks.js LOOKS.stone.shade)
    [Serializable]
    public class SoftShade
    {
        public float k = 1.45f;
        public float bias = 0.1f;
        public float tint = 0.7f;
        public float aoK = 0.85f;
        public float aoMin = 0.24f;
        [Tooltip("Per-channel multipliers on ambient (and, at 40%, on the sun)")]
        public Vector3 light = Vector3.one;
        [Tooltip("Multiplies all fog")]
        public float fog = 1f;
        public float dither = 0.4f;
        public float sat = 1f;
        [Tooltip("Lit top edges one ramp step brighter")]
        public bool edge = true;
    }

    [Serializable]
    public class TileDef
    {
        public string name;
        public int variants = 1;
        [Tooltip("First atlas slot; variants follow")]
        public int slot;
        [HideInInspector] public byte[] pixels;   // variants x 256 palette indices, row 0 = top
        [Tooltip("Composite facades: each 2 m cell picks one of these tiles by weight")]
        public string[] mix;
        public float[] mixWeights;
    }

    [Serializable]
    public class BlockDef
    {
        public string name;
        public string top;
        public string sideX;
        public string sideY;
        public bool liquid;
    }

    [Serializable]
    public class SpriteDef
    {
        public string name;
        public int width;
        public int height;
        [HideInInspector] public byte[] pixels;   // palette indices, 255 = clear, row 0 = top
        [Tooltip("Collision radius when placed as a solid prop (0 = never solid)")]
        public float solidRadius;
        [Tooltip("Pixels of the 270-line view per sprite pixel (lookbook sprites 2, Room Kit sprites 1)")]
        public float pixelSize = 2f;
        public bool emissive;
    }

    [Serializable]
    public class TierPreset
    {
        public string name;
        public TierLook look = new TierLook();
    }

    [Header("Palette")]
    public string[] colorNames = new string[0];
    public Color32[] colors = new Color32[0];
    public byte[] darker = new byte[0];
    public byte[] lighter = new byte[0];
    public bool[] emissive = new bool[0];
    public List<Ramp> ramps = new List<Ramp>();
    [Tooltip("Palettes besides the default (Mountain City) one above, by name")]
    public List<Palette> palettes = new List<Palette>();

    [Header("Content")]
    public List<TileDef> tiles = new List<TileDef>();
    [Tooltip("Index = block id stored in voxels; 0 is empty. Append only.")]
    public List<BlockDef> blocks = new List<BlockDef>();
    public List<SpriteDef> sprites = new List<SpriteDef>();
    public List<TierPreset> tiers = new List<TierPreset>();
    [Tooltip("Indexed by EnemyKind")]
    public GameObject[] enemyPrefabs = new GameObject[5];
    [Tooltip("Rooms of the city run, in order (used by the City Demo scene builder)")]
    public List<RoomLayout> runRooms = new List<RoomLayout>();

    [Header("Room Kit (Soft Stone)")]
    public List<TimeOfDay> times = new List<TimeOfDay>();
    public List<Weather> weathers = new List<Weather>();
    public SoftShade roomKitShade = new SoftShade();

    static CityKit instance;
    public static CityKit Default {
        get {
            if (instance == null)
                instance = Resources.Load<CityKit>(ResourcePath);
            return instance;
        }
    }

    Dictionary<string, int> tileIndex;
    Dictionary<string, int> spriteIndex;
    Dictionary<string, int> blockIndex;
    Texture2D atlas;
    Texture2D lut;
    readonly Dictionary<string, Texture2D> paletteLuts = new Dictionary<string, Texture2D>();
    Material blockMaterial;
    readonly Dictionary<int, Texture2D> spriteTextures = new Dictionary<int, Texture2D>();
    readonly Dictionary<int, Material> spriteMaterials = new Dictionary<int, Material>();
    readonly Dictionary<string, Texture2D> previews = new Dictionary<string, Texture2D>();

    void OnEnable() => ClearCaches();

    // Call after changing the data (import): lookups and textures are rebuilt on next use
    public void ClearCaches() {
        tileIndex = null;
        spriteIndex = null;
        blockIndex = null;
        atlas = null;
        lut = null;
        paletteLuts.Clear();
        blockMaterial = null;
        spriteTextures.Clear();
        spriteMaterials.Clear();
        previews.Clear();
    }

    // ---------------------------------------------------------------- palette

    public int ColorCount => colors.Length;

    public int ColorIndex(string name) => Array.IndexOf(colorNames, name);

    // Moves a palette index along its ramp: negative = darker. Ramp ends link into other
    // ramps (shadows fall to twilight purple, highlights rise to brass and peach).
    public int Shift(int index, int steps) {
        if (index < 0 || index >= colors.Length)
            return 0;
        for (; steps < 0; steps++) index = darker[index];
        for (; steps > 0; steps--) index = lighter[index];
        return index;
    }

    public Color32 ColorOf(int index) => index >= 0 && index < colors.Length ? colors[index] : new Color32(0, 0, 0, 0);

    public const string DefaultPalette = "Mountain City";

    // Row = palette index, column = ramp shift + 8. Emissive rows don't shift and carry
    // alpha 1 so the shader skips lighting and fog for them.
    public Texture2D Lut {
        get {
            if (lut == null)
                lut = BuildLut(DefaultPalette, colors, darker, lighter, emissive);
            return lut;
        }
    }

    // The named palette (null when the name is empty, the default's or unknown)
    public Palette PaletteNamed(string name) =>
        string.IsNullOrEmpty(name) || name == DefaultPalette ? null : palettes.Find(p => p != null && p.name == name);

    // The ramp LUT of a palette by name; empty, the default's name or an unknown name give the default
    public Texture2D LutFor(string palette) {
        Palette p = PaletteNamed(palette);
        if (p == null)
            return Lut;
        if (paletteLuts.TryGetValue(p.name, out Texture2D texture) && texture != null)
            return texture;
        texture = BuildLut(p.name, p.colors, p.darker, p.lighter, p.emissive);
        paletteLuts[p.name] = texture;
        return texture;
    }

    // A colour of a named palette (the default palette's when the name is empty or unknown)
    public Color32 ColorOf(int index, string palette) {
        Palette p = PaletteNamed(palette);
        if (p == null)
            return ColorOf(index);
        return index >= 0 && index < p.colors.Length ? p.colors[index] : new Color32(0, 0, 0, 0);
    }

    static Texture2D BuildLut(string name, Color32[] cols, byte[] dark, byte[] light, bool[] glow) {
        var texture = new Texture2D(LutSteps, LutRows, TextureFormat.RGBA32, false, true) {
            name = "City Ramp LUT (" + name + ")", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        int Step(int index, int steps) {
            if (index < 0 || index >= cols.Length)
                return 0;
            for (; steps < 0; steps++) index = index < dark.Length ? dark[index] : index;
            for (; steps > 0; steps--) index = index < light.Length ? light[index] : index;
            return index;
        }
        var pixels = new Color32[LutSteps * LutRows];
        for (int row = 0; row < LutRows; row++) {
            bool extra = row >= WarningDark && row < WarningDark + Extras.Length;
            bool glows = extra || row < glow.Length && glow[row];
            for (int column = 0; column < LutSteps; column++) {
                int shifted = glows ? row : Step(row, column - LutSteps / 2);
                Color32 c = extra ? Extras[row - WarningDark] : shifted >= 0 && shifted < cols.Length ? cols[shifted] : new Color32(0, 0, 0, 0);
                c.a = (byte)(glows ? 255 : 0);
                pixels[row * LutSteps + column] = c;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    // GIMP / Aseprite palette
    public string ToGpl() {
        var text = new System.Text.StringBuilder("GIMP Palette\nName: Mountain City\nColumns: 8\n#\n");
        for (int i = 0; i < colors.Length; i++)
            text.Append(colors[i].r).Append(' ').Append(colors[i].g).Append(' ').Append(colors[i].b).Append('\t').Append(colorNames[i]).Append('\n');
        return text.ToString();
    }

    // ---------------------------------------------------------------- tiles and blocks

    public int TileIndex(string name) {
        if (tileIndex == null) {
            tileIndex = new Dictionary<string, int>();
            for (int i = 0; i < tiles.Count; i++)
                tileIndex[tiles[i].name] = i;
        }
        return !string.IsNullOrEmpty(name) && tileIndex.TryGetValue(name, out int index) ? index : -1;
    }

    public int BlockIndex(string name) {
        if (blockIndex == null) {
            blockIndex = new Dictionary<string, int>();
            for (int i = 1; i < blocks.Count; i++)
                blockIndex[blocks[i].name] = i;
        }
        return blockIndex.TryGetValue(name, out int index) ? index : 0;
    }

    // Block id for a top/side tile combination, added to the catalogue if it is new
    public int FindOrAddBlock(string top, string sideX, string sideY) {
        if (blocks.Count == 0)
            blocks.Add(new BlockDef { name = "(empty)" });
        if (string.IsNullOrEmpty(sideX)) sideX = string.IsNullOrEmpty(sideY) ? top : sideY;
        if (string.IsNullOrEmpty(sideY)) sideY = sideX;
        if (string.IsNullOrEmpty(top)) top = sideX;
        for (int i = 1; i < blocks.Count; i++) {
            if (blocks[i].top == top && blocks[i].sideX == sideX && blocks[i].sideY == sideY)
                return i;
        }
        if (blocks.Count >= 255)
            return 1;
        string name = sideX == sideY ? (top == sideX ? top : sideX + " / " + top + " top") : sideX + " + " + sideY + " / " + top + " top";
        blocks.Add(new BlockDef { name = name, top = top, sideX = sideX, sideY = sideY, liquid = top.StartsWith("water") || top == "pond" });
        blockIndex = null;
        return blocks.Count - 1;
    }

    // The lookbook's hash, so tile variation is a pure function of position
    public static float Hash(int a, int b, int c) {
        unchecked {
            int h = (a * 374761393) ^ (b * 668265263) ^ ((c + 1) * 1274126177);
            h = (h ^ (int)((uint)h >> 13)) * 1103515245;
            h ^= (int)((uint)h >> 16);
            return (uint)h / 4294967296f;
        }
    }

    // Atlas slot for one 2 m cell of a tile: composites pick a member tile, then a variant
    public int SlotFor(int tile, int cellU, int cellV, int seed) {
        if (tile < 0 || tile >= tiles.Count)
            return 0;
        TileDef def = tiles[tile];
        if (def.mix != null && def.mix.Length > 0) {
            float r = Hash(cellU, cellV, seed + 3), sum = 0f;
            int chosen = TileIndex(def.mix[def.mix.Length - 1]);
            for (int i = 0; i < def.mix.Length; i++) {
                sum += def.mixWeights[i];
                if (r < sum) {
                    chosen = TileIndex(def.mix[i]);
                    break;
                }
            }
            if (chosen < 0 || chosen == tile)
                return 0;
            def = tiles[chosen];
        }
        int variant = Mathf.Min(def.variants - 1, (int)(Hash(cellU, cellV, seed + 1) * def.variants));
        return def.slot + variant;
    }

    // One byte per texel (the palette index); each slot is a 16 x 16 tile
    public Texture2D Atlas {
        get {
            if (atlas == null) {
                int size = TileSize * AtlasTiles;
                atlas = new Texture2D(size, size, TextureFormat.R8, false, true) {
                    name = "City Tile Atlas", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                };
                var data = new byte[size * size];
                foreach (TileDef def in tiles) {
                    if (def.pixels == null)
                        continue;
                    for (int v = 0; v < def.variants; v++) {
                        int slot = def.slot + v, ox = slot % AtlasTiles * TileSize, oy = slot / AtlasTiles * TileSize;
                        for (int y = 0; y < TileSize; y++) {
                            for (int x = 0; x < TileSize; x++) {
                                byte index = def.pixels[v * 256 + y * TileSize + x];
                                // Row 0 of a tile is its top; textures count rows from the bottom
                                data[(oy + TileSize - 1 - y) * size + ox + x] = index == 255 ? (byte)0 : index;
                            }
                        }
                    }
                }
                atlas.LoadRawTextureData(data);
                atlas.Apply(false, false);
            }
            return atlas;
        }
    }

    public Material BlockMaterial {
        get {
            if (blockMaterial == null) {
                var shader = Resources.Load<Shader>("SynthGame/CityBlock");
                blockMaterial = new Material(shader) { name = "City Blocks", hideFlags = HideFlags.HideAndDontSave };
            }
            return blockMaterial;
        }
    }

    // ---------------------------------------------------------------- sprites

    public int SpriteIndex(string name) {
        if (spriteIndex == null) {
            spriteIndex = new Dictionary<string, int>();
            for (int i = 0; i < sprites.Count; i++)
                spriteIndex[sprites[i].name] = i;
        }
        return !string.IsNullOrEmpty(name) && spriteIndex.TryGetValue(name, out int index) ? index : -1;
    }

    // Palette index in red, coverage in alpha
    public Texture2D SpriteTexture(int sprite) {
        if (spriteTextures.TryGetValue(sprite, out Texture2D texture) && texture != null)
            return texture;
        SpriteDef def = sprites[sprite];
        texture = new Texture2D(def.width, def.height, TextureFormat.RGBA32, false, true) {
            name = def.name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        var pixels = new Color32[def.width * def.height];
        for (int y = 0; y < def.height; y++) {
            for (int x = 0; x < def.width; x++) {
                byte index = def.pixels[y * def.width + x];
                pixels[(def.height - 1 - y) * def.width + x] = index == 255 ? new Color32(0, 0, 0, 0) : new Color32(index, 0, 0, 255);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        spriteTextures[sprite] = texture;
        return texture;
    }

    public Material SpriteMaterial(int sprite) {
        if (spriteMaterials.TryGetValue(sprite, out Material material) && material != null)
            return material;
        var shader = Resources.Load<Shader>("SynthGame/CitySprite");
        material = new Material(shader) { name = "City Sprite " + sprites[sprite].name, hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture("_MainTex", SpriteTexture(sprite));
        spriteMaterials[sprite] = material;
        return material;
    }

    // ---------------------------------------------------------------- previews (true colour, for tools)

    public Texture2D TilePreview(string tile, bool lifted = false) {
        string key = "t:" + tile + (lifted ? "+" : "");
        if (previews.TryGetValue(key, out Texture2D texture) && texture != null)
            return texture;
        int index = TileIndex(tile);
        texture = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color32[TileSize * TileSize];
        if (index >= 0) {
            TileDef def = tiles[index];
            if (def.mix != null && def.mix.Length > 0 && TileIndex(def.mix[0]) >= 0)
                def = tiles[TileIndex(def.mix[0])];
            for (int y = 0; y < TileSize && def.pixels != null; y++) {
                for (int x = 0; x < TileSize; x++) {
                    int c = def.pixels[y * TileSize + x];
                    Color32 colour = ColorOf(c == 255 ? 0 : (lifted ? Shift(c, 1) : c));
                    colour.a = 255;
                    pixels[(TileSize - 1 - y) * TileSize + x] = colour;
                }
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        previews[key] = texture;
        return texture;
    }

    public Texture2D SpritePreview(int sprite) {
        string key = "s:" + sprite;
        if (previews.TryGetValue(key, out Texture2D texture) && texture != null)
            return texture;
        SpriteDef def = sprites[sprite];
        texture = new Texture2D(def.width, def.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color32[def.width * def.height];
        for (int y = 0; y < def.height; y++) {
            for (int x = 0; x < def.width; x++) {
                int c = def.pixels[y * def.width + x];
                Color32 colour = c == 255 ? new Color32(0, 0, 0, 0) : ColorOf(c);
                if (c != 255) colour.a = 255;
                pixels[(def.height - 1 - y) * def.width + x] = colour;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        previews[key] = texture;
        return texture;
    }

    public TierPreset Tier(string name) => tiers.Find(t => t.name == name);

    // ---------------------------------------------------------------- Room Kit looks

    public TimeOfDay TimeNamed(string name) => times.Find(t => t.name == name);
    public Weather WeatherNamed(string name) => weathers.Find(w => w.name == name);

    // A TierLook for the Room Kit's look at a time of day and weather, mapped from the mock's
    // shading (tools/room_kit/scenes.js renderMsg + eng.js shade) as far as TierLook allows.
    // Unknown names fall back to the first time / clear weather. Wet and snow are left to the caller.
    public TierLook ComposeLook(string palette, string time, string weather) {
        TimeOfDay t = TimeNamed(time) ?? (times.Count > 0 ? times[0] : new TimeOfDay { sun = new Vector3(0.3f, 0.3f, 0.8f), sunColor = Vector3.one, ambient = Vector3.one * 0.5f });
        Weather w = WeatherNamed(weather) ?? new Weather();
        SoftShade s = roomKitShade ?? new SoftShade();
        Vector3 light = s.light;
        Vector3 sunLift = Vector3.one + (light - Vector3.one) * 0.4f;
        float fogK = s.fog;
        var look = new TierLook {
            palette = palette ?? "",
            rampK = s.k,
            rampBias = s.bias,
            tint = s.tint,
            aoMin = s.aoMin,
            ambient = Vector3.Scale(t.ambient * w.ambient, light),
            sunColor = Vector3.Scale(t.sunColor * w.sun, sunLift),
            sunDirection = t.sun.sqrMagnitude > 1e-6f ? t.sun.normalized : new Vector3(0f, 0f, 1f),
            // Fog is the room view's: base -0.3 (+ half the weather's), a height term from just under
            // the floor and a weak depth term; the look's fog multiplier scales all of it
            fogColor = (Color)ColorOf(t.fogColor, palette),
            fogBase = (-0.3f + w.fogA * 0.5f) * fogK,
            fogHeight = -0.6f,
            fogHeightScale = 0.06f * fogK,
            fogDepth = -30f,
            fogDepthScale = 0.012f * w.fogKd * fogK,
            fogMax = 0.85f * fogK,
            floodHeight = -100f,
            moteCount = 24,
        };
        look.fogColor.a = 1f;
        var sky = new Color[Mathf.Max(1, t.sky.Length)];
        for (int i = 0; i < sky.Length; i++) {
            Color c = t.sky.Length > 0 ? (Color)ColorOf(t.sky[i], palette) : look.fogColor;
            c.a = 1f;
            sky[i] = c;
        }
        look.sky = sky;
        return look;
    }
}
