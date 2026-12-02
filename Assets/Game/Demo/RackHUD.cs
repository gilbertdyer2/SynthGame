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
//  - F1 opens the dev panel: noclip (and its speed), no damage, Hide HUD (also F2), spawn
//    modules, levels +/-, full knob ranges, pause while open, the Signal Stages rules switch
//  - under the stage rules headers are coloured by role (Note / Hit / Split / Spawn / Modifier /
//    Routing) and a readout above the inventory shows the rack as stages, its gain and voices
public class RackHUD : MonoBehaviour
{
    [SerializeField] EnvelopeWeapon weapon;
    [SerializeField] SynthPlayerInput playerInput;
    [SerializeField] KeyCode expandKey = KeyCode.Tab;
    [SerializeField] KeyCode devKey = KeyCode.F1;
    [SerializeField] KeyCode hideHudKey = KeyCode.F2;
    [SerializeField] bool expanded = true;
    [SerializeField] bool devPanel;
    [SerializeField] bool pauseWhileExpanded;

    const float Margin = 12f, Pad = 8f;
    const float PanelHeight = 210f, HeaderHeight = 26f, GapWidth = 16f;
    const float CollapsedHeight = 34f;
    const float KnobCell = 60f, KnobRadius = 15f, KnobBlock = 80f;
    const float SynthWidth = 500f, PlaceholderWidth = 110f;
    const float InventorySlotWidth = 116f, InventorySlotHeight = 38f;
    const float DevWidth = 320f, DevHeight = 690f;
    // The demo HUD's "Show HUD" toggle lives in the bottom-right corner
    const float ReservedRight = 170f;

    // Faceplate kit colours (Mountain City palette)
    static readonly Color DropOk = Faceplate.Le3;
    static readonly Color DropBad = Faceplate.Pe0;
    static readonly Color Dim = Faceplate.Tw4;
    static readonly Color ClipColor = Faceplate.Pe1;
    static readonly Color[] CableColors = { Faceplate.Pe0, Faceplate.Jade, Faceplate.Pa0, Faceplate.Br4, Faceplate.Bl1 };
    // Signal Stages role colours (lookbook palette: leaf, peach, sky, blossom, pale blue, twilight)
    static readonly Color NoteRole = Faceplate.Le2;
    static readonly Color HitRole = Faceplate.Pe0;
    static readonly Color SplitRole = Faceplate.Pa0;
    static readonly Color SpawnRole = Faceplate.Bl1;
    static readonly Color ModifierRole = Faceplate.Pa1;
    static readonly Color RoutingRole = Faceplate.Tw5;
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

    GUIStyle small, smallCenter, header, tiny, button, buttonLit, toggle, chip;
    GUIStyle knobLabel, knobValue, knobValueLfo, meta, statName, statValue, lcdText, flash;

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
        if (Input.GetKeyDown(hideHudKey))
            HudVisibility.Toggle();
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

        float scale = Faceplate.GuiScale();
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

        // Hide HUD: no strip (the dev panel still opens on F1, to bring it back)
        if (HudVisibility.Hidden) {
            blockRect = Rect.zero;
            if (devPanel) {
                devRect = new Rect(width - DevWidth - Margin, 60, DevWidth, DevHeight);
                DrawDevPanel(devRect);
            }
            return;
        }

        if (expanded)
            DrawExpanded(height);
        else
            DrawCollapsed(height);

        if (Time.unscaledTime < messageUntil)
            Faceplate.Engraved(new Rect(Margin, blockRect.y - 24, 600, 20), message, flash);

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

        DrawCables(layout.devices.Count, top);

