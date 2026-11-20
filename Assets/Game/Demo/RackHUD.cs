using System;
using UnityEngine;

// Always-on rack strip along the bottom of the screen, laid out like an Ableton track's
// device chain: [LFO…] > SYNTH > FX > FX > FX. Collapsed it shows the chain at a glance;
// expanded (Tab) every device shows its knobs and the inventory opens above it.
//  - drag a knob up/down (or scroll on it); the bright arc is the window this copy exposes,
//    the needle is the set value and the dot is where an LFO has moved it this frame
//  - drag a module by its header into a gap to reorder it, onto the inventory to stash it;
//    drag from the inventory into a gap to equip, or onto a module to swap.
//    Right-click stashes / equips; shift+right-click on the inventory discards
//  - an LFO's target button cycles which knob of the next device it moves
//  - F1 opens the dev panel: spawn modules, levels +/-, full knob ranges, pause while open,
//    and the Signal Stages rules switch
//  - under the stage rules headers are coloured by role (Note / Hit / Split / Spawn / Modifier /
//    Routing) and a readout above the inventory shows the rack as stages, its gain and voices
public class RackHUD : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode expandKey = KeyCode.Tab;
    [SerializeField] KeyCode devKey = KeyCode.F1;
    [SerializeField] bool expanded = true;
    [SerializeField] bool devPanel;
    [SerializeField] bool pauseWhileExpanded;

    const float RefWidth = 1600f, RefHeight = 900f;
    const float Margin = 12f, Pad = 8f;
    const float PanelHeight = 206f, HeaderHeight = 22f, GapWidth = 16f;
    const float CollapsedHeight = 34f;
    const float KnobCell = 60f, KnobRadius = 17f, KnobBlock = 72f;
    const float SynthWidth = 500f, PlaceholderWidth = 110f;
    const float InventorySlotWidth = 116f, InventorySlotHeight = 38f;
    const float DevWidth = 320f, DevHeight = 600f;
    // The demo HUD's "Show HUD" toggle lives in the bottom-right corner
    const float ReservedRight = 170f;

    static readonly Color PanelColor = new Color(0.12f, 0.12f, 0.15f, 0.94f);
    static readonly Color SynthHeader = new Color(0.15f, 0.55f, 0.55f);
    static readonly Color LfoHeader = new Color(0.45f, 0.3f, 0.65f);
    static readonly Color EffectHeader = new Color(0.32f, 0.32f, 0.38f);
    static readonly Color KnobTrack = new Color(1f, 1f, 1f, 0.12f);
    static readonly Color KnobWindow = new Color(1f, 0.75f, 0.3f);
    static readonly Color LfoColor = new Color(0.8f, 0.55f, 1f);
    static readonly Color DropOk = new Color(0.4f, 1f, 0.6f, 0.9f);
    static readonly Color DropBad = new Color(1f, 0.35f, 0.35f, 0.7f);
    static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);
    static readonly Color ClipColor = new Color(1f, 0.45f, 0.4f);
    // Signal Stages role colours (lookbook palette: leaf, peach, sky, blossom, brass, twilight)
    static readonly Color NoteRole = new Color(0.35f, 0.5f, 0.3f);
    static readonly Color HitRole = new Color(0.6f, 0.4f, 0.32f);
    static readonly Color SplitRole = new Color(0.36f, 0.42f, 0.6f);
    static readonly Color SpawnRole = new Color(0.6f, 0.36f, 0.48f);
    static readonly Color ModifierRole = new Color(0.45f, 0.3f, 0.65f);
    static readonly Color RoutingRole = new Color(0.4f, 0.36f, 0.42f);
    const float StageLineHeight = 17f;
    const int MaxDevices = 8;
    static readonly string[] ShapeNames = Enum.GetNames(typeof(EnvelopeShapeKind));
    static readonly string[] WaveShort = { "Sin", "Tri", "Sqr", "Saw" };

    enum Drag { None, RackModule, InventoryModule, Knob }

    Drag drag;
    int dragFrom;            // rack device or inventory slot
    int knobDevice, knobIndex;
    float knobStartValue, knobStartY;
    Vector2 mouse;

    // Hit areas from the last repaint, GUI space
    Rect[] gapRects = new Rect[MaxDevices + 2];
    Rect[] deviceRects = new Rect[MaxDevices + 1];
    Rect[] inventoryRects = new Rect[0];
    Rect placeholderRect;
    Rect blockRect, devRect;
    float guiScale = 1f;
    bool clickBlocked;

    Rarity spawnRarity;
    bool spawnRandom = true;
    readonly System.Random rng = new System.Random();
    string message;
    float messageUntil;
    float estimatedDps;
    float dpsTimer;
    PatchStats dpsFor;
    bool pausedByUs;
    float timeScaleBeforePause = 1f;

    GUIStyle small, smallCenter, header, tiny, button, toggle, chip;

    public bool Expanded {
        get => expanded;
        set => expanded = value;
    }

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
    }

    void OnDisable() {
        if (playerInput != null)
            playerInput.SetBlocked(this, false);
        SetPaused(false);
    }

    void Update() {
        if (weapon == null)
            return;
        if (Input.GetKeyDown(expandKey))
            expanded = !expanded;
        if (Input.GetKeyDown(devKey))
            devPanel = !devPanel;
        SetPaused(pauseWhileExpanded && expanded);

        // Clicks on the rack shouldn't also play a note. Decide while the buttons are up and
        // keep that for the whole press, so a note started elsewhere isn't cut off.
        if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) {
            Vector2 m = Input.mousePosition;
            m = new Vector2(m.x, Screen.height - m.y) / guiScale;
            clickBlocked = blockRect.Contains(m) || (devPanel && devRect.Contains(m));
        }
        if (playerInput != null)
            playerInput.SetBlocked(this, clickBlocked || drag != Drag.None);

        // Estimated DPS is a 10 s simulation: refresh it a few times a second at most
        dpsTimer -= Time.unscaledDeltaTime;
        if (weapon.Stats != dpsFor && dpsTimer <= 0f) {
            dpsFor = weapon.Stats;
            estimatedDps = DpsEstimator.Estimate(weapon.Stats, weapon.Tuning);
            dpsTimer = 0.25f;
        }
    }

    void SetPaused(bool paused) {
        if (paused == pausedByUs)
            return;
        pausedByUs = paused;
        if (paused) {
            timeScaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;
        }
        else {
            Time.timeScale = timeScaleBeforePause;
        }
    }

    // ---------------------------------------------------------------- layout

    void OnGUI() {
        if (weapon == null || weapon.Layout == null)
            return;
        EnsureStyles();

        float scale = Mathf.Clamp(Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight), 0.7f, 3f);
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        // Shrink the strip further if the chain is wider than the screen
        float stripWidth = StripWidth();
        float available = width - Margin * 2 - ReservedRight;
        float fit = expanded ? Mathf.Min(1f, available / Mathf.Max(stripWidth, 1f)) : 1f;
        guiScale = scale * fit;
        GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));
        width /= fit;
        height /= fit;

        Event e = Event.current;
        mouse = e.mousePosition;

        if (expanded)
            DrawExpanded(height);
        else
            DrawCollapsed(height);

        if (Time.unscaledTime < messageUntil)
            GUI.Label(new Rect(Margin, blockRect.y - 24, 600, 20), message, header);

        if (devPanel) {
            devRect = new Rect(width - DevWidth - Margin, 60, DevWidth, DevHeight);
            DrawDevPanel(devRect);
        }

        HandleDragEvents(e);
        DrawDragGhost();
    }

    float StripWidth() {
        RackLayout layout = weapon.Layout;
        float w = GapWidth * (layout.devices.Count + 1);
        foreach (var slot in layout.devices)
            w += DeviceWidth(slot);
        if (!weapon.Patch.rack.IsFull)
            w += PlaceholderWidth;
        return w;
    }

    static float DeviceWidth(DeviceSlot slot) {
        if (slot.isSynth)
            return SynthWidth;
        return Mathf.Max(150f, Pad * 2 + slot.defs.Length * KnobCell);
    }

    void DrawExpanded(float height) {
        RackLayout layout = weapon.Layout;
        float top = height - Margin - PanelHeight;
        float x = Margin;

        for (int d = 0; d < layout.devices.Count; d++) {
            gapRects[d] = new Rect(x, top, GapWidth, PanelHeight);
            DrawGap(d, gapRects[d]);
            x += GapWidth;

            DeviceSlot slot = layout.devices[d];
            Rect rect = new Rect(x, top, DeviceWidth(slot), PanelHeight);
            deviceRects[d] = rect;
            DrawDevice(slot, rect);
            x += rect.width;
        }
        int lastGap = layout.devices.Count;
        gapRects[lastGap] = new Rect(x, top, GapWidth, PanelHeight);
        DrawGap(lastGap, gapRects[lastGap]);
        x += GapWidth;

        placeholderRect = Rect.zero;
        if (!weapon.Patch.rack.IsFull) {
            placeholderRect = new Rect(x, top, PlaceholderWidth, PanelHeight);
            bool hot = IsModuleDrag && placeholderRect.Contains(mouse);
            HudDraw.Fill(placeholderRect, new Color(1f, 1f, 1f, hot ? 0.1f : 0.04f));
            HudDraw.Outline(placeholderRect, hot ? DropOk : Dim);
            GUI.Label(placeholderRect, "+\nempty slot\n(" + (weapon.Patch.rack.Capacity - weapon.Patch.rack.modules.Count) + " free)", smallCenter);
            x += PlaceholderWidth;
        }

        float inventoryTop = top - Pad - InventorySlotHeight;
        float inventoryRight = DrawInventory(Margin, inventoryTop);
        float blockTop = inventoryTop - 4;
        if (weapon.SignalStages)
            blockTop = DrawStages(Margin, inventoryTop - 6, Mathf.Max(x, inventoryRight) - Margin);
        blockRect = new Rect(Margin, blockTop, Mathf.Max(x, inventoryRight) - Margin, height - blockTop);
    }

    void DrawCollapsed(float height) {
        RackLayout layout = weapon.Layout;
        float top = height - Margin - CollapsedHeight;
        float x = Margin;
        for (int d = 0; d < layout.devices.Count; d++) {
            DeviceSlot slot = layout.devices[d];
            string text = slot.isSynth
                ? "SYNTH " + weapon.Stats.Shape.displayName + " · " + weapon.Patch.waveform
                : slot.name + " " + RarityInfo.Short(slot.rarity) + slot.level;
            float w = HudDraw.TextWidth(chip, text) + 20f;
            Rect rect = new Rect(x, top, w, CollapsedHeight);
            HudDraw.Fill(rect, HeaderColor(slot));
            if (!slot.isSynth)
                HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 3), RarityInfo.DisplayColor(slot.rarity));
            else
                HudDraw.Fill(new Rect(rect.x, rect.yMax - 4, rect.width * weapon.Runner.Level, 4), Color.white);
            GUI.Label(rect, text, chip);
            x += w;
            if (d < layout.devices.Count - 1) {
                GUI.Label(new Rect(x, top, 18, CollapsedHeight), "›", chip);
                x += 18;
            }
        }
        string hint = "   [" + expandKey + "] open rack   ·   bag " + weapon.Inventory.Count + "/" + weapon.Inventory.Capacity
                    + (weapon.SignalStages ? "   ·   stages: " + StageSummary() : "   ·   est. DPS " + estimatedDps.ToString("0"));
        GUI.Label(new Rect(x + 8, top, 520, CollapsedHeight), hint, small);
        blockRect = new Rect(Margin, top, x - Margin, CollapsedHeight);
        for (int i = 0; i < gapRects.Length; i++)
            gapRects[i] = Rect.zero;
        for (int i = 0; i < deviceRects.Length; i++)
            deviceRects[i] = Rect.zero;
        inventoryRects = new Rect[0];
        placeholderRect = Rect.zero;
    }

    Color HeaderColor(DeviceSlot slot) {
        if (slot.isSynth)
            return SynthHeader;
        return ModuleColor(slot.Kind);
    }

    Color ModuleColor(ModuleKind kind) {
        if (!weapon.SignalStages)
            return kind == ModuleKind.Lfo ? LfoHeader : EffectHeader;
        switch (StageRoles.Of(kind)) {
            case ModuleRole.Note:     return NoteRole;
            case ModuleRole.Hit:      return HitRole;
            case ModuleRole.Split:    return SplitRole;
            case ModuleRole.Spawn:    return SpawnRole;
            case ModuleRole.Modifier: return ModifierRole;
            default:                  return RoutingRole;
        }
    }

    // ---------------------------------------------------------------- signal stages

    // The rack read as stages, bottom-up above the inventory; returns the top edge used
    float DrawStages(float x, float bottom, float width) {
        RackLayout layout = weapon.Layout;
        var lines = StageProgram.Describe(layout, weapon.Tuning);
        var mods = StageProgram.DescribeModifiers(layout);
        int rows = lines.Count + (mods.Count > 0 ? 1 : 0) + 1;
        float top = bottom - rows * StageLineHeight - 6;
        HudDraw.Fill(new Rect(x, top - 2, Mathf.Min(width, 980f), bottom - top + 4), new Color(0f, 0f, 0f, 0.45f));

        float y = top;
        float gain = StageProgram.GainDb(layout, weapon.Tuning);
        bool clip = gain > 0.001f;
        SignalStageRunner runner = weapon.Stages;
        string budget = "SIGNAL STAGES   gain " + (gain > 0 ? "+" : "") + gain.ToString("0") + " dB" + (clip ? "  CLIPPING (harder hits, shorter life)" : "")
                      + "   ·   voices " + (runner != null ? runner.Voices : 0) + "/" + weapon.Tuning.stageVoices
                      + (runner != null && runner.Stolen > 0 ? "  (" + runner.Stolen + " stolen)" : "")
                      + "   ·   depth ≤ " + weapon.Tuning.stageMaxDepth;
        GUI.Label(new Rect(x + 6, y, 900, StageLineHeight), budget, clip ? ClipLabel : small);
        if (runner != null && Time.time - runner.LastBeatTime < 0.1f)
            HudDraw.Fill(new Rect(x + Mathf.Min(width, 980f) - 16, y + 4, 9, 9), KnobWindow);
        y += StageLineHeight;

        foreach (var line in lines) {
            Color tint = SignalStageRunner.DepthTint[Mathf.Min(line.depth, SignalStageRunner.DepthTint.Length - 1)];
            HudDraw.Fill(new Rect(x + 6, y + 4, 9, 9), tint);
            string text = "Stage " + line.depth + " · " + line.kind + ":  " + line.modules + (line.trigger.Length > 0 ? "   ·   " + line.trigger : "");
            GUI.Label(new Rect(x + 20, y, 940, StageLineHeight), text, small);
            y += StageLineHeight;
        }
        if (mods.Count > 0)
            GUI.Label(new Rect(x + 20, y, 940, StageLineHeight), string.Join("   ·   ", mods), tiny);
        return top - 4;
    }

    string StageSummary() {
        var lines = StageProgram.Describe(weapon.Layout, weapon.Tuning);
        float gain = StageProgram.GainDb(weapon.Layout, weapon.Tuning);
        return lines.Count + (gain > 0.001f ? " · CLIP" : "") + " · voices " + (weapon.Stages != null ? weapon.Stages.Voices : 0) + "/" + weapon.Tuning.stageVoices;
    }

    GUIStyle clipLabel;
    GUIStyle ClipLabel {
        get {
            if (clipLabel == null) {
                clipLabel = new GUIStyle(small);
                clipLabel.normal.textColor = ClipColor;
            }
            return clipLabel;
        }
    }

    // ---------------------------------------------------------------- devices

    void DrawGap(int gap, Rect rect) {
        bool hot = IsModuleDrag && rect.Contains(mouse);
        if (hot) {
            HudDraw.Fill(new Rect(rect.center.x - 2, rect.y, 4, rect.height), DropAllowed(gap) ? DropOk : DropBad);
        }
        else if (gap > 0 && gap < weapon.Layout.devices.Count) {
            GUI.Label(new Rect(rect.x, rect.center.y - 10, rect.width, 20), "›", smallCenter);
        }
    }

    void DrawDevice(DeviceSlot slot, Rect rect) {
        HudDraw.Fill(rect, PanelColor);
        Rect head = new Rect(rect.x, rect.y, rect.width, HeaderHeight);
        HudDraw.Fill(head, HeaderColor(slot));
        if (!slot.isSynth)
            HudDraw.Fill(new Rect(head.x, head.y, head.width, 3), RarityInfo.DisplayColor(slot.rarity));

        string title = slot.isSynth ? "SYNTH" : slot.name.ToUpper() + "  " + slot.rarity;
        if (!slot.isSynth && weapon.SignalStages)
            title = slot.name.ToUpper() + "  " + StageRoles.Name(StageRoles.Of(slot.Kind)) + " · " + RarityInfo.Short(slot.rarity);
        title += "   L" + slot.level + "/" + slot.maxLevel;
        GUI.Label(new Rect(head.x + 6, head.y + 2, head.width - 50, head.height), title, header);

        if (devPanel) {
            if (GUI.Button(new Rect(head.xMax - 42, head.y + 3, 18, 16), "-", button))
                ChangeLevel(slot, -1);
            if (GUI.Button(new Rect(head.xMax - 22, head.y + 3, 18, 16), "+", button))
                ChangeLevel(slot, +1);
        }

        Event e = Event.current;
        if (!slot.isSynth && e.type == EventType.MouseDown && head.Contains(e.mousePosition)) {
            if (e.button == 0) {
                drag = Drag.RackModule;
                dragFrom = slot.device;
            }
            else if (e.button == 1) {
                if (RackEditing.Stash(weapon.Patch.rack, slot.device, weapon.Inventory))
                    weapon.RackChanged();
                else
                    Flash("Inventory is full");
            }
            e.Use();
        }

        Rect body = new Rect(rect.x + Pad, head.yMax + 4, rect.width - Pad * 2, rect.height - HeaderHeight - 8);
        if (slot.isSynth)
            DrawSynthBody(slot, body);
        else
            DrawModuleBody(slot, body);
    }

    void DrawModuleBody(DeviceSlot slot, Rect body) {
        for (int i = 0; i < slot.defs.Length; i++)
            DrawKnob(slot, i, new Rect(body.x + i * KnobCell, body.y, KnobCell, KnobBlock));

        float y = body.y + (slot.defs.Length > 0 ? KnobBlock + 4 : 0f);
        if (slot.IsLfo || slot.Kind == ModuleKind.Envelope) {
            DeviceSlot target = weapon.Layout.ModTarget(slot);
            int knob = RackModulator.TargetKnob(slot, target);
            string wrap = target != null && target.device < slot.device ? " (wraps)" : "";
            string text = knob < 0 ? "→ nothing (put a device after it)" : "→ " + target.name + wrap + ": " + target.defs[knob].label;
            if (GUI.Button(new Rect(body.x, y, body.width, 20), text, button) && knob >= 0) {
                int next = (knob + 1) % target.defs.Length;
                slot.module.lfoTarget = target.defs[next].id;
                weapon.KnobsChanged();
            }
            y += 24;
        }
        else if (slot.Kind == ModuleKind.Gate || slot.Kind == ModuleKind.Clock) {
            DeviceSlot target = weapon.Layout.ModTarget(slot);
            bool spawn = target != null && StageRoles.Of(target.Kind) == ModuleRole.Spawn;
            string text = target == null ? "→ nothing" : spawn ? "→ " + target.name + (slot.Kind == ModuleKind.Gate ? " fires on end" : " fires on beat") : "→ " + target.name + ": no effect";
            GUI.Label(new Rect(body.x, y, body.width, 20), text, spawn ? small : DimLabel);
            y += 22;
        }
        HudDraw.Text(body.x, y, body.width, slot.def.description, tiny);
    }

    void DrawSynthBody(DeviceSlot slot, Rect body) {
        SynthPatch patch = weapon.Patch;
        float x = body.x, y = body.y;

        // Row 1: shape and oscillator 1
        GUI.Label(new Rect(x, y, 44, 18), "Shape", small);
        for (int i = 0; i < ShapeNames.Length; i++) {
            if (Choice(new Rect(x + 44 + i * 50, y, 48, 18), (int)patch.shape == i, ShapeNames[i])) {
                patch.shape = (EnvelopeShapeKind)i;
                weapon.RackChanged();
            }
        }
        float ox = x + 44 + ShapeNames.Length * 50 + 14;
        GUI.Label(new Rect(ox, y, 40, 18), "Osc 1", small);
        for (int i = 0; i < WaveShort.Length; i++) {
            if (Choice(new Rect(ox + 40 + i * 36, y, 34, 18), (int)patch.waveform == i, WaveShort[i])) {
                patch.waveform = (Waveform)i;
                weapon.RackChanged();
            }
        }
        y += 24;

        // Row 2: envelope graph, oscillator 2 and the tone readout
        Rect graph = new Rect(x + 4, y + 4, 150, 54);
        HudDraw.Fill(new Rect(x, y, 158, 62), new Color(0f, 0f, 0f, 0.3f));
        DrawEnvelopeGraph(graph, weapon.Stats.Envelope, weapon.Runner);

        float rx = x + 168;
        GUI.Label(new Rect(rx, y, 40, 18), "Osc 2", small);
        if (Check(new Rect(rx + 40, y, 44, 18), patch.layerHasOwnWaveform, "Own")) {
            patch.layerHasOwnWaveform = !patch.layerHasOwnWaveform;
            weapon.RackChanged();
        }
        if (patch.layerHasOwnWaveform) {
            for (int i = 0; i < WaveShort.Length; i++) {
                if (Choice(new Rect(rx + 88 + i * 36, y, 34, 18), (int)patch.layerWaveform == i, WaveShort[i])) {
                    patch.layerWaveform = (Waveform)i;
                    weapon.RackChanged();
                }
            }
        }
        else {
            GUI.Label(new Rect(rx + 88, y, 160, 18), "(doubles osc 1)", tiny);
        }

        PatchStats stats = weapon.Stats;
        ToneStats tone = stats.Tone;
        DrawHarshBar(new Rect(rx, y + 24, body.xMax - rx, 6), tone.harshness);
        string line1 = "harsh " + tone.harshness.ToString("0.00") + "   dmg ×" + tone.damageMultiplier.ToString("0.00")
                     + "   range " + stats.Range.ToString("0.0") + " m";
        string line2 = "crit " + (tone.critChance * 100f).ToString("0") + "%   pierce +" + tone.pierce
                     + "   est. DPS " + estimatedDps.ToString("0") + (weapon.ModActive ? "   [VIBRATO]" : "");
        GUI.Label(new Rect(rx, y + 32, body.xMax - rx, 16), line1, tiny);
        GUI.Label(new Rect(rx, y + 46, body.xMax - rx, 16), line2, tiny);
        y += 68;

        // Row 3: knobs
        for (int i = 0; i < slot.defs.Length; i++)
            DrawKnob(slot, i, new Rect(x + i * KnobCell, y, KnobCell, KnobBlock));
    }

    void DrawKnob(DeviceSlot slot, int i, Rect cell) {
        KnobDef def = slot.defs[i];
        Vector2 range = slot.Range(i);
        float value = slot.Base(i);
        float live = slot.live[i];
        Vector2 center = new Vector2(cell.center.x, cell.y + KnobRadius + 4);

        HudDraw.KnobArc(center, KnobRadius, 0f, 1f, KnobTrack, 3f);
        if (range.y > range.x)
            HudDraw.KnobArc(center, KnobRadius, def.Fraction(range.x), def.Fraction(range.y), KnobWindow, 3f);
        else
            HudDraw.Fill(new Rect(HudDraw.KnobPoint(center, KnobRadius, def.Fraction(range.x)) - Vector2.one * 2f, Vector2.one * 4f), KnobWindow);
        HudDraw.Line(center, HudDraw.KnobPoint(center, KnobRadius - 3f, def.Fraction(value)), Color.white, 2f);

        bool modulated = IsLfoTarget(slot, i);
        if (modulated) {
            Vector2 dot = HudDraw.KnobPoint(center, KnobRadius + 5f, def.Fraction(live));
            HudDraw.Fill(new Rect(dot.x - 3, dot.y - 3, 6, 6), LfoColor);
        }

        GUI.Label(new Rect(cell.x, center.y + KnobRadius - 2, cell.width, 16), def.label, smallCenter);
        GUI.Label(new Rect(cell.x, center.y + KnobRadius + 12, cell.width, 16), def.Display(modulated ? live : value), modulated ? LfoLabel : smallCenter);

        Event e = Event.current;
        Rect hit = new Rect(center.x - KnobRadius - 4, center.y - KnobRadius - 4, KnobRadius * 2 + 8, KnobRadius * 2 + 8);
        if (!hit.Contains(e.mousePosition) || drag != Drag.None)
            return;
        if (e.type == EventType.MouseDown && e.button == 0) {
            drag = Drag.Knob;
            knobDevice = slot.device;
            knobIndex = i;
            knobStartValue = value;
            knobStartY = e.mousePosition.y;
            e.Use();
        }
        else if (e.type == EventType.ScrollWheel) {
            float stepSize = def.Stepped ? def.step : def.Span / 50f;
            slot.Set(i, value - Mathf.Sign(e.delta.y) * stepSize);
            weapon.KnobsChanged();
            e.Use();
        }
    }

    GUIStyle lfoLabel;
    GUIStyle LfoLabel {
        get {
            if (lfoLabel == null) {
                lfoLabel = new GUIStyle(smallCenter);
                lfoLabel.normal.textColor = LfoColor;
            }
            return lfoLabel;
        }
    }

    bool IsLfoTarget(DeviceSlot slot, int knob) {
        DeviceSlot modifier = weapon.Layout.ModifierOf(slot);
        return modifier != null && (modifier.IsLfo || modifier.Kind == ModuleKind.Envelope) && RackModulator.TargetKnob(modifier, slot) == knob;
    }

    GUIStyle dimLabel;
    GUIStyle DimLabel {
        get {
            if (dimLabel == null) {
                dimLabel = new GUIStyle(small);
                dimLabel.normal.textColor = Dim;
            }
            return dimLabel;
        }
    }

    void DrawHarshBar(Rect bar, float harshness) {
        const int steps = 20;
        for (int i = 0; i < steps; i++) {
            Color c = Color.Lerp(new Color(0.4f, 0.85f, 1f), new Color(1f, 0.35f, 0.45f), i / (float)(steps - 1));
            HudDraw.Fill(new Rect(bar.x + bar.width * i / steps, bar.y, bar.width / steps + 1, bar.height), c);
        }
        HudDraw.Fill(new Rect(bar.x + bar.width * harshness - 2, bar.y - 3, 4, bar.height + 6), Color.white);
    }

    void DrawEnvelopeGraph(Rect graph, EnvelopeParams env, EnvelopeRunner runner) {
        float a = env.attack;
        float d = env.sustain < 1f ? env.decay : 0f;
        float hold = env.IsOneShot ? 0f : Mathf.Max(0.3f, 0.35f * (a + d + env.release));
        float r = env.IsOneShot ? 0f : env.release;
        float total = Mathf.Max(0.001f, a + d + hold + r);

        Vector2 Point(float time, float level) =>
            new Vector2(graph.x + graph.width * time / total, graph.yMax - graph.height * level);

        EnvelopeStage stage = runner.Stage;
        Segment(Point(0, 0), Point(a, 1), stage == EnvelopeStage.Attack);
        if (d > 0f)
            Segment(Point(a, 1), Point(a + d, env.sustain), stage == EnvelopeStage.Decay);
        if (!env.IsOneShot) {
            Segment(Point(a + d, env.sustain), Point(a + d + hold, env.sustain), stage == EnvelopeStage.Sustain);
            Segment(Point(a + d + hold, env.sustain), Point(total, 0), stage == EnvelopeStage.Release);
        }
        if (stage == EnvelopeStage.Idle)
            return;

        float t;
        switch (stage) {
            case EnvelopeStage.Attack:  t = Mathf.Min(runner.StageTime, a); break;
            case EnvelopeStage.Decay:   t = a + Mathf.Min(runner.StageTime, d); break;
            case EnvelopeStage.Sustain: t = a + d + Mathf.Min(runner.StageTime, hold); break;
            default:                    t = a + d + hold + Mathf.Min(runner.StageTime, r); break;
        }
        Vector2 head = Point(t, runner.Level);
        HudDraw.Fill(new Rect(head.x - 4, head.y - 4, 8, 8), Color.white);
    }

    static void Segment(Vector2 from, Vector2 to, bool active) {
        HudDraw.Line(from, to, active ? Color.white : new Color(0.6f, 0.8f, 1f, 0.7f), active ? 3f : 2f);
    }

    // ---------------------------------------------------------------- inventory

    float DrawInventory(float x, float top) {
        ModuleInventory inventory = weapon.Inventory;
        GUI.Label(new Rect(x, top, 70, InventorySlotHeight), "Inventory\n" + inventory.Count + "/" + inventory.Capacity, small);
        x += 74;
        if (inventoryRects.Length != inventory.Capacity)
            inventoryRects = new Rect[inventory.Capacity];

        Event e = Event.current;
        for (int i = 0; i < inventory.Capacity; i++) {
            Rect rect = new Rect(x, top, InventorySlotWidth, InventorySlotHeight);
            inventoryRects[i] = rect;
            ModuleInstance module = inventory.Get(i);
            bool hot = IsModuleDrag && rect.Contains(mouse);
            bool beingDragged = drag == Drag.InventoryModule && dragFrom == i;

            if (module != null && !beingDragged) {
                ModuleDef def = weapon.Tuning.GetModule(module.kind);
                HudDraw.Fill(rect, ModuleColor(module.kind));
                HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 3), RarityInfo.DisplayColor(module.rarity));
                GUI.Label(rect, def.displayName + "\n" + module.rarity + "  L" + module.level, smallCenter);
            }
            else {
                HudDraw.Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            }
            HudDraw.Outline(rect, hot ? DropOk : Dim);

            if (module != null && e.type == EventType.MouseDown && rect.Contains(e.mousePosition)) {
                if (e.button == 0) {
                    drag = Drag.InventoryModule;
                    dragFrom = i;
                }
                else if (e.button == 1 && e.shift) {
                    inventory.Take(i);
                    Flash("Discarded " + weapon.Tuning.GetModule(module.kind).displayName);
                }
                else if (e.button == 1) {
                    Rack rack = weapon.Patch.rack;
                    if (RackEditing.Equip(inventory, i, rack, rack.DeviceCount))
                        weapon.RackChanged();
                    else
                        Flash(rack.IsFull ? "Rack is full (" + rack.Capacity + " modules)" : "Can't equip there");
                }
                e.Use();
            }
            x += InventorySlotWidth + 6;
        }
        return x;
    }

    // ---------------------------------------------------------------- dragging

    bool IsModuleDrag => drag == Drag.RackModule || drag == Drag.InventoryModule;

    ModuleInstance DraggedModule {
        get {
            if (drag == Drag.RackModule)
                return weapon.Patch.rack.ModuleAt(dragFrom);
            if (drag == Drag.InventoryModule)
                return weapon.Inventory.Get(dragFrom);
            return null;
        }
    }

    bool DropAllowed(int gap) {
        Rack rack = weapon.Patch.rack;
        if (drag == Drag.RackModule)
            return rack.Clone().Move(dragFrom, gap);
        if (drag == Drag.InventoryModule)
            return rack.CanInsert(DraggedModule, gap);
        return false;
    }

    void HandleDragEvents(Event e) {
        if (drag == Drag.None)
            return;

        if (drag == Drag.Knob && e.type == EventType.MouseDrag) {
            DeviceSlot slot = KnobSlot();
            if (slot != null) {
                KnobDef def = slot.defs[knobIndex];
                float delta = (knobStartY - e.mousePosition.y) / 140f * def.Span * (e.shift ? 0.2f : 1f);
                slot.Set(knobIndex, knobStartValue + delta);
                weapon.KnobsChanged();
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) {
            if (IsModuleDrag)
                Drop(e.mousePosition);
            drag = Drag.None;
            e.Use();
        }
    }

    DeviceSlot KnobSlot() {
        RackLayout layout = weapon.Layout;
        return knobDevice < layout.devices.Count && knobIndex < layout.devices[knobDevice].defs.Length
            ? layout.devices[knobDevice] : null;
    }

    void Drop(Vector2 at) {
        Rack rack = weapon.Patch.rack;
        ModuleInventory inventory = weapon.Inventory;
        bool changed = false;
        bool handled = false;

        int gap = -1;
        for (int g = 0; g <= weapon.Layout.devices.Count && g < gapRects.Length; g++) {
            if (gapRects[g].Contains(at))
                gap = g;
        }
        if (gap < 0 && placeholderRect.Contains(at))
            gap = rack.DeviceCount;

        if (gap >= 0) {
            handled = true;
            changed = drag == Drag.RackModule ? rack.Move(dragFrom, gap) : RackEditing.Equip(inventory, dragFrom, rack, gap);
            if (!changed)
                Flash(DraggedModule != null && !DraggedModule.IsLfo && gap <= rack.synthIndex
                    ? "Only LFOs can go in front of the synth" : rack.IsFull ? "Rack is full (" + rack.Capacity + " modules)" : "Can't go there");
        }

        for (int i = 0; !handled && i < inventoryRects.Length; i++) {
            if (!inventoryRects[i].Contains(at))
                continue;
            handled = true;
            if (drag == Drag.RackModule) {
                changed = RackEditing.Stash(rack, dragFrom, inventory, i);
                if (!changed)
                    Flash("Can't swap that in there");
            }
            else {
                inventory.Swap(dragFrom, i);
            }
        }

        for (int d = 0; !handled && d < weapon.Layout.devices.Count; d++) {
            if (!deviceRects[d].Contains(at) || drag != Drag.InventoryModule)
                continue;
            handled = true;
            changed = RackEditing.SwapIn(inventory, dragFrom, rack, d);
            if (!changed)
                Flash(rack.IsSynth(d) ? "The synth always stays" : "Only LFOs can go in front of the synth");
        }

        if (changed)
            weapon.RackChanged();
    }

    void DrawDragGhost() {
        ModuleInstance module = DraggedModule;
        if (module == null)
            return;
        ModuleDef def = weapon.Tuning.GetModule(module.kind);
        Rect rect = new Rect(mouse.x - 50, mouse.y - 14, 100, 28);
        HudDraw.Fill(rect, ModuleColor(module.kind));
        HudDraw.Outline(rect, RarityInfo.DisplayColor(module.rarity), 2f);
        GUI.Label(rect, def.displayName, smallCenter);
    }

    // ---------------------------------------------------------------- dev panel

    void DrawDevPanel(Rect area) {
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Label("DEV (" + devKey + ")", header);
        bool stages = GUILayout.Toggle(weapon.SignalStages, " Signal Stages rules (5 slots)", toggle);
        if (stages != weapon.SignalStages)
            weapon.SignalStages = stages;

        GUILayout.Label("Spawn into inventory", small);
        spawnRarity = (Rarity)GUILayout.SelectionGrid((int)spawnRarity, Enum.GetNames(typeof(Rarity)), 4, button);
        spawnRandom = GUILayout.Toggle(spawnRandom, " Random knob windows (off = centred)", toggle);
        var kinds = (ModuleKind[])Enum.GetValues(typeof(ModuleKind));
        for (int i = 0; i < kinds.Length; i += 3) {
            GUILayout.BeginHorizontal();
            for (int k = i; k < Mathf.Min(i + 3, kinds.Length); k++) {
                if (GUILayout.Button(kinds[k].ToString(), button))
                    Spawn(kinds[k]);
            }
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(6);
        bool full = GUILayout.Toggle(RackLayout.DevFullRange, " Full knob ranges (ignore windows)", toggle);
        if (full != RackLayout.DevFullRange) {
            RackLayout.DevFullRange = full;
            weapon.RackChanged();
        }
        pauseWhileExpanded = GUILayout.Toggle(pauseWhileExpanded, " Pause while the rack is open", toggle);
        GUILayout.Label("Level -/+ buttons are on each device header.", tiny);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Max levels", button))
            SetAllLevels(int.MaxValue);
        if (GUILayout.Button("Reset levels", button))
            SetAllLevels(0);
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Clear inventory", button)) {
            for (int i = 0; i < weapon.Inventory.Capacity; i++)
                weapon.Inventory.Take(i);
        }

        GUILayout.Space(6);
        DrawMusicPlayer();
        GUILayout.EndArea();
    }

    // Dev music player: switch tracks and watch which melody note the next shot will play
    void DrawMusicPlayer() {
        GUILayout.Label("Music", small);
        MusicConductor music = MusicConductor.Active;
        if (music == null) {
            GUILayout.Label("No MusicConductor in the scene.", tiny);
            return;
        }

        MusicTrack[] tracks = music.Tracks;
        for (int i = 0; i < tracks.Length; i++) {
            bool on = music.Playing && music.CurrentIndex == i;
            if (Choice(GUILayoutUtility.GetRect(DevWidth - 20, 22), on, tracks[i].name))
                music.PlayTrack(i);
        }
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(music.Playing ? "Stop" : "Play", button)) {
            if (music.Playing) music.Stop();
            else music.PlayTrack(Mathf.Max(0, music.CurrentIndex));
        }
        if (GUILayout.Button("Restart", button) && music.Current != null)
            music.Play(music.Current);
        GUILayout.EndHorizontal();

        if (!music.Playing || music.Melody == null) {
            GUILayout.Label("Stopped: notes play the patch pitch.", tiny);
            return;
        }

        MelodyTrack melody = music.Melody;
        double ms = music.TimeMs;
        float beatMs = melody.bpm > 0f ? 60000f / melody.bpm : 0f;
        string position = beatMs > 0f
            ? "bar " + (1 + (int)(ms / (beatMs * 4))) + "." + (1 + (int)(ms / beatMs) % 4)
            : (ms / 1000.0).ToString("0.0") + " s";
        GUILayout.Label(position + "  /  " + (melody.lengthMs / 1000f).ToString("0.0") + " s  ·  " + melody.bpm.ToString("0.#") + " BPM  ·  clock: " + music.ClockSource, tiny);

        var sequencer = music.Sequencer;
        float lookahead = weapon.Tuning.melodyLookaheadMs;
        MelodyNote next = sequencer.Peek(ms + lookahead);
        int group = melody.GroupAt(ms + lookahead);
        if (group < 0)
            group = sequencer.Group >= 0 ? sequencer.Group : 0;
        var chord = new System.Text.StringBuilder();
        for (int i = 0; i < melody.GroupSize(group); i++) {
            MelodyNote n = melody.Note(group, i);
            bool isNext = n.midiNote == next.midiNote && n.startMs == next.startMs;
            chord.Append(isNext ? "[" + MelodyTrack.NoteName(n.midiNote) + "]" : MelodyTrack.NoteName(n.midiNote)).Append(' ');
        }
        GUILayout.Label("Melody now: " + chord.ToString().TrimEnd() + "   next shot: " + MelodyTrack.NoteName(next.midiNote), small);
        float hz = weapon.CurrentVoice.pitchHz;
        GUILayout.Label("Weapon: " + (weapon.MelodyHz > 0f ? MelodyTrack.NoteName(Mathf.RoundToInt(69f + 12f * Mathf.Log(weapon.MelodyHz / 440f, 2f))) : "patch") + "  " + hz.ToString("0") + " Hz", tiny);
    }

    void Spawn(ModuleKind kind) {
        ModuleDef def = weapon.Tuning.GetModule(kind);
        ModuleInstance module = spawnRandom
            ? ModuleInstance.Roll(def, spawnRarity, rng, weapon.Tuning)
            : ModuleInstance.Create(def, spawnRarity);
        if (!weapon.Inventory.Add(module))
            Flash("Inventory is full");
    }

    void ChangeLevel(DeviceSlot slot, int delta) {
        int level = Mathf.Clamp(slot.level + delta, 0, slot.maxLevel);
        if (slot.isSynth)
            weapon.Patch.synth.level = level;
        else
            slot.module.level = level;
        weapon.RackChanged();
    }

    void SetAllLevels(int level) {
        SynthTuning tuning = weapon.Tuning;
        weapon.Patch.synth.level = Mathf.Min(level, tuning.synthMaxLevel);
        foreach (var module in weapon.Patch.rack.modules)
            module.level = Mathf.Min(level, tuning.MaxLevel(module.rarity));
        for (int i = 0; i < weapon.Inventory.Capacity; i++) {
            ModuleInstance module = weapon.Inventory.Get(i);
            if (module != null)
                module.level = Mathf.Min(level, tuning.MaxLevel(module.rarity));
        }
        weapon.RackChanged();
    }

    // ---------------------------------------------------------------- helpers

    void Flash(string text) {
        message = text;
        messageUntil = Time.unscaledTime + 2f;
    }

    // A button lit while selected; true when a different choice is clicked
    bool Choice(Rect rect, bool on, string label) {
        return Check(rect, on, label) && !on;
    }

    // A button lit while on; true when clicked
    bool Check(Rect rect, bool on, string label) {
        Color previous = GUI.backgroundColor;
        if (on)
            GUI.backgroundColor = new Color(0.4f, 1f, 0.9f);
        bool clicked = GUI.Button(rect, label, button);
        GUI.backgroundColor = previous;
        return clicked;
    }

    void EnsureStyles() {
        if (small != null)
            return;
        small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        smallCenter = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
        tiny = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        button = new GUIStyle(GUI.skin.button) { fontSize = 11 };
        toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 11 };
        header = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
        chip = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
    }
}
