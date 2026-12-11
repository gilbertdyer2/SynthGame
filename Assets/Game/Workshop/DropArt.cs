using System.Collections.Generic;
using UnityEngine;

public enum DropShape { Effect, Modulator, Synth }

// What a part lying on the ground looks like: its body, rarity and family
public struct DropLook
{
    public DropShape shape;
    public ModuleKind kind;
    public Rarity rarity;
    public bool drifting;

    public static DropLook Of(ModuleInstance module) => new DropLook {
        shape = module.IsModulator ? DropShape.Modulator : DropShape.Effect, kind = module.kind, rarity = module.rarity,
    };

    public static DropLook Of(SynthUnit unit) => new DropLook { shape = DropShape.Synth, drifting = unit != null && unit.Drifting };

    public string Key => shape + "/" + kind + "/" + rarity + "/" + drifting;
}

// The pixel art of parts on the ground (design: the "Ground drops" canvas). The bodies are
// palette-indexed sprites in the Room Kit's row + map form, lit by CitySprite like the props; the
// pixels that carry meaning (rarity strip, LED, glyph, wave) are marked flat so they keep their
// colour in dark rooms. The ground and light effects (shadow, ring, beam, motes, glint) are plain
// colour sheets, drawn 1 texel per pixel of the 270-line view.
public static class DropArt
{
    public const string Palette = "Soft Stone";
    public const int BobPoses = 16;
    // Screen pixels the part is raised for each of the 16 poses of a bob (lowest on the beat)
    public static readonly int[] BobHeights = { 0, 0, 0, 1, 2, 2, 3, 3, 3, 3, 3, 2, 2, 1, 0, 0 };
    public const int RingFrames = 8, RingW = 41, RingH = 25;
    public const int ShadowFrames = 4, ShadowW = 15, ShadowH = 6;
    public const int MoteFrames = 8, MoteW = 21, MoteH = 40;
    public const int GlintFrames = 4, GlintSize = 5;

    // ---------------------------------------------------------------- bodies

    // Effect faceplate glyphs, 5 x 3: what the effect does, readable from across a room
    static readonly Dictionary<ModuleKind, string[]> glyphs = new Dictionary<ModuleKind, string[]> {
        { ModuleKind.Distortion,  new[] { ".g...", "g.g.g", "...g." } },
        { ModuleKind.Delay,       new[] { "g....", "g.g..", "g.g.g" } },
        { ModuleKind.Filter,      new[] { "ggg..", "...g.", "....g" } },
        { ModuleKind.Chorus,      new[] { "ggg..", ".ggg.", "..ggg" } },
        { ModuleKind.Compressor,  new[] { "ggggg", ".....", "ggggg" } },
        { ModuleKind.Reverb,      new[] { "..g..", ".g.g.", "g...g" } },
        { ModuleKind.Pitch,       new[] { "..g..", ".ggg.", "..g.." } },
        { ModuleKind.Spatial,     new[] { "g...g", "..g..", "g...g" } },
        { ModuleKind.Phaser,      new[] { "ggggg", "g.g.g", "....." } },
        { ModuleKind.Bitcrush,    new[] { "..ggg", "..g..", "ggg.." } },
        { ModuleKind.Decay,       new[] { "g....", "g....", ".gggg" } },
        { ModuleKind.Arpeggiator, new[] { "....g", "..g..", "g...." } },
        { ModuleKind.Gate,        new[] { "gg.gg", "gg.gg", "....." } },
        { ModuleKind.Clock,       new[] { "g.g.g", "g.g.g", "ggggg" } },
        { ModuleKind.Feedback,    new[] { ".ggg.", "g...g", ".ggg." } },
    };

    // Modulator window waves, 5 x 3 (LFO: a sine, Envelope: attack, decay, sustain, release)
    static readonly string[] lfoWave = { "wgwww", "gwgwg", "wwwgw" };
    static readonly string[] envelopeWave = { "wgwww", "wwggw", "gwwwg" };

    public static bool HasGlyph(ModuleKind kind) => glyphs.ContainsKey(kind);

    public static string[] Glyph(ModuleKind kind) => glyphs.TryGetValue(kind, out string[] g) ? g : new[] { ".....", "..g..", "....." };

    // The rarity colour (strip, ring, beam) and its highlight (LED, pulse, beam core)
    public static string StripKey(DropLook look) {
        if (look.shape == DropShape.Synth)
            return look.drifting ? "br5" : "ne1";
        switch (look.rarity) {
            case Rarity.Rare:      return "pa2";
            case Rarity.Epic:      return "bl3";
            case Rarity.Legendary: return "br6";
            default:               return "co5";
        }
    }

