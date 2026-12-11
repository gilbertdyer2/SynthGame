using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The music box's voice: it speaks only in notes plucked from its comb (ToneBox). Its tune is
// the melody the synth follows (TutorialTune), and its call stops one note short: the player's
// next note finishes it. The tone is a set of dev parameters (wave, brightness, envelope,
// vibrato, how unevenly it spaces its notes) with a panel to shape them and try a phrase:
// F4, or the button in the F1 dev panel. Changes are kept in PlayerPrefs.
public class CompanionVoice : MonoBehaviour
{
    [System.Serializable]
    public class Settings
    {
        public int wave = ToneBox.Comb;
        public float brightness = 0.62f;
        // Milliseconds and seconds
        public float attackMs = 3f, decay = 0.55f;
        public float volume = 0.8f;
        // Whole octaves above or below the melody
        public int octave = 1;
        // Hz, cents, seconds
        public float vibratoRate = 6.5f, vibratoDepth = 14f, vibratoDelay = 0.12f;
        // Seconds between the notes of a phrase: each gap is picked between these
        public float gapMin = 0.13f, gapMax = 0.3f;
        public int phraseLength = 5;
    }

    const string PrefsKey = "tutorial.musicBoxVoice";
    const float PanelWidth = 300f, PanelHeight = 520f;

    public static CompanionVoice Instance { get; private set; }

    public Settings settings = new Settings();
    public TutorialTune Tune { get; set; } = new TutorialTune();
    public bool Speaking { get; private set; }
    public bool PanelOpen { get; set; }
    // A note sounded (its index in the phrase): the rig kicks on each
    public event System.Action<int> Note;

    SynthPlayerInput playerInput;
    GUIStyle header, small, button, toggle;
    Vector2 scroll;

