using UnityEngine;

// Player-facing settings (volumes, depth lean), saved in PlayerPrefs. Audio code reads these
// directly each time it sets a level, and PixelView reads the lean every frame, so a change
// applies to everything at once.
public static class GameSettings
{
    const string MusicKey = "settings.musicVolume", SynthKey = "settings.synthVolume", DepthKey = "settings.depthLean";

    // How much the view leans tall things outward (DepthLean)
    public enum DepthLevel { Off, Subtle, Strong }
    public static readonly string[] DepthNames = { "Off", "Subtle", "Strong" };

    static float? music, synth;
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