        placeholderRect = Rect.zero;
        if (!weapon.Patch.rack.IsFull) {
            placeholderRect = new Rect(x, top, PlaceholderWidth, PanelHeight);
            bool hot = IsModuleDrag && placeholderRect.Contains(mouse);
            HudDraw.Fill(placeholderRect, new Color(Faceplate.Tw1.r, Faceplate.Tw1.g, Faceplate.Tw1.b, hot ? 0.95f : 0.75f));
            HudDraw.Outline(placeholderRect, hot ? DropOk : Faceplate.Br2, 2f);
            Faceplate.Jack(new Vector2(placeholderRect.x + 9f, top + HeaderHeight * 0.5f));
            GUI.Label(placeholderRect, "+\nEMPTY SLOT\n" + (weapon.Patch.rack.Capacity - weapon.Patch.rack.modules.Count) + " FREE", smallCenter);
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
            float w = HudDraw.TextWidth(chip, text) + 34f;
            Rect rect = new Rect(x, top, w, CollapsedHeight);
            Faceplate.Panel(rect, true, false);
            Faceplate.Jewel(new Vector2(rect.x + 12f, rect.center.y), slot.isSynth ? Faceplate.Jade : Faceplate.RarityColor(slot.rarity));
            if (slot.isSynth)
                HudDraw.Fill(new Rect(rect.x + 2, rect.yMax - 5, (rect.width - 4) * weapon.Runner.Level, 3), Faceplate.Jade);
            Faceplate.Engraved(new Rect(rect.x + 22f, rect.y, w - 26f, CollapsedHeight), text, chip);
            x += w;
            if (d < layout.devices.Count - 1) {
                HudDraw.Fill(new Rect(x, rect.center.y - 3, 18, 6), Faceplate.Tw0);
                HudDraw.Fill(new Rect(x, rect.center.y - 2, 18, 4), CableColors[d % CableColors.Length]);
                x += 18;
            }
        }
        string hint = "   [" + expandKey + "] open rack   ·   bag " + weapon.Inventory.Count + "/" + weapon.Inventory.Capacity
                    + (weapon.SignalStages ? "   ·   stages: " + StageSummary() : "   ·   DPS " + estimatedDps.ToString("0"));
        GUI.Label(new Rect(x + 8, top, 520, CollapsedHeight), hint, meta);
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
            return Faceplate.Jade;
        return ModuleColor(slot.Kind);
    }

    Color ModuleColor(ModuleKind kind) {
        if (!weapon.SignalStages)
            return kind == ModuleKind.Lfo ? Faceplate.Pa1 : Faceplate.Br3;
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
        Rect back = new Rect(x, top - 2, Mathf.Min(width, 980f), bottom - top + 4);
        HudDraw.Fill(back, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.82f));
        HudDraw.Outline(back, Faceplate.Mo2);

        float y = top;
        float gain = StageProgram.GainDb(layout, weapon.Tuning);
        bool clip = gain > 0.001f;
        SignalStageRunner runner = weapon.Stages;
        string budget = "SIGNAL STAGES   gain " + (gain > 0 ? "+" : "") + gain.ToString("0") + " dB" + (clip ? "  CLIPPING (harder hits, shorter life)" : "")
                      + "   ·   voices " + (runner != null ? runner.Voices : 0) + "/" + weapon.Tuning.stageVoices
                      + (runner != null && runner.Stolen > 0 ? "  (" + runner.Stolen + " stolen)" : "")
                      + "   ·   depth ≤ " + weapon.Tuning.stageMaxDepth;
        GUI.Label(new Rect(x + 6, y, 900, StageLineHeight), budget, clip ? ClipLabel : lcdText);
        Faceplate.Led(new Rect(x + Mathf.Min(width, 980f) - 16, y + 4, 9, 9), Faceplate.Br5, runner != null && Time.time - runner.LastBeatTime < 0.1f);
        y += StageLineHeight;

        foreach (var line in lines) {
            Color tint = SignalStageRunner.DepthTint[Mathf.Min(line.depth, SignalStageRunner.DepthTint.Length - 1)];
            HudDraw.Fill(new Rect(x + 6, y + 4, 9, 9), tint);
            string text = "Stage " + line.depth + " · " + line.kind + ":  " + line.modules + (line.trigger.Length > 0 ? "   ·   " + line.trigger : "");
            GUI.Label(new Rect(x + 20, y, 940, StageLineHeight), text, lcdText);
            y += StageLineHeight;
        }
        if (mods.Count > 0)
            GUI.Label(new Rect(x + 20, y, 940, StageLineHeight), string.Join("   ·   ", mods), statName);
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
                clipLabel = new GUIStyle(lcdText);
                clipLabel.normal.textColor = ClipColor;
            }
            return clipLabel;
        }
    }

    // ---------------------------------------------------------------- devices

    // Drop marker while dragging a module; the patch cables between devices are drawn by DrawCables
    void DrawGap(int gap, Rect rect) {
        bool hot = IsModuleDrag && rect.Contains(mouse);
        if (hot)
            HudDraw.Fill(new Rect(rect.center.x - 2, rect.y, 4, rect.height), DropAllowed(gap) ? DropOk : DropBad);
    }

    // A patch cable from each device's output jack to the next device's input
    void DrawCables(int count, float top) {
        float y = top + HeaderHeight * 0.5f;
        for (int d = 1; d < count; d++) {
            if (IsModuleDrag && gapRects[d].Contains(mouse))
                continue;
            Vector2 a = new Vector2(deviceRects[d - 1].xMax - 9f, y);
            Vector2 b = new Vector2(deviceRects[d].x + 9f, y);
            Faceplate.Cable(a, b, CableColors[(d - 1) % CableColors.Length], 30f);
        }
    }

    void DrawDevice(DeviceSlot slot, Rect rect) {
        Faceplate.Panel(rect);
        Rect head = new Rect(rect.x, rect.y, rect.width, HeaderHeight);
        // Under the stage rules the rule under the header carries the module's role colour
        Color rule = !slot.isSynth && weapon.SignalStages ? ModuleColor(slot.Kind) : Faceplate.Br1;
        HudDraw.Fill(new Rect(rect.x + 2, head.yMax - 2, rect.width - 4, 2), rule);
        Faceplate.Jewel(new Vector2(head.x + 27f, head.center.y), slot.isSynth ? Faceplate.Jade : Faceplate.RarityColor(slot.rarity));

        string title = slot.isSynth ? "SYNTH · " + weapon.Stats.Shape.displayName.ToUpper() : slot.name.ToUpper();
        string info = slot.isSynth ? "" : weapon.SignalStages ? StageRoles.Name(StageRoles.Of(slot.Kind)) + " · " + RarityInfo.Short(slot.rarity) : slot.rarity.ToString();
        info += (info.Length > 0 ? " · " : "") + "L" + slot.level + "/" + slot.maxLevel;
        float metaRight = head.xMax - (devPanel ? 62f : 22f);
        float metaWidth = HudDraw.TextWidth(meta, info);
        Faceplate.Engraved(new Rect(head.x + 38f, head.y + 1f, metaRight - metaWidth - head.x - 42f, head.height), title, header);
        GUI.Label(new Rect(metaRight - metaWidth, head.y + 1f, metaWidth + 2f, head.height), info, meta);

        if (devPanel) {
            if (GUI.Button(new Rect(head.xMax - 58, head.y + 5, 18, 16), "-", button))
                ChangeLevel(slot, -1);
            if (GUI.Button(new Rect(head.xMax - 38, head.y + 5, 18, 16), "+", button))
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
        Faceplate.Engraved(new Rect(x, y, 44, 18), "SHAPE", small);
        for (int i = 0; i < ShapeNames.Length; i++) {
            if (Choice(new Rect(x + 44 + i * 50, y, 48, 18), (int)patch.shape == i, ShapeNames[i])) {
                patch.shape = (EnvelopeShapeKind)i;
                weapon.RackChanged();
            }
        }
        float ox = x + 44 + ShapeNames.Length * 50 + 14;
        Faceplate.Engraved(new Rect(ox, y, 40, 18), "OSC 1", small);
        for (int i = 0; i < WaveShort.Length; i++) {
            if (Choice(new Rect(ox + 40 + i * 36, y, 34, 18), (int)patch.waveform == i, WaveShort[i])) {
                patch.waveform = (Waveform)i;
                weapon.RackChanged();
            }
        }
        y += 24;

        // Row 2: envelope on an LCD, oscillator 2, the tone meter and the weapon's stats
        Faceplate.Lcd(new Rect(x, y, 158, 62));
        DrawEnvelopeGraph(new Rect(x + 5, y + 5, 148, 52), weapon.Stats.Envelope, weapon.Runner);

        float rx = x + 168;
        Faceplate.Engraved(new Rect(rx, y, 40, 18), "OSC 2", small);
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
            GUI.Label(new Rect(rx + 90, y, 160, 18), "doubles osc 1", tiny);
        }

        PatchStats stats = weapon.Stats;
        ToneStats tone = stats.Tone;
        DrawHarshBar(new Rect(rx, y + 23, body.xMax - rx, 10), tone.harshness);
        DrawStats(new Rect(rx, y + 36, body.xMax - rx, 28), stats, tone);
        y += 68;

        // Row 3: knobs
        for (int i = 0; i < slot.defs.Length; i++)
            DrawKnob(slot, i, new Rect(x + i * KnobCell, y, KnobCell, KnobBlock));
    }

    // The weapon's numbers as a small two-row readout: name dim, value in LCD green
    void DrawStats(Rect area, PatchStats stats, ToneStats tone) {
        var cells = new[] {
            ("DPS", estimatedDps.ToString("0")),
            ("RANGE", stats.Range.ToString("0.0") + " m"),
            ("CRIT", (tone.critChance * 100f).ToString("0") + "%"),
            ("DMG", "x" + tone.damageMultiplier.ToString("0.00")),
            ("SPEED", stats.ProjectileSpeed.ToString("0") + " m/s"),
            ("PIERCE", "+" + tone.pierce),
        };
        float colWidth = area.width / 3f;
        for (int i = 0; i < cells.Length; i++) {
            float cx = area.x + (i % 3) * colWidth;
            float cy = area.y + (i / 3) * 14f;
            float nameWidth = HudDraw.TextWidth(statName, cells[i].Item1) + 4f;
            GUI.Label(new Rect(cx, cy, nameWidth, 14f), cells[i].Item1, statName);
            GUI.Label(new Rect(cx + nameWidth, cy, colWidth - nameWidth, 14f), cells[i].Item2, statValue);
        }
        if (weapon.ModActive)
            Faceplate.Led(new Rect(area.xMax - 8f, area.y - 11f, 6f, 6f), Faceplate.Pa1, true);
    }

    void DrawKnob(DeviceSlot slot, int i, Rect cell) {
        KnobDef def = slot.defs[i];
        Vector2 range = slot.Range(i);
        float value = slot.Base(i);
        float live = slot.live[i];
        Vector2 center = new Vector2(Mathf.Round(cell.center.x), cell.y + 24f);

        bool modulated = IsLfoTarget(slot, i);
        Faceplate.Knob(center, KnobRadius, def.Fraction(range.x), def.Fraction(range.y), def.Fraction(value), def.Fraction(live), modulated);

        Faceplate.Engraved(new Rect(cell.x, center.y + 23f, cell.width, 14f), def.label.ToUpper(), knobLabel);
        Faceplate.LcdLabel(new Vector2(center.x, center.y + 38f), def.Display(modulated ? live : value), modulated ? knobValueLfo : knobValue);

        Event e = Event.current;
        Rect hit = new Rect(center.x - KnobRadius - 6, center.y - KnobRadius - 6, KnobRadius * 2 + 12, KnobRadius * 2 + 12);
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

    // Tone from pure (pale blue) to harsh (rust) as LED segments on an LCD
    void DrawHarshBar(Rect bar, float harshness) {
        float nameWidth = HudDraw.TextWidth(statName, "TONE") + 6f;
        GUI.Label(new Rect(bar.x, bar.y - 2f, nameWidth, 14f), "TONE", statName);
        Rect lcd = new Rect(bar.x + nameWidth, bar.y, bar.width - nameWidth, bar.height);
        Faceplate.Lcd(lcd);
        Color[] ramp = { Faceplate.Pa2, Faceplate.Pa1, Faceplate.Pa1, Faceplate.Pe2, Faceplate.Pe1, Faceplate.Pe1, Faceplate.Pe0, Faceplate.Ru2, Faceplate.Ru2, Faceplate.Ru2 };
        const int steps = 10;
        Rect inner = Faceplate.Inset(lcd, 2f);
        float w = (inner.width - 2f * (steps - 1)) / steps;
        for (int i = 0; i < steps; i++) {
            bool on = (i + 0.5f) / steps <= harshness;
            HudDraw.Fill(new Rect(inner.x + i * (w + 2f), inner.y, w, inner.height), on ? ramp[i] : Faceplate.Mo2);
        }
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
        HudDraw.Fill(new Rect(head.x - 4, head.y - 4, 8, 8), Faceplate.Le4);
    }

    static void Segment(Vector2 from, Vector2 to, bool active) {
        HudDraw.Line(from, to, active ? Faceplate.Le4 : Faceplate.Le2, active ? 3f : 2f);
    }

    // ---------------------------------------------------------------- inventory

    float DrawInventory(float x, float top) {
        ModuleInventory inventory = weapon.Inventory;
        Faceplate.Engraved(new Rect(x, top + 2, 70, 16), "INVENTORY", small);
        Faceplate.LcdLabel(new Vector2(x + 26f, top + 20f), inventory.Count + "/" + inventory.Capacity, knobValue);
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
                HudDraw.Fill(rect, Faceplate.Tw0);
                HudDraw.Fill(new Rect(rect.x, rect.y, 4, rect.height), Faceplate.RarityColor(module.rarity));
                if (weapon.SignalStages)
                    HudDraw.Fill(new Rect(rect.xMax - 7, rect.y + 4, 4, 4), ModuleColor(module.kind));
                GUI.Label(new Rect(rect.x + 10, rect.y + 3, rect.width - 14, 16), def.displayName.ToUpper(), header);
                GUI.Label(new Rect(rect.x + 10, rect.y + 19, rect.width - 14, 14), module.rarity + " · L" + module.level, meta);
                HudDraw.Outline(rect, hot ? DropOk : Faceplate.Tw3);
            }
            else {
                HudDraw.Fill(rect, new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.45f));
                HudDraw.Outline(rect, hot ? DropOk : Faceplate.Tw2);
            }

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
        Faceplate.Panel(rect, true, false);
        HudDraw.Fill(new Rect(rect.x + 2, rect.y + 2, 4, rect.height - 4), Faceplate.RarityColor(module.rarity));
        GUI.Label(new Rect(rect.x + 12, rect.y, rect.width - 14, rect.height), def.displayName.ToUpper(), header);
    }

    // ---------------------------------------------------------------- dev panel

    void DrawDevPanel(Rect area) {
        Faceplate.Panel(area);
        GUILayout.BeginArea(Faceplate.Inset(area, 12f));
        GUILayout.Label("DEV (" + devKey + ")", header);
        DrawPlayerCheats();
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

    static readonly float[] NoclipSpeeds = { 1f, 2f, 4f };

    // Noclip, no damage, Hide HUD
    void DrawPlayerCheats() {
        PlayerController player = weapon.GetComponent<PlayerController>();
        if (player != null) {
            bool noclip = GUILayout.Toggle(player.Noclip, " Noclip: through walls, no damage, no fights", toggle);
            if (noclip != player.Noclip)
                player.Noclip = noclip;
            if (player.Noclip) {
                GUILayout.BeginHorizontal();
                GUILayout.Label("   speed", small, GUILayout.Width(60f));
                foreach (float speed in NoclipSpeeds) {
                    bool on = Mathf.Approximately(player.NoclipSpeed, speed);
                    if (Choice(GUILayoutUtility.GetRect(50f, 20f), on, "x" + speed.ToString("0")))
                        player.NoclipSpeed = speed;
                }
                GUILayout.EndHorizontal();
            }
            player.GodMode = GUILayout.Toggle(player.GodMode, " No damage", toggle);
        }
        bool hide = GUILayout.Toggle(HudVisibility.Hidden, " Hide HUD (" + hideHudKey + ")", toggle);
        if (hide != HudVisibility.Hidden)
            HudVisibility.Set(hide);
        GUILayout.Space(6);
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
        return GUI.Button(rect, label, on ? buttonLit : button);
    }

    void EnsureStyles() {
        if (small != null)
            return;
        small = Faceplate.Label(11, Faceplate.Br5);
        smallCenter = Faceplate.Label(11, Faceplate.Tw5, TextAnchor.MiddleCenter, true);
        tiny = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.UpperLeft, true);
        button = Faceplate.Button(11);
        buttonLit = Faceplate.Button(11, true);
        toggle = Faceplate.Toggle(11);
        header = Faceplate.Label(13, Faceplate.Br5);
        chip = Faceplate.Label(12, Faceplate.Br5);
        meta = Faceplate.Label(11, Faceplate.Tw6);
        knobLabel = Faceplate.Label(10, Faceplate.Br5, TextAnchor.MiddleCenter);
        knobValue = Faceplate.Readout(12, Faceplate.Le3, TextAnchor.MiddleCenter);
        knobValueLfo = Faceplate.Readout(12, Faceplate.Pa2, TextAnchor.MiddleCenter);
        statName = Faceplate.Readout(10, Faceplate.Tw5);
        statValue = Faceplate.Readout(11, Faceplate.Le3);
        lcdText = Faceplate.Readout(12, Faceplate.Le3);
        flash = Faceplate.Label(14, Faceplate.Pe2);
    }
}