    public static string HighlightKey(DropLook look) {
        if (look.shape == DropShape.Synth)
            return look.drifting ? "br6" : "le4";
        switch (look.rarity) {
            case Rarity.Rare:      return "pa3";
            case Rarity.Epic:      return "bl4";
            case Rarity.Legendary: return "pe3";
            default:               return "tw7";
        }
    }

    // Rarity reads by layers, not only hue: Rare adds a beam, Epic a taller one and a glint,
    // Legendary the tallest with motes. A synth (not drifting) gets a beam in jade.
    public static int BeamHeight(DropLook look) {
        if (look.shape == DropShape.Synth)
            return look.drifting ? 0 : 66;
        switch (look.rarity) {
            case Rarity.Rare:      return 44;
            case Rarity.Epic:      return 66;
            case Rarity.Legendary: return 92;
            default:               return 0;
        }
    }

    public static int BeamWidth(DropLook look) => look.shape != DropShape.Synth && look.rarity == Rarity.Rare ? 3 : look.shape != DropShape.Synth && look.rarity == Rarity.Legendary ? 7 : 5;
    public static bool HasGlint(DropLook look) => look.shape != DropShape.Synth && look.rarity >= Rarity.Epic;
    public static bool HasMotes(DropLook look) => look.shape != DropShape.Synth && look.rarity == Rarity.Legendary;

    // Where the glint sits, in screen pixels from the body's foot (centre of the star)
    public static Vector2 GlintSpot(DropLook look) => look.shape == DropShape.Modulator ? new Vector2(-4.5f, 13.5f) : new Vector2(-6.5f, 10.5f);

    // Rows (top first) and palette map of a body. Upper-case keys in the map are flat pixels.
    public static string[] BodyRows(DropLook look) {
        switch (look.shape) {
            case DropShape.Modulator: {
                string[] w = look.kind == ModuleKind.Envelope ? envelopeWave : lfoWave;
                return new[] { ".ooooooo.", "orrrrrrro", "oeeeeeeeo", "ofwwwwwfo", "of" + w[0] + "fo", "of" + w[1] + "fo", "of" + w[2] + "fo",
                    "ofwwwwwfo", "offfffffo", "ofkhfkhfo", "ofkkfkkfo", "offfffffo", "offjLjffo", "osssssssO".Replace('O', 'o'), ".ooooooo." };
            }
            case DropShape.Synth: {
                const string keys = "wbwbwwbwbwbwwbwbwww";
                return new[] { ".ooooooooooooooooooo.", "o" + new string('j', 19) + "o", "ottkkttkkttttttttLLto", "ottnhttnhttttttttttto",
                    "o" + keys + "o", "o" + keys + "o", "o" + new string('w', 19) + "o", "o" + new string('w', 19) + "o",
                    "o" + new string('e', 19) + "o", "o" + new string('s', 19) + "o", ".ooooooooooooooooooo." };
            }
            default: {
                string[] g = Glyph(look.kind);
                string Face(string glyph) => "offf" + glyph.Replace('.', 'f') + "fffo";
                return new[] { ".ooooooooooo.", "orrrrrrrrrrro", "otttkhkttttto", "ottknnnktLLto", "otttkkkttttto", "oeeeeeeeeeeeo",
                    Face(g[0]), Face(g[1]), Face(g[2]), "offfffffffffo", "osssssssssssO".Replace('O', 'o'), ".ooooooooooo." };
            }
        }
    }

    // Palette key per row character; a key starting with '!' is a flat pixel
    public static Dictionary<char, string> BodyMap(DropLook look) {
        string strip = "!" + StripKey(look), led = "!" + HighlightKey(look);
        switch (look.shape) {
            case DropShape.Modulator:
                return new Dictionary<char, string> { { 'o', "tw0" }, { 'r', strip }, { 'L', led }, { 'e', "tw6" }, { 'f', "tw4" }, { 'w', "tw1" },
                    { 'g', "!pa3" }, { 'k', "tw1" }, { 'h', "pa3" }, { 'j', "tw1" }, { 's', "tw2" } };
            case DropShape.Synth:
                return new Dictionary<char, string> { { 'o', "tw0" }, { 'j', strip }, { 'L', led }, { 't', "tw3" }, { 'k', "tw1" }, { 'n', "tw1" },
                    { 'h', "tw7" }, { 'w', "pa3" }, { 'b', "tw1" }, { 'e', "tw4" }, { 's', "tw2" } };
            default:
                return new Dictionary<char, string> { { 'o', "tw0" }, { 'r', strip }, { 'L', led }, { 't', "br4" }, { 'k', "tw1" }, { 'n', "tw3" },
                    { 'h', "tw7" }, { 'e', "br5" }, { 'f', "br3" }, { 'g', "!pe3" }, { 's', "br2" } };
        }
    }

    public static Vector2Int BodySize(DropLook look) {
        string[] rows = BodyRows(look);
        return new Vector2Int(rows[0].Length, rows.Length);
    }

