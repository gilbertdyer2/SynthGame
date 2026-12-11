using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// The game's sounds that aren't the synth, on Unity audio like the backing tracks: enemy attack
// notes, the nyatiti's buzz, the player's hurt sound and the ambience loop. An attack note is
// one of the track's scale notes outside the chord the music is playing (OutsideChord), in the
// voice's octave (SoundSettings), cut from its sample sheet (SoundBank). One host lives across
// scenes; sounds are 2D, quieter and panned by where they are relative to the player.
public class GameAudio : MonoBehaviour
{
    const int VoiceCount = 16;
    const float NearDistance = 5f, FarDistance = 20f, FarVolume = 0.25f, PanWidth = 12f, MaxPan = 0.6f;
    // At most this many notes of one voice start this close together (a pack of cornets)
    const float CrowdSeconds = 0.06f;
    const int CrowdMax = 2;
    const float ChordLookaheadMs = 30f;
    const float AmbienceFadeSeconds = 1.5f, BuzzFadeSeconds = 0.4f;
    const float HurtSemitones = 2f;

    public static GameAudio Instance { get; private set; }
    // Every enemy note chosen (voice, MIDI note), also when nothing can be heard: tests, readouts
    public static event Action<EnemyVoice, int> NotePlayed;
    // The hurt sound was asked for, with its pitch factor
    public static event Action<float> HurtPlayed;

    SoundBank bank;
    AudioSource[] voices;
    double[] voiceEnds;
    int nextVoice;
    readonly float[,] recent = new float[Enum.GetValues(typeof(EnemyVoice)).Length, CrowdMax];
    readonly int[] lastMidi = { -1, -1, -1, -1, -1 };
    AudioSource ambience;
    AudioSource hurt;
    PlayerController hurtSource;
    EnvelopeWeapon weapon;
    MelodyTrack scaleTrack;
    int scale = OutsideChord.DMajor;

    class Buzz { public AudioSource source; public Enemy enemy; }
    readonly List<Buzz> buzzes = new List<Buzz>();

    public static int LastMidi(EnemyVoice voice) => Instance != null ? Instance.lastMidi[(int)voice] : -1;

    // Playing: in a scene with a player, not on the title screen or in the intro cutscene
    public static bool InGame => PlayerController.Instance != null
        && !(LaunchMenu.Current != null && LaunchMenu.Current.IsOpen) && IntroCutscene.Current == null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install() {
        Ensure();
    }

    static GameAudio Ensure() {
        if (Instance == null) {
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            go.AddComponent<GameAudio>();
        }
        return Instance;
    }

    void Awake() {
        Instance = this;
        bank = SoundBank.Load();
        voices = new AudioSource[VoiceCount];
        voiceEnds = new double[VoiceCount];
        for (int i = 0; i < VoiceCount; i++)
            voices[i] = NewSource(false);
        ambience = NewSource(true);
        hurt = NewSource(false);
        for (int v = 0; v < recent.GetLength(0); v++)
            for (int k = 0; k < CrowdMax; k++)
                recent[v, k] = -1f;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureListener();
    }

    void OnDestroy() {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
            Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
        EnsureListener();
    }

