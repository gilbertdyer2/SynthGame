using UnityEngine;

// A small synth for the tutorial's own sounds (the music box's voice, the bells): a few voices
// mixed in OnAudioFilterRead on a Unity AudioSource, so their tone can be shaped live from the
// dev panel (wave, brightness, envelope, vibrato) without touching the Wwise project. The weapon
// keeps its Wwise voices; this follows the synth volume setting and SynthAudio.Muted.
public class ToneBox : MonoBehaviour
{
    public const int Comb = 0, Sine = 1, Triangle = 2, Reed = 3;
    public static readonly string[] WaveNames = { "Comb", "Sine", "Tri", "Reed" };

    [System.Serializable]
    public struct Tone
    {
        public int wave;
        // 0..1: how much of the upper partials rings with the note
        public float brightness;
        // Seconds
        public float attack, decay;
        // Hz, cents, and seconds before the vibrato comes in
        public float vibratoRate, vibratoDepth, vibratoDelay;
        public float volume;
    }

    // A struck bell: bright, long, still
    public static readonly Tone Bell = new Tone { wave = Comb, brightness = 0.8f, attack = 0.002f, decay = 1.3f, volume = 0.55f };

    struct Voice
    {
        public bool on;
        public Tone tone;
        public float hz, age, wait;
        public double phase, vibrato;
    }

    const int Voices = 10;
    static ToneBox instance;
    readonly Voice[] voices = new Voice[Voices];
    readonly object gate = new object();
    float sampleRate = 48000f;
    float level = 1f;

    // Notes started since the scene loaded (tests: there is no audio device to listen to)
    public static int Played { get; private set; }

    static ToneBox Instance {
        get {
            if (instance == null && Application.isPlaying) {
                var go = new GameObject("Tone Box");
                instance = go.AddComponent<ToneBox>();
            }
            return instance;
        }
    }

    // Sounds a note, `delay` seconds from now
    public static void Play(float hz, Tone tone, float delay = 0f) {
        Played++;
        if (SynthAudio.Muted || Application.isBatchMode || hz <= 0f)
            return;
        ToneBox box = Instance;
        if (box == null)
            return;
        lock (box.gate) {
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < Voices; i++) {
                if (!box.voices[i].on) { slot = i; break; }
                if (box.voices[i].age > oldest) { oldest = box.voices[i].age; slot = i; }
            }
            box.voices[slot] = new Voice { on = true, tone = tone, hz = hz, wait = Mathf.Max(0f, delay) };
        }
    }

    void Awake() {
        sampleRate = AudioSettings.outputSampleRate;
        var source = gameObject.AddComponent<AudioSource>();
        // a silent looping clip keeps the source (and this filter) running
        source.clip = AudioClip.Create("Silence", 1024, 1, (int)sampleRate, false);
        source.loop = true;
        source.spatialBlend = 0f;
        source.Play();
    }

    void Update() => level = GameSettings.SynthVolume;

    void OnDestroy() {
        if (instance == this) instance = null;
    }

    void OnAudioFilterRead(float[] data, int channels) {
        float dt = 1f / sampleRate;
        int frames = data.Length / channels;
        lock (gate) {
            for (int v = 0; v < Voices; v++) {
                if (!voices[v].on) continue;
                Voice voice = voices[v];
                Tone t = voice.tone;
                float attack = Mathf.Max(0.0005f, t.attack), decay = Mathf.Max(0.02f, t.decay);
                for (int n = 0; n < frames; n++) {
                    if (voice.wait > 0f) { voice.wait -= dt; continue; }
                    float age = voice.age;
                    float env = Mathf.Min(1f, age / attack) * Mathf.Exp(-age / decay);
                    float bend = 0f;
                    if (t.vibratoDepth > 0f && t.vibratoRate > 0f) {
                        float fade = t.vibratoDelay > 0f ? Mathf.Clamp01((age - t.vibratoDelay * 0.5f) / t.vibratoDelay) : 1f;
                        voice.vibrato += t.vibratoRate * dt;
                        bend = Mathf.Sin((float)(voice.vibrato * 2.0 * System.Math.PI)) * t.vibratoDepth * fade;
                    }
                    float hz = voice.hz * Mathf.Pow(2f, bend / 1200f);
                    voice.phase += hz * dt;
                    float p = (float)(voice.phase - System.Math.Floor(voice.phase)) * 2f * Mathf.PI;
                    float s = Sample(t.wave, p, t.brightness, age, decay);
                    float sample = s * env * t.volume * level * 0.3f;
                    for (int c = 0; c < channels; c++)
                        data[n * channels + c] += sample;
                    voice.age += dt;
                }
                if (voice.age > decay * 6f)
                    voice.on = false;
                voices[v] = voice;
            }
        }
        // soft limit
        for (int i = 0; i < data.Length; i++) {
            float x = data[i];
            data[i] = x / (1f + Mathf.Abs(x));
        }
    }

    static float Sample(int wave, float p, float bright, float age, float decay) {
        switch (wave) {
            case Sine:
                return Mathf.Sin(p) + bright * 0.25f * Mathf.Sin(2f * p);
            case Triangle: {
                float tri = Mathf.Asin(Mathf.Sin(p)) * (2f / Mathf.PI);
                return tri + bright * 0.2f * Mathf.Sin(3f * p);
            }
            case Reed:
                return Mathf.Sin(p) + bright * (0.45f * Mathf.Sin(3f * p) + 0.25f * Mathf.Sin(5f * p) + 0.12f * Mathf.Sin(7f * p));
            default: {
                // a comb tooth: the fundamental with quick, slightly sharp upper partials
                float k1 = Mathf.Exp(-age / (decay * 0.45f)), k2 = Mathf.Exp(-age / (decay * 0.22f)), k3 = Mathf.Exp(-age / (decay * 0.1f));
                return Mathf.Sin(p) + bright * (0.5f * k1 * Mathf.Sin(2.003f * p) + 0.34f * k2 * Mathf.Sin(3.01f * p) + 0.22f * k3 * Mathf.Sin(5.42f * p));
            }
        }
    }
}
