using System;
using UnityEngine;

// Practice-scene overlay (IMGUI, so the scene needs no UI prefabs):
//  - live envelope graph with a playhead, so you can see press/hold/release turn into hits
//  - pure <-> harsh meter with the resulting stats
//  - the patch bay editor, only available while standing in a PatchBayStation
//  - a "Show HUD" checkbox in the bottom-right corner (also on H) hides the info panels
public class DemoHUD : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode patchBayKey = KeyCode.E;
    [SerializeField] KeyCode resetDummiesKey = KeyCode.R;
    [SerializeField] KeyCode toggleHudKey = KeyCode.H;
    [SerializeField] bool showHud = true;
    [SerializeField] string helpTitle = "ADSR PRACTICE";
    [Tooltip("Extra lines appended to the help box")]
    [SerializeField] string[] extraHelp = new string[0];

    static readonly string[] ShapeNames = Enum.GetNames(typeof(EnvelopeShapeKind));
    static readonly string[] WaveNames = Enum.GetNames(typeof(Waveform));
    static readonly string[] DetuneNames = Enum.GetNames(typeof(DetuneNotch));
    static readonly string[] ModuleNames = Enum.GetNames(typeof(SignalModule));
    static readonly string[] ModNames = Enum.GetNames(typeof(ModTarget));
    static readonly string[] NotchNames = { "0", "1", "2", "3" };
    static readonly StageMask[] Stages = { StageMask.Attack, StageMask.Decay, StageMask.Sustain, StageMask.Release };

    static readonly Color PureColor = new Color(0.4f, 0.85f, 1f);
    static readonly Color HarshColor = new Color(1f, 0.35f, 0.45f);
    static readonly Color DimColor = new Color(1f, 1f, 1f, 0.25f);

    PatchBayStation[] stations;
    TrainingDummy[] dummies;
    bool patchBayOpen;
    SynthPatch editing;
    float estimatedDps;
    Rect windowRect = new Rect(0, 0, 440, 0);
    Vector2 scroll;
    Rect hudToggleScreenRect;  // GUI space (y down), unscaled pixels
    bool clickBlocked;
    GUIStyle smallLabel, headerLabel, centeredLabel, toggleStyle;

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
        stations = FindObjectsOfType<PatchBayStation>();
        dummies = FindObjectsOfType<TrainingDummy>();
    }

    void OnEnable() {
        if (weapon != null)
            weapon.PatchChanged += OnPatchChanged;
    }

    void OnDisable() {
        if (weapon != null)
            weapon.PatchChanged -= OnPatchChanged;
    }

    void Start() {
        if (weapon != null && weapon.Stats != null)
            OnPatchChanged(weapon.Stats);
    }

    void OnPatchChanged(PatchStats stats) {
        estimatedDps = DpsEstimator.Estimate(stats, weapon.Tuning);
    }

    PatchBayStation CurrentStation {
        get {
            foreach (var station in stations) {
                if (station != null && station.Visitor == weapon)
                    return station;
            }
            return null;
        }
    }

    void Update() {
        if (weapon == null)
            return;

        if (Input.GetKeyDown(patchBayKey)) {
            if (patchBayOpen)
                SetPatchBayOpen(false);
            else if (CurrentStation != null)
                SetPatchBayOpen(true);
        }
        if (patchBayOpen && (Input.GetKeyDown(KeyCode.Escape) || CurrentStation == null))
            SetPatchBayOpen(false);

        if (Input.GetKeyDown(toggleHudKey))
            showHud = !showHud;

        // Clicks on the HUD toggle or the patch bay (including its Close button) shouldn't
        // also play a note. Decide while the buttons are up and keep that for the whole
        // press, so a note started elsewhere isn't cut off when aiming over the corner.
        if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) {
            Vector2 mouse = Input.mousePosition;
            mouse.y = Screen.height - mouse.y;
            clickBlocked = patchBayOpen || hudToggleScreenRect.Contains(mouse);
        }
        if (playerInput != null)
            playerInput.InputBlocked = patchBayOpen || clickBlocked;

        if (Input.GetKeyDown(resetDummiesKey)) {
            foreach (var dummy in dummies) {
                if (dummy != null)
                    dummy.ResetStats();
            }
        }
    }

    void SetPatchBayOpen(bool open) {
        patchBayOpen = open;
        if (open)
            editing = weapon.Patch.Clone();
    }

    // ---------------------------------------------------------------- drawing

    // Layout is authored for a 1600x900 view and scaled to fit, so small Game views
    // shrink the HUD instead of clipping it. Panels size themselves to their text.
    const float RefWidth = 1600f, RefHeight = 900f;
    const float Margin = 12f, Pad = 8f;
    const float HelpWidth = 360f, EnvelopeWidth = 400f, ToneWidth = 380f;
    const float GraphHeight = 100f, GraphLabelRoom = 20f;
    static readonly GUIContent TempContent = new GUIContent();

    void OnGUI() {
        if (weapon == null || weapon.Stats == null)
            return;
        EnsureStyles();

        float scale = Mathf.Clamp(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight), 0.7f, 3f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        Rect toggle = DrawHudToggle(width, height);
        hudToggleScreenRect = new Rect(toggle.x * scale, toggle.y * scale, toggle.width * scale, toggle.height * scale);

        if (showHud) {
            DrawHelp(Margin, Margin, HelpWidth);

            float bottom = height - Margin;
            float envelopeTop = DrawEnvelopePanel(Margin, bottom, EnvelopeWidth);
            float toneX = Margin * 2 + EnvelopeWidth;
            if (toneX + ToneWidth + Margin <= toggle.x)
                DrawTonePanel(toneX, bottom, ToneWidth);
            else
                DrawTonePanel(Margin, envelopeTop - Margin, EnvelopeWidth);
        }

        if (patchBayOpen) {
            windowRect.x = width - windowRect.width - Margin;
            windowRect.y = Margin;
            windowRect.height = toggle.y - Margin * 2;
            GUI.Window(0, windowRect, DrawPatchBay, "PATCH BAY");
        }
        else if (CurrentStation != null) {
            GUI.Label(new Rect(width * 0.5f - 200, height * 0.5f + 60, 400, 30),
                      "Press " + patchBayKey + " to open the patch bay", centeredLabel);
        }
    }

    Rect DrawHudToggle(float width, float height) {
        string text = " Show HUD (" + toggleHudKey + ")";
        TempContent.text = text;
        Vector2 size = toggleStyle.CalcSize(TempContent) + new Vector2(12f, 6f);
        Rect area = new Rect(width - size.x - Margin, height - size.y - Margin, size.x, size.y);
        GUI.Box(area, GUIContent.none);
        showHud = GUI.Toggle(new Rect(area.x + 6, area.y + 3, size.x - 12, size.y - 6), showHud, text, toggleStyle);
        return area;
    }

    void DrawHelp(float x, float top, float width) {
        var lines = new System.Collections.Generic.List<string> {
            "WASD move  |  aim with mouse",
            "Hold LMB: play the note (press / hold / release)",
            "Hold RMB: Special mod slot" + (weapon.ModSlotUnlocked ? "" : " (locked)"),
        };
        if (weapon.GetComponent<PlayerController>() != null)
            lines.Add("Space / Shift: dash (i-frames)");
        lines.Add(patchBayKey + " at the patch bay: edit patch");
        lines.Add(dummies.Length > 0 ? resetDummiesKey + ": reset dummies  |  " + toggleHudKey + ": hide HUD" : toggleHudKey + ": hide HUD");
        lines.AddRange(extraHelp);
        string title = helpTitle;
        float inner = width - Pad * 2;
        float h = Pad * 2 + TextHeight(headerLabel, title, inner);
        foreach (var line in lines)
            h += TextHeight(smallLabel, line, inner);

        GUI.Box(new Rect(x, top, width, h), GUIContent.none);
        float y = Text(x + Pad, top + Pad, inner, title, headerLabel);
        foreach (var line in lines)
            y = Text(x + Pad, y, inner, line, smallLabel);
    }

    // Grows upward from `bottom`; returns the panel's top edge
    float DrawEnvelopePanel(float x, float bottom, float width) {
        PatchStats stats = weapon.Stats;
        EnvelopeRunner runner = weapon.Runner;

        string title = stats.Shape.displayName.ToUpper() + "   " + runner.Stage + "   level " + runner.Level.ToString("0.00");
        string hits = stats.Envelope.burstDamage > 0f ? "burst at the peak"
                    : stats.Envelope.streamDamagePerSecond > 0f ? "stream while it sounds"
                    : "shot when you let go";
        string footer = "Hits: " + hits + "     est. DPS " + estimatedDps.ToString("0");

        float inner = width - Pad * 2;
        float h = Pad + TextHeight(headerLabel, title, inner) + TextHeight(smallLabel, stats.Shape.description, inner)
                + GraphLabelRoom + GraphHeight + Pad + TextHeight(smallLabel, footer, inner) + Pad;
        Rect area = new Rect(x, bottom - h, width, h);
        GUI.Box(area, GUIContent.none);

        float y = Text(x + Pad, area.y + Pad, inner, title, headerLabel);
        y = Text(x + Pad, y, inner, stats.Shape.description, smallLabel);
        y += GraphLabelRoom;
        DrawEnvelopeGraph(new Rect(x + 14, y, width - 28, GraphHeight), stats.Envelope, runner);
        Text(x + Pad, y + GraphHeight + Pad, inner, footer, smallLabel);
        return area.y;
    }
    void DrawEnvelopeGraph(Rect graph, EnvelopeParams env, EnvelopeRunner runner) {
        float a = env.attack;
        float d = env.sustain < 1f ? env.decay : 0f;
        float hold = env.IsOneShot ? 0f : Mathf.Max(0.3f, 0.35f * (a + d + env.release));
        float r = env.IsOneShot ? 0f : env.release;
        float total = Mathf.Max(0.001f, a + d + hold + r);

        Vector2 Point(float time, float level) =>
            new Vector2(graph.x + graph.width * time / total, graph.yMax - graph.height * level);

        DrawLine(new Vector2(graph.x, graph.yMax), new Vector2(graph.xMax, graph.yMax), DimColor, 1f);

        EnvelopeStage stage = runner.Stage;
        DrawSegment(Point(0, 0), Point(a, 1), stage == EnvelopeStage.Attack, "A");
        if (d > 0f)
            DrawSegment(Point(a, 1), Point(a + d, env.sustain), stage == EnvelopeStage.Decay, "D");
        if (!env.IsOneShot) {
            DrawSegment(Point(a + d, env.sustain), Point(a + d + hold, env.sustain), stage == EnvelopeStage.Sustain, "S");
            DrawSegment(Point(a + d + hold, env.sustain), Point(total, 0), stage == EnvelopeStage.Release, "R");
        }

        if (stage == EnvelopeStage.Idle)
            return;

        float x;
        switch (stage) {
            case EnvelopeStage.Attack:  x = Mathf.Min(runner.StageTime, a); break;
            case EnvelopeStage.Decay:   x = a + Mathf.Min(runner.StageTime, d); break;
            case EnvelopeStage.Sustain: x = a + d + Mathf.Min(runner.StageTime, hold); break;
            default:                    x = a + d + hold + Mathf.Min(runner.StageTime, r); break;
        }
        Vector2 head = Point(x, runner.Level);
        Color previous = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(head.x - 5, head.y - 5, 10, 10), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    void DrawSegment(Vector2 from, Vector2 to, bool active, string label) {
        Color color = active ? Color.white : new Color(0.6f, 0.8f, 1f, 0.7f);
        DrawLine(from, to, color, active ? 3f : 2f);
        Vector2 mid = (from + to) * 0.5f;
        GUI.Label(new Rect(mid.x - 6, mid.y - 20, 20, 18), label, smallLabel);
    }

    void DrawTonePanel(float x, float bottom, float width) {
        PatchStats stats = weapon.Stats;
        ToneStats tone = stats.Tone;
        string[] lines = {
            "Harshness " + tone.harshness.ToString("0.00") +
            "   (brightness " + tone.brightness.ToString("0.00") + ", roughness " + tone.roughness.ToString("0.00") + ")",
            "Damage x" + tone.damageMultiplier.ToString("0.00") +
            "   Range " + stats.Range.ToString("0.0") + "m" +
            "   Crit " + (tone.critChance * 100f).ToString("0") + "%" +
            "   Pierce +" + tone.pierce,
            "Chain: " + ChainText(stats.Patch) + (weapon.ModActive ? "   [MOD: " + stats.Patch.modSlot + "]" : ""),
        };

        const float titleHeight = 22f, barHeight = 12f;
        float inner = width - Pad * 2;
        float h = Pad + titleHeight + barHeight + Pad + Pad;
        foreach (var line in lines)
            h += TextHeight(smallLabel, line, inner);
        Rect area = new Rect(x, bottom - h, width, h);
        GUI.Box(area, GUIContent.none);

        GUI.Label(new Rect(area.x + Pad, area.y + 4, 60, 20), "PURE", headerLabel);
        GUI.Label(new Rect(area.xMax - 60, area.y + 4, 52, 20), "HARSH", headerLabel);

        Rect bar = new Rect(area.x + 12, area.y + Pad + titleHeight, area.width - 24, barHeight);
        const int steps = 24;
        Color previous = GUI.color;
        for (int i = 0; i < steps; i++) {
            GUI.color = Color.Lerp(PureColor, HarshColor, i / (float)(steps - 1));
            GUI.DrawTexture(new Rect(bar.x + bar.width * i / steps, bar.y, bar.width / steps + 1, bar.height), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
        float markerX = bar.x + bar.width * tone.harshness;
        GUI.DrawTexture(new Rect(markerX - 2, bar.y - 5, 4, bar.height + 10), Texture2D.whiteTexture);
        GUI.color = previous;

        float y = bar.yMax + Pad;
        foreach (var line in lines)
            y = Text(x + Pad, y, inner, line, smallLabel);
    }

    static string ChainText(SynthPatch patch) {
        string text = "Osc";
        foreach (var module in patch.chain) {
            if (module != SignalModule.None)
                text += " > " + module;
        }
        return text + " > Out";
    }

    // ---------------------------------------------------------------- patch bay

    void DrawPatchBay(int id) {
        EnvelopeShapeDef shape = weapon.Tuning.GetShape(editing.shape);
        scroll = GUILayout.BeginScrollView(scroll);
        GUI.changed = false;

        Section("Shape");
        editing.shape = (EnvelopeShapeKind)GUILayout.SelectionGrid((int)editing.shape, ShapeNames, ShapeNames.Length);
        GUILayout.Label(shape.description, smallLabel);

        Section("Oscillator 1");
        editing.waveform = (Waveform)GUILayout.SelectionGrid((int)editing.waveform, WaveNames, WaveNames.Length);

        Section("Oscillator 2");
        editing.layerHasOwnWaveform = GUILayout.Toggle(editing.layerHasOwnWaveform, " Own waveform (meta unlock; otherwise doubles osc 1)");
        if (editing.layerHasOwnWaveform)
            editing.layerWaveform = (Waveform)GUILayout.SelectionGrid((int)editing.layerWaveform, WaveNames, WaveNames.Length);

        Section("Detune");
        editing.detune = (DetuneNotch)GUILayout.SelectionGrid((int)editing.detune, DetuneNames, DetuneNames.Length);

        Section("Envelope notches");
        EnvelopeParams resolved = PatchStats.ResolveEnvelope(shape, editing, weapon.Tuning);
        foreach (var stage in Stages) {
            GUILayout.BeginHorizontal();
            bool upgradeable = (shape.upgradeable & stage) != 0;
            GUILayout.Label(stage + "  " + StageValueText(stage, resolved), GUILayout.Width(150));
            if (upgradeable) {
                editing.SetNotch(stage, GUILayout.SelectionGrid(editing.GetNotch(stage), NotchNames, NotchNames.Length));
            }
            else {
                GUILayout.Label("not upgradeable on " + shape.displayName, smallLabel);
            }
            GUILayout.EndHorizontal();
        }

        Section("Signal chain (order matters)");
        for (int slot = 0; slot < editing.chain.Length; slot++) {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Slot " + (slot + 1), GUILayout.Width(50));
            editing.chain[slot] = (SignalModule)GUILayout.SelectionGrid((int)editing.chain[slot], ModuleNames, ModuleNames.Length);
            GUILayout.EndHorizontal();
        }
        GUILayout.Label("Delay: multiple hits. Distortion: harsher, boosts quiet hits", smallLabel);

        Section("Special (hold RMB)");
        bool unlocked = GUILayout.Toggle(weapon.ModSlotUnlocked, " Mod slot");
        if (unlocked != weapon.ModSlotUnlocked)
            weapon.ModSlotUnlocked = unlocked;
        GUI.enabled = unlocked;
        editing.modSlot = (ModTarget)GUILayout.SelectionGrid((int)editing.modSlot, ModNames, ModNames.Length);
        GUI.enabled = true;
        GUILayout.Label("Vibrato: notes played while held travel on a sine path.", smallLabel);

        Section("Sound (no impact on dmg)");
        GUILayout.Label("Pitch " + editing.pitchHz.ToString("0") + " Hz", smallLabel);
        editing.pitchHz = GUILayout.HorizontalSlider(editing.pitchHz, 80f, 800f);
        GUILayout.Label("Pulse width " + editing.pulseWidth.ToString("0"), smallLabel);
        editing.pulseWidth = GUILayout.HorizontalSlider(editing.pulseWidth, 0f, 100f);

        if (GUI.changed)
            weapon.ApplyPatch(editing);

        GUILayout.Space(10);
        PatchStats stats = weapon.Stats;
        GUILayout.Label("Harshness " + stats.Tone.harshness.ToString("0.00") +
                        "  |  dmg x" + stats.Tone.damageMultiplier.ToString("0.00") +
                        "  |  range " + stats.Range.ToString("0.0") + "m" +
                        "  |  est. DPS " + estimatedDps.ToString("0"), headerLabel);
        GUILayout.EndScrollView();

        if (GUILayout.Button("Close (" + patchBayKey + ")"))
            SetPatchBayOpen(false);
    }

    static string StageValueText(StageMask stage, EnvelopeParams env) {
        switch (stage) {
            case StageMask.Attack:  return env.attack.ToString("0.00") + "s";
            case StageMask.Decay:   return env.decay.ToString("0.00") + "s";
            case StageMask.Sustain: return env.sustain.ToString("0.00");
            default:                return env.release.ToString("0.00") + "s";
        }
    }

    void Section(string title) {
        GUILayout.Space(6);
        GUILayout.Label(title, headerLabel);
    }

    // ---------------------------------------------------------------- helpers

    void EnsureStyles() {
        if (smallLabel != null)
            return;
        smallLabel = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        headerLabel = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true };
        centeredLabel = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 12 };
    }

    static float TextHeight(GUIStyle style, string text, float width) {
        TempContent.text = text;
        return style.CalcHeight(TempContent, width);
    }

    // Draws a wrapped label at its natural height; returns the y below it
    static float Text(float x, float y, float width, string text, GUIStyle style) {
        float h = TextHeight(style, text, width);
        GUI.Label(new Rect(x, y, width, h), text, style);
        return y + h;
    }

    static void DrawLine(Vector2 from, Vector2 to, Color color, float thickness) {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.01f)
            return;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        Matrix4x4 matrix = GUI.matrix;
        Color previous = GUI.color;
        GUI.color = color;
        // Rotate about the line's start in the (already scaled) GUI space
        Vector3 pivot = from;
        GUI.matrix = matrix * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, angle), Vector3.one)
                            * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        GUI.DrawTexture(new Rect(from.x, from.y - thickness * 0.5f, length, thickness), Texture2D.whiteTexture);
        GUI.matrix = matrix;
        GUI.color = previous;
    }
}
