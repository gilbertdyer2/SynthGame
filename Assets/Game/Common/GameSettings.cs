using UnityEngine;

// Player-facing settings (volumes for now), saved in PlayerPrefs. Audio code reads these
// directly each time it sets a level, so a change applies to everything at once.
public static class GameSettings
{
    const string MusicKey = "settings.musicVolume", SynthKey = "settings.synthVolume";

    static float? music, synth;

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
