using UnityEngine;

// Player-facing settings (music, synth and ambience volume, depth lean, dormant enemies), saved in PlayerPrefs. Audio code reads these
// directly each time it sets a level, and PixelView reads the lean every frame, so a change
// applies to everything at once.
public static class GameSettings
{
    const string MusicKey = "settings.musicVolume", SynthKey = "settings.synthVolume", AmbienceKey = "settings.ambienceVolume", DepthKey = "settings.depthLean", DormantKey = "settings.dormantEnemies";

    // How much the view leans tall things outward (DepthLean)
    public enum DepthLevel { Off, Subtle, Strong }
    public static readonly string[] DepthNames = { "Off", "Subtle", "Strong" };

    static float? music, synth, ambience;
    static DepthLevel? depth;

    // Backing track level (0–1)
    public static float MusicVolume {
        get => music ?? (music = Load(MusicKey, 0.8f)).Value;
        set => Save(MusicKey, ref music, value);
    }

    // The weapon's voices: held note, flying notes and impacts (0–1)
    public static float SynthVolume {
        get => synth ?? (synth = Load(SynthKey, 1f)).Value;
        set => Save(SynthKey, ref synth, value);
    }

    // The ambience loop that plays under everything in game (GameAudio)
    public static float AmbienceVolume {
        get => ambience ?? (ambience = Load(AmbienceKey, 0.6f)).Value;
        set => Save(AmbienceKey, ref ambience, value);
    }

    // Depth lean: Off, Subtle (default) or Strong
    public static DepthLevel Depth {
        get => depth ?? (depth = (DepthLevel)Mathf.Clamp(PlayerPrefs.GetInt(DepthKey, (int)DepthLevel.Subtle), 0, DepthNames.Length - 1)).Value;
        set {
            if (depth == value)
                return;
            depth = value;
            PlayerPrefs.SetInt(DepthKey, (int)value);
        }
    }

    static bool? dormant;

    // Rooms show their first wave standing dormant (visible, invulnerable) before the fight starts,
    // and later waves walk in through the room's entrances; off, every wave spawns in on a telegraph
    public static bool DormantEnemies {
        get => DormantOverride ?? dormant ?? (dormant = PlayerPrefs.GetInt(DormantKey, 1) != 0).Value;
        set {
            if (dormant == value)
                return;
            dormant = value;
            PlayerPrefs.SetInt(DormantKey, value ? 1 : 0);
        }
    }

    // Tests pin the behaviour here without touching the saved setting
    public static bool? DormantOverride { get; set; }

    static float Load(string key, float fallback) {
        return Mathf.Clamp01(PlayerPrefs.GetFloat(key, fallback));
    }

    static void Save(string key, ref float? field, float value) {
        value = Mathf.Clamp01(value);
        if (field == value)
            return;
        field = value;
        PlayerPrefs.SetFloat(key, value);
    }
}