    // The scenes listen through Wwise; Unity audio needs a listener of its own to be heard
    void EnsureListener() {
        if (FindObjectOfType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();
    }

    AudioSource NewSource(bool loop) {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = loop;
        return source;
    }

    // ---------------------------------------------------------------- enemy notes

    // An enemy attack's note at a ground position; returns the MIDI note chosen (-1: no sound bank)
    public static int PlayEnemy(EnemyVoice voice, Vector2 position, bool longNote = false) {
        GameAudio self = Ensure();
        return self != null ? self.Play(voice, position, longNote) : -1;
    }

    int Play(EnemyVoice voice, Vector2 position, bool longNote) {
        SampleSheet sheet = bank != null ? bank.Sheet(voice, longNote) : null;
        int midi = ChooseNote(voice, sheet);
        lastMidi[(int)voice] = midi;
        NotePlayed?.Invoke(voice, midi);

        float volume = SoundSettings.Volume(voice) * Attenuation(position);
        if (sheet == null || sheet.IsEmpty || volume <= 0f || Crowded(voice) || !sheet.TryGet(midi, out NoteSlice slice))
            return midi;
        int index = nextVoice;
        AudioSource source = voices[index];
        nextVoice = (nextVoice + 1) % voices.Length;
        source.Stop();
        source.clip = sheet.clip;
        source.pitch = 1f;
        source.volume = volume;
        source.panStereo = Pan(position);
        source.timeSamples = Mathf.Clamp(Mathf.RoundToInt(slice.start * sheet.clip.frequency), 0, sheet.clip.samples - 1);
        double now = AudioSettings.dspTime;
        source.PlayScheduled(now);
        source.SetScheduledEndTime(now + slice.length);
        voiceEnds[index] = now + slice.length;
        return midi;
    }

    int ChooseNote(EnemyVoice voice, SampleSheet sheet) {
        Harmony(out _, out int allowed);
        int low = sheet != null && !sheet.IsEmpty ? sheet.Lowest : 0;
        int high = sheet != null && !sheet.IsEmpty ? sheet.Highest : 127;
        return OutsideChord.Pick(allowed, SoundSettings.Octave(voice), low, high, lastMidi[(int)voice], UnityEngine.Random.value);
    }

    // The pitch classes sounding now (the music's chord and the note the player holds) and the
    // ones enemies may sing
    public static void Harmony(out int chord, out int allowed) {
        GameAudio self = Instance;
        MusicConductor conductor = MusicConductor.Active;
        MelodyTrack melody = conductor != null && conductor.Playing ? conductor.Melody : null;
        int scale = OutsideChord.DMajor;
        if (melody != null) {
            if (self != null && self.scaleTrack != melody) {
                self.scaleTrack = melody;
                self.scale = OutsideChord.ScaleOf(melody);
            }
            scale = self != null ? self.scale : OutsideChord.ScaleOf(melody);
        }
        chord = melody != null ? OutsideChord.ChordAt(melody, conductor.TimeMs + ChordLookaheadMs) : 0;
        EnvelopeWeapon held = self != null ? self.Weapon() : null;
        if (held != null && held.QuantizedGate && held.LastMidi >= 0)
            chord |= OutsideChord.Bit(held.LastMidi);
        allowed = OutsideChord.Allowed(scale, chord);
    }

    EnvelopeWeapon Weapon() {
        PlayerController player = PlayerController.Instance;
        if (player == null)
            return null;
        if (weapon == null || weapon.gameObject != player.gameObject)
            weapon = player.GetComponent<EnvelopeWeapon>();
        return weapon;
    }

    bool Crowded(EnemyVoice voice) {
        int v = (int)voice;
        float now = Time.unscaledTime;
        int oldest = 0;
        for (int k = 0; k < CrowdMax; k++) {
            if (recent[v, k] < recent[v, oldest])
                oldest = k;
        }
        if (recent[v, oldest] >= 0f && now - recent[v, oldest] < CrowdSeconds)
            return true;
        recent[v, oldest] = now;
        return false;
    }

    static float Attenuation(Vector2 position) {
        PlayerController player = PlayerController.Instance;
        if (player == null)
            return 1f;
        float distance = Vector2.Distance(position, player.transform.position);
        return Mathf.Lerp(1f, FarVolume, Mathf.InverseLerp(NearDistance, FarDistance, distance));
    }

    static float Pan(Vector2 position) {
        PlayerController player = PlayerController.Instance;
        if (player == null)
            return 0f;
        return Mathf.Clamp(View.ScreenX(position - (Vector2)player.transform.position) / PanWidth, -MaxPan, MaxPan);
    }

    // ---------------------------------------------------------------- loops and the hurt sound

    void Update() {
        float dt = Time.unscaledDeltaTime;
        // Backs up the scheduled end: a note never runs on into the next one on its sheet
        double now = AudioSettings.dspTime;
        for (int i = 0; i < voices.Length; i++) {
            if (voices[i].isPlaying && voiceEnds[i] > 0 && now > voiceEnds[i] + 0.02) {
                voices[i].Stop();
                voiceEnds[i] = 0;
            }
        }
        UpdateAmbience(dt);
        UpdateBuzz(dt);
        WatchPlayer();
    }

    void UpdateAmbience(float dt) {
        AudioClip clip = bank != null ? bank.ambience : null;
        float target = InGame && clip != null ? GameSettings.AmbienceVolume : 0f;
        if (target > 0f && !ambience.isPlaying) {
            ambience.clip = clip;
            ambience.volume = 0f;
            ambience.Play();
        }
        ambience.volume = Mathf.MoveTowards(ambience.volume, target, dt / AmbienceFadeSeconds);
        if (target <= 0f && ambience.isPlaying && ambience.volume <= 0f)
            ambience.Stop();
    }

    // Each living nyatiti buzzes; the loop fades out when it dies
    void UpdateBuzz(float dt) {
        for (int i = buzzes.Count - 1; i >= 0; i--) {
            Buzz b = buzzes[i];
            bool alive = b.enemy != null && !b.enemy.IsDead && b.enemy.isActiveAndEnabled;
            float target = alive ? SoundSettings.BuzzVolume * Attenuation(b.enemy.transform.position) : 0f;
            b.source.volume = Mathf.MoveTowards(b.source.volume, target, dt / BuzzFadeSeconds);
            if (alive)
                b.source.panStereo = Pan(b.enemy.transform.position);
            else if (b.source.volume <= 0f) {
                Destroy(b.source);
                buzzes.RemoveAt(i);
            }
        }
        AudioClip[] loops = bank != null ? bank.nyatitiBuzz : null;
        if (loops == null || loops.Length == 0)
            return;
        foreach (Enemy enemy in Enemy.Active) {
            if (!(enemy is FlyerEnemy) || enemy.IsDead || Buzzing(enemy))
                continue;
            AudioClip clip = loops[UnityEngine.Random.Range(0, loops.Length)];
            if (clip == null)
                continue;
            AudioSource source = NewSource(true);
            source.clip = clip;
            source.volume = 0f;
            // Started somewhere in the loop so a flock doesn't buzz in unison
            source.timeSamples = UnityEngine.Random.Range(0, clip.samples);
            source.Play();
            buzzes.Add(new Buzz { source = source, enemy = enemy });
        }
    }

    bool Buzzing(Enemy enemy) {
        foreach (Buzz b in buzzes) {
            if (b.enemy == enemy)
                return true;
        }
        return false;
    }

    public static int BuzzCount => Instance != null ? Instance.buzzes.Count : 0;
    public static float AmbienceLevel => Instance != null ? Instance.ambience.volume : 0f;

    void WatchPlayer() {
        PlayerController player = PlayerController.Instance;
        if (player == hurtSource)
            return;
        if (hurtSource != null)
            hurtSource.Hurt -= OnPlayerHurt;
        hurtSource = player;
        if (hurtSource != null)
            hurtSource.Hurt += OnPlayerHurt;
    }

    void OnPlayerHurt(DamageInfo info) {
        // A little higher or lower each time
        float pitch = Mathf.Pow(2f, UnityEngine.Random.Range(-HurtSemitones, HurtSemitones) / 12f);
        HurtPlayed?.Invoke(pitch);
        AudioClip clip = bank != null ? bank.playerHurt : null;
        if (clip == null || SoundSettings.HurtVolume <= 0f)
            return;
        hurt.pitch = pitch;
        hurt.PlayOneShot(clip, SoundSettings.HurtVolume);
    }
}