    void Awake() {
        Instance = this;
        if (PlayerPrefs.HasKey(PrefsKey))
            JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(PrefsKey), settings);
    }

    void OnDestroy() {
        if (Instance == this) Instance = null;
        if (playerInput != null) playerInput.SetBlocked(this, false);
    }

    ToneBox.Tone Tone(float vibratoScale = 1f, float decayScale = 1f) => new ToneBox.Tone {
        wave = settings.wave, brightness = settings.brightness, attack = settings.attackMs * 0.001f, decay = settings.decay * decayScale,
        vibratoRate = settings.vibratoRate, vibratoDepth = settings.vibratoDepth * vibratoScale, vibratoDelay = settings.vibratoDelay, volume = settings.volume,
    };

    float Shift(float hz) => hz * Mathf.Pow(2f, settings.octave);

    // One note now
    public void Sing(float hz, int index = 0, float vibratoScale = 1f, float decayScale = 1f) {
        ToneBox.Play(Shift(hz), Tone(vibratoScale, decayScale));
        Note?.Invoke(index);
    }

    // A phrase, its notes spaced unevenly (each gap picked between gapMin and gapMax, scaled by `pace`)
    public Coroutine Say(IList<float> hz, float pace = 1f, float vibratoScale = 1f) => StartCoroutine(Phrase(hz, pace, vibratoScale));

    public IEnumerator Phrase(IList<float> hz, float pace = 1f, float vibratoScale = 1f) {
        Speaking = true;
        for (int i = 0; i < hz.Count; i++) {
            Sing(hz[i], i, vibratoScale, i == hz.Count - 1 ? 1.5f : 1f);
            float gap = Random.Range(Mathf.Min(settings.gapMin, settings.gapMax), Mathf.Max(settings.gapMin, settings.gapMax)) * pace;
            if (i < hz.Count - 1)
                yield return new WaitForSeconds(gap);
        }
        yield return new WaitForSeconds(0.25f);
        Speaking = false;
    }

    public Coroutine Joy() => Say(Tune.Joy(), 0.45f);
    public Coroutine Fear() => Say(Tune.Fear(), 0.8f, 3.5f);
    public Coroutine Call() => Say(Tune.Call());
    public Coroutine Whole() => Say(Tune.Whole());
    public Coroutine Test() => Say(Tune.Random(Mathf.Max(2, settings.phraseLength)));

    void Update() {
        if (Input.GetKeyDown(KeyCode.F4))
            PanelOpen = !PanelOpen;
    }

    // ---------------------------------------------------------------- dev panel

    void OnGUI() {
        if (!PanelOpen || HudVisibility.Hidden)
            return;
        header ??= Faceplate.Label(15, Faceplate.Br6);
        small ??= Faceplate.Label(12, Faceplate.Br5);
        button ??= Faceplate.Button(13);
        float scale = Faceplate.GuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -5;
        var area = new Rect(12f, 60f, PanelWidth, PanelHeight);
        Faceplate.Panel(area);

        // the weapon doesn't play while the pointer is on the panel
        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / scale;
        if (playerInput == null) playerInput = FindObjectOfType<SynthPlayerInput>();
        if (playerInput != null) playerInput.SetBlocked(this, area.Contains(mouse));

        GUILayout.BeginArea(Faceplate.Inset(area, 12f));
        GUILayout.Label("MUSIC BOX VOICE (F4)", header);
        Settings s = settings;
        bool changed = false;
        int wave = GUILayout.SelectionGrid(s.wave, ToneBox.WaveNames, 4, button);
        if (wave != s.wave) { s.wave = wave; changed = true; }
        changed |= Slider("Brightness", ref s.brightness, 0f, 1f, "0.00");
        changed |= Slider("Attack (ms)", ref s.attackMs, 1f, 80f, "0");
        changed |= Slider("Decay (s)", ref s.decay, 0.08f, 2.5f, "0.00");
        changed |= Slider("Volume", ref s.volume, 0f, 1f, "0.00");
        float octave = s.octave;
        if (Slider("Octave", ref octave, -2f, 3f, "0")) { s.octave = Mathf.RoundToInt(octave); changed = true; }
        GUILayout.Space(4);
        GUILayout.Label("Vibrato", small);
        changed |= Slider("Rate (Hz)", ref s.vibratoRate, 0f, 14f, "0.0");
        changed |= Slider("Depth (cents)", ref s.vibratoDepth, 0f, 120f, "0");
        changed |= Slider("Delay (s)", ref s.vibratoDelay, 0f, 0.8f, "0.00");
        GUILayout.Space(4);
        GUILayout.Label("Phrase: the gap between notes is random between", small);
        changed |= Slider("Gap min (s)", ref s.gapMin, 0.03f, 0.8f, "0.00");
        changed |= Slider("Gap max (s)", ref s.gapMax, 0.03f, 1.2f, "0.00");
        float length = s.phraseLength;
        if (Slider("Notes", ref length, 2f, 9f, "0")) { s.phraseLength = Mathf.RoundToInt(length); changed = true; }
        GUILayout.Space(6);
        if (GUILayout.Button("TEST PHRASE", button)) Test();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Call", button)) Call();
        if (GUILayout.Button("Whole", button)) Whole();
        if (GUILayout.Button("Joy", button)) Joy();
        if (GUILayout.Button("Fear", button)) Fear();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset", button)) { settings = new Settings(); changed = true; }
        if (GUILayout.Button("Copy values", button)) GUIUtility.systemCopyBuffer = JsonUtility.ToJson(settings, true);
        GUILayout.EndHorizontal();
        GUILayout.Label("Kept between sessions. \"Copy values\" puts them on the clipboard as JSON (to bake in as the defaults).", small);
        GUILayout.EndArea();
        if (changed)
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(settings));
    }

    bool Slider(string name, ref float value, float min, float max, string format) {
        GUILayout.BeginHorizontal();
        GUILayout.Label(name, small, GUILayout.Width(96f));
        float next = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(120f));
        GUILayout.Label(value.ToString(format), small, GUILayout.Width(40f));
        GUILayout.EndHorizontal();
        if (Mathf.Approximately(next, value))
            return false;
        value = next;
        return true;
    }
}
