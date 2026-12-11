using UnityEngine;

// The enemies that sing: each has its own octave and volume (the sousaphone's stomp and air
// blast share one; the mech plays the sousaphone's short notes on its own settings)
public enum EnemyVoice { Cornet, Nyatiti, Bassoon, Sousaphone, Mech }

// Dev settings for the game's sounds (F1 panel > Sound), kept in PlayerPrefs so tuning by ear
// survives a restart: each enemy voice's octave and volume, the nyatiti buzz, the hurt sound and
// the hit echo. The player-facing ambience volume is in GameSettings.
public static class SoundSettings
{
    public static readonly string[] VoiceNames = { "Cornet E-3", "Nyatiti E-2", "Bassoon E-4", "Sousaphone E-1", "Mech MB-1" };
    // Scientific octaves (C4 = middle C)
    static readonly int[] DefaultOctave = { 4, 4, 3, 2, 2 };
    const float DefaultVolume = 0.8f;
    public const int MinOctave = 1, MaxOctave = 6;
    public const int MaxEchoOctaves = 3;

    // Tests turn this off so they don't overwrite the saved values
    public static bool Persist { get; set; } = true;

    static int[] octave;
    static float[] volume;
    static float? buzz, hurt, echoVolume, echoSeconds;
    static bool? echo;
    static int? echoOctaves;

    static int Count => DefaultOctave.Length;

    public static int Octave(EnemyVoice v) {
        Load();
        return octave[(int)v];
    }

    public static void SetOctave(EnemyVoice v, int value) {
        Load();
        octave[(int)v] = Mathf.Clamp(value, MinOctave, MaxOctave);
        SaveInt(Key(v, "octave"), octave[(int)v]);
    }

    public static float Volume(EnemyVoice v) {
        Load();
        return volume[(int)v];
    }

    public static void SetVolume(EnemyVoice v, float value) {
        Load();
        volume[(int)v] = Mathf.Clamp01(value);
        SaveFloat(Key(v, "volume"), volume[(int)v]);
    }

    // The nyatiti's flying buzz
    public static float BuzzVolume {
        get => buzz ?? (buzz = LoadFloat("dev.sound.buzz", 0.5f)).Value;
        set { buzz = Mathf.Clamp01(value); SaveFloat("dev.sound.buzz", buzz.Value); }
    }

    public static float HurtVolume {
        get => hurt ?? (hurt = LoadFloat("dev.sound.hurt", 0.8f)).Value;
        set { hurt = Mathf.Clamp01(value); SaveFloat("dev.sound.hurt", hurt.Value); }
    }

    // Hit echo: a landed note replays the synth this many octaves up (or down)
    public static bool HitEcho {
        get => echo ?? (echo = Persist && PlayerPrefs.GetInt("dev.sound.echo", 0) != 0).Value;
        set { echo = value; SaveInt("dev.sound.echo", value ? 1 : 0); }
    }

    public static int HitEchoOctaves {
        get => echoOctaves ?? (echoOctaves = Mathf.Clamp((Persist ? PlayerPrefs.GetInt("dev.sound.echoOctaves", 1) : 1), -MaxEchoOctaves, MaxEchoOctaves)).Value;
        set { echoOctaves = Mathf.Clamp(value, -MaxEchoOctaves, MaxEchoOctaves); SaveInt("dev.sound.echoOctaves", echoOctaves.Value); }
    }

    public static float HitEchoVolume {
        get => echoVolume ?? (echoVolume = LoadFloat("dev.sound.echoVolume", 0.5f)).Value;
        set { echoVolume = Mathf.Clamp01(value); SaveFloat("dev.sound.echoVolume", echoVolume.Value); }
    }

    // How long the echo sounds before it is stopped
    public static float HitEchoSeconds {
        get => echoSeconds ?? (echoSeconds = Mathf.Clamp((Persist ? PlayerPrefs.GetFloat("dev.sound.echoSeconds", 0.3f) : 0.3f), 0.05f, 1.5f)).Value;
        set { echoSeconds = Mathf.Clamp(value, 0.05f, 1.5f); SaveFloat("dev.sound.echoSeconds", echoSeconds.Value); }
    }

    public static void ResetVoices() {
        Load();
        for (int i = 0; i < Count; i++) {
            SetOctave((EnemyVoice)i, DefaultOctave[i]);
            SetVolume((EnemyVoice)i, DefaultVolume);
        }
        BuzzVolume = 0.5f;
        HurtVolume = 0.8f;
    }

    // Forget the cached values (tests, after changing Persist)
    public static void Reload() {
        octave = null;
        volume = null;
        buzz = hurt = echoVolume = echoSeconds = null;
        echo = null;
        echoOctaves = null;
    }

    static void Load() {
        if (octave != null)
            return;
        octave = new int[Count];
        volume = new float[Count];
        for (int i = 0; i < Count; i++) {
            octave[i] = Persist ? Mathf.Clamp(PlayerPrefs.GetInt(Key((EnemyVoice)i, "octave"), DefaultOctave[i]), MinOctave, MaxOctave) : DefaultOctave[i];
            volume[i] = Persist ? LoadFloat(Key((EnemyVoice)i, "volume"), DefaultVolume) : DefaultVolume;
        }
    }

    static string Key(EnemyVoice v, string what) => "dev.sound." + v + "." + what;

    static float LoadFloat(string key, float fallback) => Persist ? Mathf.Clamp01(PlayerPrefs.GetFloat(key, fallback)) : fallback;

    static void SaveFloat(string key, float value) {
        if (Persist)
            PlayerPrefs.SetFloat(key, value);
    }

    static void SaveInt(string key, int value) {
        if (Persist)
            PlayerPrefs.SetInt(key, value);
    }
}