    static readonly Dictionary<string, Texture2D> bodies = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    // Palette index in red, flat in green, coverage in alpha (CitySprite's format)
    public static Texture2D BodyTexture(CityKit kit, DropLook look) {
        string key = look.Key;
        if (bodies.TryGetValue(key, out Texture2D texture) && texture != null)
            return texture;
        string[] rows = BodyRows(look);
        Dictionary<char, string> map = BodyMap(look);
        int w = rows[0].Length, h = rows.Length;
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                char c = rows[y][x];
                if (c == '.' || !map.TryGetValue(c, out string name))
                    continue;
                bool flat = name[0] == '!';
                int index = kit != null ? kit.ColorIndex(flat ? name.Substring(1) : name) : 0;
                pixels[(h - 1 - y) * w + x] = new Color32((byte)Mathf.Max(0, index), flat ? (byte)255 : (byte)0, 0, 255);
            }
        }
        texture = new Texture2D(w, h, TextureFormat.RGBA32, false, true) {
            name = "Drop " + key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        bodies[key] = texture;
        return texture;
    }

    public static Material BodyMaterial(CityKit kit, DropLook look) {
        string key = look.Key;
        if (materials.TryGetValue(key, out Material material) && material != null)
            return material;
        var shader = Resources.Load<Shader>("SynthGame/CitySprite");
        material = new Material(shader) { name = "Drop " + key, hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture("_MainTex", BodyTexture(kit, look));
        material.SetFloat("_Lift", 1f);
        materials[key] = material;
        return material;
    }

    // ---------------------------------------------------------------- ground and light effects

    static readonly float[,] bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };
    static float Bay(int x, int y) => (bayer[y & 3, x & 3] + 0.5f) / 16f;

    // A palette colour (the Soft Stone palette's when the kit has it)
    public static Color32 Colour(CityKit kit, string key, float alpha = 1f) {
        Color32 c = kit != null ? kit.ColorOf(kit.ColorIndex(key), Palette) : new Color32(255, 255, 255, 255);
        c.a = (byte)Mathf.RoundToInt(alpha * 255f);
        return c;
    }

    static readonly Dictionary<string, Sprite[]> sheets = new Dictionary<string, Sprite[]>();

    // Frames laid side by side, each `w` x `h`, pixels given top row first
    static Sprite[] Sheet(string key, int frames, int w, int h, Vector2 pivot, System.Action<int, Color32[]> draw) {
        if (sheets.TryGetValue(key, out Sprite[] sprites) && sprites != null && sprites.Length > 0 && sprites[0] != null)
            return sprites;
        var texture = new Texture2D(w * frames, h, TextureFormat.RGBA32, false) {
            name = "Drop " + key, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        var all = new Color32[w * frames * h];
        var frame = new Color32[w * h];
        for (int f = 0; f < frames; f++) {
            System.Array.Clear(frame, 0, frame.Length);
            draw(f, frame);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    all[(h - 1 - y) * w * frames + f * w + x] = frame[y * w + x];
        }
        texture.SetPixels32(all);
        texture.Apply(false, false);
        sprites = new Sprite[frames];
        for (int f = 0; f < frames; f++) {
            sprites[f] = Sprite.Create(texture, new Rect(f * w, 0, w, h), pivot, 1f, 0, SpriteMeshType.FullRect);
            sprites[f].hideFlags = HideFlags.HideAndDontSave;
        }
        sheets[key] = sprites;
        return sprites;
    }

    // Frame 0: the resting ring (a dithered ellipse with a faint fill); 1..7: the pulse on the downbeat
    public static Sprite[] Ring(CityKit kit, DropLook look) {
        Color32 rest = Colour(kit, StripKey(look), 0.75f), fill = Colour(kit, StripKey(look), 0.6f), pulse = Colour(kit, HighlightKey(look));
        return Sheet("ring/" + StripKey(look), RingFrames, RingW, RingH, new Vector2(0.5f, 0.5f), (i, px) => {
            float t = i / 7f, rx = i == 0 ? 11f : 11f + 8f * t, fade = i == 0 ? 0.55f : 1f - t * 0.9f;
            for (int y = 0; y < RingH; y++) {
                for (int x = 0; x < RingW; x++) {
                    float dx = x + 0.5f - RingW / 2f, dy = (y + 0.5f - RingH / 2f) / 0.6f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(d - rx) < 0.75f) {
                        if (Bay(x, y) < fade)
                            px[y * RingW + x] = i == 0 ? rest : pulse;
                    }
                    else if (i == 0 && d < rx - 1f && Bay(x, y) < 0.13f * (1f - d / rx) + 0.03f)
                        px[y * RingW + x] = fill;
                }
            }
        });
    }

    // One frame per bob height (0..3 px): the shadow shrinks as the part rises
    public static Sprite[] Shadow(CityKit kit) {
        Color32 dark = Colour(kit, "tw0", 0.7f), light = Colour(kit, "tw0", 0.45f);
        return Sheet("shadow", ShadowFrames, ShadowW, ShadowH, new Vector2(0.5f, 0.5f), (hgt, px) => {
            float rx = 6.6f - hgt * 0.7f, ry = 2.4f - hgt * 0.25f;
            for (int y = 0; y < ShadowH; y++) {
                for (int x = 0; x < ShadowW; x++) {
                    float a = (x + 0.5f - 7.5f) / rx, b = (y + 0.5f - 3f) / ry, d = a * a + b * b;
                    if (d < 1f)
                        px[y * ShadowW + x] = d < 0.45f ? dark : light;
                }
            }
        });
    }

    // A dithered column of light, brightest at the foot; pivot at its foot
    public static Sprite Beam(CityKit kit, DropLook look) {
        int h = BeamHeight(look), core = BeamWidth(look), w = core + 2;
        if (h <= 0)
            return null;
        Color32 side = Colour(kit, StripKey(look), 0.85f), mid = Colour(kit, HighlightKey(look), 0.85f);
        return Sheet("beam/" + StripKey(look) + "/" + h, 1, w, h, new Vector2(0.5f, 0f), (_, px) => {
            for (int y = 0; y < h; y++) {
                for (int x = 0; x < w; x++) {
                    float c = Mathf.Abs(x + 0.5f - w / 2f) / (w / 2f), level = Mathf.Pow(y / (float)h, 1.6f) * (1f - c * c * 0.8f);
                    if (level > Bay(x, y) * 0.9f + 0.05f)
                        px[y * w + x] = c < 0.2f ? mid : side;
                }
            }
        })[0];
    }

    // Sparks drifting up through the beam (legendary); pivot at the foot
    public static Sprite[] Motes(CityKit kit, DropLook look) {
        Color32 hi = Colour(kit, HighlightKey(look)), lo = Colour(kit, StripKey(look));
        float[,] seeds = { { 3, 0 }, { 9, 2.5f }, { 15, 5 }, { 6, 4 }, { 12, 1.5f }, { 18, 6.5f } };
        return Sheet("motes/" + StripKey(look), MoteFrames, MoteW, MoteH, new Vector2(0.5f, 0f), (f, px) => {
            for (int s = 0; s < seeds.GetLength(0); s++) {
                float t = ((f + seeds[s, 1]) % 8f) / 8f;
                int x = (int)seeds[s, 0], y = Mathf.RoundToInt(MoteH - 2 - t * (MoteH - 4));
                if (t < 0.85f)
                    px[y * MoteW + x] = t < 0.5f ? hi : lo;
            }
        });
    }

    // A star that pops on the body's corner
    public static Sprite[] Glint(CityKit kit) {
        string[][] frames = {
            new[] { ".....", ".....", "..a..", ".....", "....." }, new[] { ".....", "..a..", ".aba.", "..a..", "....." },
            new[] { "..a..", "..a..", "aabaa", "..a..", "..a.." }, new[] { ".....", "..a..", ".aba.", "..a..", "....." } };
        Color32 a = Colour(kit, "tw7"), b = Colour(kit, "pa3");
        return Sheet("glint", GlintFrames, GlintSize, GlintSize, new Vector2(0.5f, 0.5f), (f, px) => {
            for (int y = 0; y < GlintSize; y++)
                for (int x = 0; x < GlintSize; x++) {
                    char c = frames[f][y][x];
                    if (c != '.')
                        px[y * GlintSize + x] = c == 'a' ? a : b;
                }
        });
    }

    // ---------------------------------------------------------------- timing

    // Which bob pose, ring frame (0 = resting) and glint frame (-1 = none) to show at music time
    // `ms` with a beat of `beatMs`: one bob per two beats, the ring pulses on each bar's first
    // beat at 12 fps, the glint half a bar later (bars of four beats).
    public static int BobPose(double ms, double beatMs) {
        double cycle = beatMs * 2.0, phase = ms / cycle - System.Math.Floor(ms / cycle);
        return Mathf.Clamp((int)(phase * BobPoses), 0, BobPoses - 1);
    }

    public static int RingFrame(double ms, double beatMs) {
        double bar = beatMs * 4.0, into = ms - System.Math.Floor(ms / bar) * bar;
        int f = (int)(into / 1000.0 * 12.0);
        return f < RingFrames - 1 ? f + 1 : 0;
    }

    public static int GlintFrame(double ms, double beatMs) {
        double bar = beatMs * 4.0, shifted = ms - beatMs * 2.0, into = shifted - System.Math.Floor(shifted / bar) * bar;
        int f = (int)(into / 1000.0 * 12.0);
        return f < GlintFrames ? f : -1;
    }
}
