using System;
using UnityEngine;

// Rack strip along the bottom of the screen, laid out like an Ableton track's device chain:
// [MOD WHEEL]  [modulators…] > SYNTH > FX > FX > FX. Collapsed (the default in a fight) it shows
// the chain as chips that pulse as each device acts; expanded (Tab) every device shows its knobs
// as rows of notches: the lit run is the window this copy exposes, the bright notch is the set
// one, and the violet marker is where a modulator has moved it this frame.
// Editing follows RackRules: in a run only at a workbench (it opens there by itself), anywhere
// in the practice arena. While editing:
//  - click a notch inside the window (or scroll on the knob) to set it; [+] at a window's end
//    widens it by a notch for a spare part
//  - drag a module by its header into a gap to reorder it, onto the case to stash it, onto the
//    Mod Wheel box to put a modulator there, onto the salvage bin to break it down;
//    drag from the case into a gap to equip, onto a module to swap, onto an identical module
//    (same type and rarity) to merge them a rarity up. Right-click stashes / equips
//  - the Mod Wheel's aim button cycles which knob RMB moves; an LFO before the synth picks its synth knob
//  - click a spare synth in the case to play it (yours goes into its place)
// F1 opens the dev panel: noclip, no damage, Hide HUD (also F2), the Signal Stages rules switch,
// spawn parts, workbench rules, boss rewards, music. Under the stage rules headers are coloured by
// role (Note / Hit / Split / Spawn / Modifier / Routing) and a readout above the case shows the rack
// as stages, its gain and voices. Drawn in the Faceplate look.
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
    const float PanelHeight = 214f, HeaderHeight = 34f, GapWidth = 16f;
    const float CollapsedHeight = 34f;
    const float KnobCell = 74f, ModuleWidth = 200f, WheelWidth = 150f;
    const float PlaceholderWidth = 110f;
    const float InventorySlotWidth = 112f, InventorySlotHeight = 38f;
    const float DevWidth = 320f, DevHeight = 760f;
    const int MaxDevices = Rack.MaxCapacity + 4;   // modules, the synth and modulators in front
    // The demo HUD's "Show HUD" toggle lives in the bottom-right corner
    const float ReservedRight = 170f;

    // Faceplate kit colours (Mountain City palette)
    static readonly Color SynthHeader = Faceplate.Jade;
    static readonly Color ModHeader = Faceplate.Pa0;
    static readonly Color EffectHeader = Faceplate.Br2;
    static readonly Color WheelHeader = Faceplate.Mo2;
    static readonly Color PipOff = Faceplate.Tw2;
    static readonly Color PipWindow = Faceplate.Br3;
    static readonly Color PipSet = Faceplate.Br6;
    static readonly Color ModColor = Faceplate.Pa2;
    static readonly Color DropOk = Faceplate.Le3;
    static readonly Color DropBad = Faceplate.Pe0;
    static readonly Color Dim = Faceplate.Tw4;
    static readonly Color ClipColor = Faceplate.Pe1;
    // Signal Stages role colours
    static readonly Color NoteRole = Faceplate.Le2;
    static readonly Color HitRole = Faceplate.Pe0;
    static readonly Color SplitRole = Faceplate.Pa0;
    static readonly Color SpawnRole = Faceplate.Bl1;
    static readonly Color ModifierRole = Faceplate.Pa1;
    static readonly Color RoutingRole = Faceplate.Tw5;
    const float StageLineHeight = 17f;
    static readonly string[] ShapeNames = Enum.GetNames(typeof(EnvelopeShapeKind));
    static readonly string[] WaveShort = { "Sin", "Tri", "Sqr", "Saw" };

    enum Drag { None, RackModule, InventoryModule, WheelModule }

    Drag drag;
    int dragFrom;            // rack device or inventory slot
    Vector2 mouse;

    // Hit areas from the last repaint, GUI space
    Rect[] gapRects = new Rect[MaxDevices + 2];
    Rect[] deviceRects = new Rect[MaxDevices + 1];
    Rect[] inventoryRects = new Rect[0];
    Rect placeholderRect, wheelRect, salvageRect;
    Rect blockRect, devRect;
    float guiScale = 1f;
    bool clickBlocked;
    bool wasEditable;
    readonly float[] pulse = new float[MaxDevices + 1];

    Rarity spawnRarity;
    bool spawnRandom = true;
    bool spawnAsPickup;
    bool spawnDrifting;
    readonly System.Random rng = new System.Random();
    string message;
    float messageUntil;
    float estimatedDps;
    float dpsTimer;
    PatchStats dpsFor;
    bool pausedByUs;
    float timeScaleBeforePause = 1f;
    Vector2 devScroll;

    GUIStyle small, smallCenter, header, tiny, button, buttonLit, toggle, chip, modLabel, meta, statName, lcdText, flash;

    public bool Expanded {
        get => expanded;
        set => expanded = value;
    }

    bool CanEdit => RackRules.CanEdit;

    void Awake() {
        if (weapon == null)
            weapon = FindObjectOfType<EnvelopeWeapon>();
        if (playerInput == null && weapon != null)
            playerInput = weapon.GetComponent<SynthPlayerInput>();
        // Parts on the ground are offered through the hotswap prompt
        if (GetComponent<HotswapPrompt>() == null)
            gameObject.AddComponent<HotswapPrompt>();
        wasEditable = CanEdit;
    }

    void OnEnable() {
        if (weapon != null)
            weapon.Fired += OnFired;
    }

    void OnDisable() {
        if (weapon != null)
            weapon.Fired -= OnFired;
        if (playerInput != null)
            playerInput.SetBlocked(this, false);
        SetPaused(false);
    }

    // Chips pulse when their device touched a note
    void OnFired(HitSpec hit, NoteProjectile note) {
        if (weapon.Layout == null)
            return;
        float now = Time.unscaledTime;
        if (weapon.Layout.Synth != null && !hit.isEcho && !hit.isSplit)
            pulse[weapon.Layout.SynthIndex] = now;
        foreach (var device in weapon.Layout.PostSynth()) {
            if (device.device >= pulse.Length || !device.IsEffect)
                continue;
            if (hit.isSub && device != weapon.Layout.FirstEffect)
                continue;
            bool touched;
            switch (device.Kind) {
                case ModuleKind.Delay:  touched = hit.isEcho; break;
                case ModuleKind.Chorus: touched = hit.isSplit; break;
                case ModuleKind.Reverb: touched = hit.zoneShare > 0f; break;
                default:                touched = true; break;
            }
            if (touched)
                pulse[device.device] = now;
        }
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

        // In a run the rack opens by itself at a workbench and closes again when you leave
        bool editable = CanEdit;
        if (!RackRules.PracticeRoom && editable != wasEditable)
            expanded = editable;
        wasEditable = editable;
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
        if (!CanEdit && drag != Drag.None)
            drag = Drag.None;

        // Hide HUD: no strip (the dev panel still opens on F1, to bring it back)
        if (HudVisibility.Hidden) {
            blockRect = Rect.zero;
            if (devPanel) {
                devRect = new Rect(width - DevWidth - Margin, 50, DevWidth, Mathf.Min(DevHeight, height - 100f));
                DrawDevPanel(devRect);
            }
            return;
        }

        if (expanded)
            DrawExpanded(height);
        else
            DrawCollapsed(height);

        if (Time.unscaledTime < messageUntil)
            Faceplate.Engraved(new Rect(Margin, blockRect.y - 24, 700, 20), message, flash);

        if (devPanel) {
            devRect = new Rect(width - DevWidth - Margin, 50, DevWidth, Mathf.Min(DevHeight, height - 280f));
            DrawDevPanel(devRect);
        }

        HandleDragEvents(e);
        DrawDragGhost();
    }

    float StripWidth() {
        RackLayout layout = weapon.Layout;
        float w = WheelWidth + GapWidth + GapWidth * (layout.devices.Count + 1);
        foreach (var slot in layout.devices)
            w += DeviceWidth(slot);
        if (!weapon.Patch.rack.IsFull)
            w += PlaceholderWidth;
        return w;
    }

    static float DeviceWidth(DeviceSlot slot) {
        if (slot.isSynth)
            return Mathf.Max(430f, Pad * 2 + slot.defs.Length * KnobCell);
        return ModuleWidth;
    }

    void DrawExpanded(float height) {
        RackLayout layout = weapon.Layout;
        float top = height - Margin - PanelHeight;
        float x = Margin;

        wheelRect = new Rect(x, top, WheelWidth, PanelHeight);
        DrawWheel(wheelRect);
        x += WheelWidth + GapWidth;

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
        Rack rack = weapon.Patch.rack;
        if (!rack.IsFull) {
            placeholderRect = new Rect(x, top, PlaceholderWidth, PanelHeight);
            bool hot = IsModuleDrag && placeholderRect.Contains(mouse);
            HudDraw.Fill(placeholderRect, new Color(1f, 1f, 1f, hot ? 0.1f : 0.04f));
            HudDraw.Outline(placeholderRect, hot ? DropOk : Dim);
            GUI.Label(placeholderRect, "+\nempty slot\n(" + (rack.Capacity - rack.modules.Count) + " free)", smallCenter);
            x += PlaceholderWidth;
        }

        float inventoryTop = top - Pad - InventorySlotHeight;
        float inventoryRight = DrawInventory(Margin, inventoryTop);
        string status = CanEdit
            ? (RackRules.PracticeRoom ? "PRACTICE ROOM: edit freely" : RackRules.AtBench ? "WORKBENCH: edit freely" : "DEV: editing anywhere")
            : "Rack locked: edit at a workbench. Parts you pick up can be hotswapped in.";
        GUI.Label(new Rect(Margin, inventoryTop - 20, 900, 18), status + (weapon.SignalStages ? "" : "    est. DPS " + estimatedDps.ToString("0")), small);
        float blockTop = inventoryTop - 22;
        if (weapon.SignalStages)
            blockTop = DrawStages(Margin, inventoryTop - 24, Mathf.Max(x, inventoryRight) - Margin);
        blockRect = new Rect(Margin, blockTop, Mathf.Max(x, inventoryRight) - Margin, height - blockTop);
    }

    void DrawCollapsed(float height) {
        RackLayout layout = weapon.Layout;
        float top = height - Margin - CollapsedHeight;
        float x = Margin;

        // Mod Wheel chip, lit while RMB holds it in
        if (layout.Wheel != null) {
            string text = "WHEEL › " + ModWheel.AimLabel(weapon.Patch, layout);
            float w = HudDraw.TextWidth(chip, text) + 20f;
            Rect rect = new Rect(x, top, w, CollapsedHeight);
            HudDraw.Fill(rect, weapon.WheelActive ? Color.Lerp(WheelHeader, Color.white, 0.25f) : WheelHeader);
            HudDraw.Fill(new Rect(rect.x, rect.yMax - 4, rect.width * Mathf.Clamp01(weapon.Modulator.WheelLevel), 4), ModColor);
            GUI.Label(rect, text, chip);
            x += w + 14f;
        }

        for (int d = 0; d < layout.devices.Count; d++) {
            DeviceSlot slot = layout.devices[d];
            string text = slot.isSynth
                ? "SYNTH " + weapon.Stats.Shape.displayName + " · " + weapon.Patch.waveform
                : slot.name + " " + RarityInfo.Short(slot.rarity);
            float w = HudDraw.TextWidth(chip, text) + 20f;
            Rect rect = new Rect(x, top, w, CollapsedHeight);
            float glow = d < pulse.Length ? Mathf.Clamp01(1f - (Time.unscaledTime - pulse[d]) / 0.25f) : 0f;
            HudDraw.Fill(rect, Color.Lerp(HeaderColor(slot), Color.white, glow * 0.35f));
            if (!slot.isSynth)
                HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 3), RarityInfo.DisplayColor(slot.rarity));
            else
                HudDraw.Fill(new Rect(rect.x, rect.yMax - 4, rect.width * weapon.Runner.Level, 4), Color.white);
            if (!slot.isSynth && slot.defs.Length > 0)
                DrawMiniPips(slot, 0, new Rect(rect.x + 4, rect.yMax - 6, rect.width - 8, 4));
            GUI.Label(rect, text, chip);
            x += w;
            if (d < layout.devices.Count - 1) {
                GUI.Label(new Rect(x, top, 18, CollapsedHeight), "›", chip);
                x += 18;
            }
        }
        string hint = "   [" + expandKey + "] rack   ·   case " + weapon.Inventory.Count + "/" + weapon.Inventory.Capacity
                    + (weapon.SignalStages ? "   ·   stages: " + StageSummary() : "   ·   est. DPS " + estimatedDps.ToString("0")) + (CanEdit ? "   ·   editing" : "");
        GUI.Label(new Rect(x + 8, top, 520, CollapsedHeight), hint, small);
        blockRect = new Rect(Margin, top, x - Margin, CollapsedHeight);
        for (int i = 0; i < gapRects.Length; i++)
            gapRects[i] = Rect.zero;
        for (int i = 0; i < deviceRects.Length; i++)
            deviceRects[i] = Rect.zero;
        inventoryRects = new Rect[0];
        placeholderRect = wheelRect = salvageRect = Rect.zero;
    }

    Color HeaderColor(DeviceSlot slot) {
        if (slot.isSynth)
            return SynthHeader;
        return ModuleColor(slot.Kind);
    }

    Color ModuleColor(ModuleKind kind) {
        if (!weapon.SignalStages)
            return kind == ModuleKind.Lfo || kind == ModuleKind.Envelope ? ModHeader : EffectHeader;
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

    // The rack read as stages, bottom-up above the case; returns the top edge used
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

    // ---------------------------------------------------------------- mod wheel

    void DrawWheel(Rect rect) {
        SynthPatch patch = weapon.Patch;
        RackLayout layout = weapon.Layout;
        bool hot = IsModuleDrag && rect.Contains(mouse) && DraggedModule != null && DraggedModule.IsModulator;
        Faceplate.Panel(rect);
        Rect head = new Rect(rect.x, rect.y, rect.width, HeaderHeight);
        HudDraw.Fill(head, weapon.WheelActive ? Color.Lerp(WheelHeader, Color.white, 0.25f) : WheelHeader);
        GUI.Label(new Rect(head.x + 6, head.y + 1, head.width - 8, 18), "MOD WHEEL · RMB", header);
        GUI.Label(new Rect(head.x + 6, head.y + 17, head.width - 8, 16), "a performance slot", tiny);
        if (hot)
            HudDraw.Outline(rect, DropOk, 2f);

        DeviceSlot wheel = layout.Wheel;
        Rect body = new Rect(rect.x + Pad, head.yMax + 4, rect.width - Pad * 2, rect.height - HeaderHeight - 8);
        if (wheel == null) {
            GUI.Label(body, "empty\n\ndrop an LFO or Envelope here at a workbench", smallCenter);
            return;
        }

        Event e = Event.current;
        Rect nameRect = new Rect(body.x, body.y, body.width, 18);
        HudDraw.Fill(new Rect(nameRect.x - 2, nameRect.y, 3, 18), RarityInfo.DisplayColor(wheel.rarity));
        GUI.Label(nameRect, wheel.name + "  " + wheel.rarity, small);
        if (CanEdit && e.type == EventType.MouseDown && nameRect.Contains(e.mousePosition)) {
            if (e.button == 0) {
                drag = Drag.WheelModule;
                dragFrom = -1;
            }
            else if (e.button == 1) {
                if (weapon.Inventory.Add(patch.wheel)) {
                    patch.wheel = null;
                    weapon.RackChanged();
                }
                else {
                    Flash("The case is full");
                }
            }
            e.Use();
        }

        DrawKnob(wheel, 0, new Rect(body.x, body.y + 20, body.width, 64), true);
        float y = body.y + 88;
        string extra = wheel.IsLfo ? ModuleDef.LfoWaveNames[Mathf.Clamp(wheel.module.wave, 0, 3)] + " wave" : "plays on RMB";
        GUI.Label(new Rect(body.x, y, body.width, 16), extra, tiny);
        y += 18;
        string aim = "aim › " + ModWheel.AimLabel(patch, layout);
        if (CanEdit) {
            if (GUI.Button(new Rect(body.x, y, body.width, 20), aim, button)) {
                ModWheel.CycleAim(patch, layout, e.button == 1 ? -1 : 1);
                weapon.RackChanged();
            }
        }
        else {
            GUI.Label(new Rect(body.x, y, body.width, 20), aim, small);
        }
        y += 24;
        HudDraw.Fill(new Rect(body.x, y, body.width, 5), new Color(1f, 1f, 1f, 0.1f));
        HudDraw.Fill(new Rect(body.x, y, body.width * Mathf.Clamp01(weapon.Modulator.WheelLevel), 5), ModColor);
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
        Faceplate.Panel(rect);
        Rect head = new Rect(rect.x, rect.y, rect.width, HeaderHeight);
        float glow = slot.device < pulse.Length ? Mathf.Clamp01(1f - (Time.unscaledTime - pulse[slot.device]) / 0.25f) : 0f;
        HudDraw.Fill(head, Color.Lerp(HeaderColor(slot), Color.white, glow * 0.3f));
        if (!slot.isSynth)
            HudDraw.Fill(new Rect(head.x, head.y, head.width, 3), Faceplate.RarityColor(slot.rarity));

        string title;
        string subtitle;
        if (slot.isSynth) {
            string name = string.IsNullOrEmpty(weapon.Patch.synthName) ? "Starter synth" : weapon.Patch.synthName;
            title = "SYNTH  ·  " + name;
            subtitle = weapon.Stats.Shape.displayName + " · " + weapon.Patch.waveform
                     + (weapon.Patch.layerHasOwnWaveform ? " + " + weapon.Patch.layerWaveform : "")
                     + (weapon.Patch.subOsc ? " · sub-osc" : "");
        }
        else {
            title = slot.name.ToUpper() + "  " + slot.rarity + (weapon.SignalStages ? " · " + StageRoles.Name(StageRoles.Of(slot.Kind)) : "") + (slot.module.cable ? "  ⎓ cable" : "");
            subtitle = slot.def.subtitle;
        }
        GUI.Label(new Rect(head.x + 6, head.y + 2, head.width - 10, 18), title, header);
        GUI.Label(new Rect(head.x + 6, head.y + 18, head.width - 10, 16), subtitle, tiny);

        Event e = Event.current;
        if (!slot.isSynth && CanEdit && e.type == EventType.MouseDown && head.Contains(e.mousePosition)) {
            if (e.button == 0) {
                drag = Drag.RackModule;
                dragFrom = slot.device;
            }
            else if (e.button == 1) {
                if (RackEditing.Stash(weapon.Patch.rack, slot.device, weapon.Inventory))
                    weapon.RackChanged();
                else
                    Flash("The case is full");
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
        // One trade-off knob shows its ends; Signal Stages modules keep several plain knobs
        float y = body.y;
        if (slot.defs.Length == 1) {
            DrawKnob(slot, 0, new Rect(body.x, body.y, body.width, 64), true);
            y += 70;
        }
        else if (slot.defs.Length > 1) {
            float cell = body.width / slot.defs.Length;
            for (int i = 0; i < slot.defs.Length; i++)
                DrawKnob(slot, i, new Rect(body.x + i * cell, body.y, cell - 4, 52), false);
            y += 56;
        }

        if (slot.Kind == ModuleKind.Gate || slot.Kind == ModuleKind.Clock) {
            DeviceSlot target = weapon.Layout.ModTarget(slot);
            bool spawn = target != null && StageRoles.Of(target.Kind) == ModuleRole.Spawn;
            string text = target == null ? "→ nothing" : spawn ? "→ " + target.name + (slot.Kind == ModuleKind.Gate ? " fires on end" : " fires on beat") : "→ " + target.name + ": no effect";
            GUI.Label(new Rect(body.x, y, body.width, 20), text, small);
            y += 22;
        }
        if (slot.IsModulator) {
            DeviceSlot target = weapon.Layout.ModTarget(slot);
            string wave = slot.IsLfo ? ModuleDef.LfoWaveNames[Mathf.Clamp(slot.module.wave, 0, 3)] + " wave · " : "";
            int knob = target != null ? target.TargetKnob(slot.module.lfoTarget) : -1;
            string text = knob < 0 ? "→ nothing (put a device after it)" : "→ " + target.name + ": " + target.defs[knob].label;
            DeviceSlot also = slot.module.cable && target != null ? weapon.Layout.Next(target) : null;
            GUI.Label(new Rect(body.x, y, body.width, 16), wave + (also != null ? "also → " + also.name : ""), tiny);
            y += 16;
            // Only a synth has more than one knob to aim at
            if (target != null && target.isSynth && CanEdit) {
                if (GUI.Button(new Rect(body.x, y, body.width, 20), text, button)) {
                    int next = (knob + 1) % target.defs.Length;
                    slot.module.lfoTarget = target.defs[next].id;
                    weapon.RackChanged();
                }
            }
            else {
                GUI.Label(new Rect(body.x, y, body.width, 20), text, small);
            }
            y += 22;
            if (slot.IsEnvelope) {
                if (CanEdit && GUI.Button(new Rect(body.x, y, body.width, 18), slot.module.invert ? "pushes down (inverted)" : "pushes up", button)) {
                    slot.module.invert = !slot.module.invert;
                    weapon.RackChanged();
                }
                y += 20;
            }
            HudDraw.Fill(new Rect(body.x, y + 2, body.width, 4), new Color(1f, 1f, 1f, 0.1f));
            float level = slot.IsEnvelope ? weapon.Modulator.EnvelopeLevel(slot.device)
                                          : 0.5f + 0.5f * RackModulator.Wave(slot.module.wave, weapon.Modulator.Phase(slot.device));
            HudDraw.Fill(new Rect(body.x, y + 2, body.width * Mathf.Clamp01(level), 4), ModColor);
            y += 10;
        }
        if (devPanel && slot.IsModulator) {
            if (GUI.Button(new Rect(body.x, body.yMax - 18, body.width, 18), slot.module.cable ? "dev: remove patch cable" : "dev: add patch cable", button)) {
                slot.module.cable = !slot.module.cable;
                weapon.RackChanged();
            }
        }
        else if (!slot.IsModulator) {
            HudDraw.Text(body.x, y, body.width, slot.def.description, tiny);
        }
    }

    void DrawSynthBody(DeviceSlot slot, Rect body) {
        SynthPatch patch = weapon.Patch;
        float x = body.x, y = body.y;

        // Row 1: dev-only selectors (shape and oscillators come with the synth)
        if (RackRules.DevFreeSynth) {
            for (int i = 0; i < ShapeNames.Length; i++) {
                if (Choice(new Rect(x + i * 50, y, 48, 18), (int)patch.shape == i, ShapeNames[i])) {
                    patch.shape = (EnvelopeShapeKind)i;
                    weapon.RackChanged();
                }
            }
            float ox = x + ShapeNames.Length * 50 + 10;
            for (int i = 0; i < WaveShort.Length; i++) {
                if (Choice(new Rect(ox + i * 36, y, 34, 18), (int)patch.waveform == i, WaveShort[i])) {
                    patch.waveform = (Waveform)i;
                    weapon.RackChanged();
                }
            }
            float lx = ox + WaveShort.Length * 36 + 10;
            if (Check(new Rect(lx, y, 40, 18), patch.layerHasOwnWaveform, "Osc2")) {
                patch.layerHasOwnWaveform = !patch.layerHasOwnWaveform;
                weapon.RackChanged();
            }
            if (patch.layerHasOwnWaveform) {
                for (int i = 0; i < WaveShort.Length; i++) {
                    if (Choice(new Rect(lx + 44 + i * 36, y, 34, 18), (int)patch.layerWaveform == i, WaveShort[i])) {
                        patch.layerWaveform = (Waveform)i;
                        weapon.RackChanged();
                    }
                }
            }
        }
        else {
            SynthDrift drift = patch.synth.drift;
            string driftText = drift != null && drift.on
                ? "drifts " + drift.knob + " (" + ModuleDef.LfoWaveNames[Mathf.Clamp(drift.wave, 0, 3)] + ", " + drift.rate.ToString("0.0") + " Hz"
                  + (weapon.Modulator.DriftSynced ? ", synced to notes" : "") + ")"
                : "steady (no drift)";
            GUI.Label(new Rect(x, y, body.width, 18), driftText, small);
        }
        y += 22;

        // Row 2: envelope graph and the tone readout
        Rect graph = new Rect(x + 4, y + 4, 150, 46);
        HudDraw.Fill(new Rect(x, y, 158, 54), new Color(0f, 0f, 0f, 0.3f));
        DrawEnvelopeGraph(graph, weapon.Stats.Envelope, weapon.Runner);

        float rx = x + 168;
        PatchStats stats = weapon.Stats;
        ToneStats tone = stats.Tone;
        DrawHarshBar(new Rect(rx, y + 4, body.xMax - rx, 6), tone.harshness);
        string line1 = "harsh " + tone.harshness.ToString("0.00") + "   dmg ×" + tone.damageMultiplier.ToString("0.00")
                     + "   range " + stats.Range.ToString("0.0") + " m";
        string line2 = "crit " + (tone.critChance * 100f).ToString("0") + "%   pierce +" + tone.pierce
                     + "   est. DPS " + estimatedDps.ToString("0") + (weapon.WheelActive ? "   [WHEEL]" : "");
        GUI.Label(new Rect(rx, y + 12, body.xMax - rx, 16), line1, tiny);
        GUI.Label(new Rect(rx, y + 28, body.xMax - rx, 16), line2, tiny);
        y += 58;

        // Row 3: knobs
        for (int i = 0; i < slot.defs.Length; i++)
            DrawKnob(slot, i, new Rect(x + i * KnobCell, y, KnobCell - 4, 64), false);
    }

    // A knob as a row of notches: dim outside the window, amber inside, bright at the set notch,
    // violet where a modulator has it now. Click a notch (or scroll) to set it while editing;
    // [+] at either end widens the window for a spare part.
    void DrawKnob(DeviceSlot slot, int i, Rect cell, bool showEnds) {
        KnobDef def = slot.defs[i];
        int count = slot.NotchCount(i);
        Vector2Int window = slot.Window(i);
        int set = slot.BaseNotch(i);
        float live = slot.liveNotch[i];
        bool moved = Mathf.Abs(live - set) > 0.01f;

        GUI.Label(new Rect(cell.x, cell.y, cell.width, 16), def.label, showEnds ? small : smallCenter);
        float arrow = CanUpgrade ? 12f : 0f;
        float pipsWidth = cell.width - arrow * 2f;
        float pip = Mathf.Min(12f, pipsWidth / count);
        float px = cell.x + arrow + (pipsWidth - pip * count) * 0.5f;
        float py = cell.y + 20;
        Event e = Event.current;
        for (int n = 0; n < count; n++) {
            Rect r = new Rect(px + n * pip + 1, py, pip - 2, 10);
            bool inside = n >= window.x && n <= window.y;
            HudDraw.Fill(r, n == set ? PipSet : inside ? PipWindow : PipOff);
            if (CanEdit && inside && e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition) && drag == Drag.None) {
                slot.SetNotch(i, n);
                weapon.KnobsChanged();
                e.Use();
            }
        }
        // Where modulation has it this frame
        HudDraw.Fill(new Rect(px + live * pip + 1, py + 12, pip - 2, 3), moved ? ModColor : new Color(1f, 1f, 1f, 0.25f));

        if (CanUpgrade && slot.knobs[i].LaidOut && !def.fullRange) {
            DrawWiden(slot, i, new Rect(cell.x, py - 2, arrow, 14), -1);
            DrawWiden(slot, i, new Rect(cell.x + cell.width - arrow, py - 2, arrow, 14), +1);
        }

        string value = def.Display(slot.ValueAt(i, live), Mathf.RoundToInt(live));
        GUI.Label(new Rect(cell.x, py + 15, cell.width, 16), value, moved ? ModLabel : (showEnds ? small : smallCenter));
        if (showEnds && !string.IsNullOrEmpty(def.lowEnd))
            GUI.Label(new Rect(cell.x, py + 30, cell.width, 28), "◂ " + def.lowEnd + "\n▸ " + def.highEnd, tiny);

        Rect hit = new Rect(cell.x, cell.y, cell.width, 34);
        if (CanEdit && e.type == EventType.ScrollWheel && hit.Contains(e.mousePosition) && drag == Drag.None) {
            slot.SetNotch(i, set - (int)Mathf.Sign(e.delta.y));
            weapon.KnobsChanged();
            e.Use();
        }
    }

    bool CanUpgrade => RackRules.CanEdit;

    void DrawWiden(DeviceSlot slot, int i, Rect r, int side) {
        SynthTuning tuning = weapon.Tuning;
        Knob knob = slot.knobs[i];
        if (!knob.CanWiden(side, slot.NotchCount(i), tuning.maxWindowNotches) || RackLayout.DevFullRange)
            return;
        bool affordable = RackRules.DevFreeUpgrades || weapon.Inventory.spareParts >= tuning.widenCost;
        Color previous = GUI.color;
        GUI.color = affordable ? Color.white : new Color(1f, 1f, 1f, 0.35f);
        if (GUI.Button(r, "+", button) && affordable) {
            knob.Widen(side, slot.NotchCount(i), tuning.maxWindowNotches);
            if (!RackRules.DevFreeUpgrades)
                weapon.Inventory.spareParts -= tuning.widenCost;
            weapon.RackChanged();
        }
        GUI.color = previous;
    }

    void DrawMiniPips(DeviceSlot slot, int i, Rect r) {
        int count = slot.NotchCount(i);
        Vector2Int window = slot.Window(i);
        float w = r.width / count;
        int live = Mathf.RoundToInt(slot.liveNotch[i]);
        for (int n = 0; n < count; n++) {
            Color c = n == live ? (live != slot.BaseNotch(i) ? ModColor : PipSet) : (n >= window.x && n <= window.y ? new Color(1f, 0.75f, 0.3f, 0.3f) : new Color(1f, 1f, 1f, 0.06f));
            HudDraw.Fill(new Rect(r.x + n * w + 0.5f, r.y, w - 1f, r.height), c);
        }
    }

    GUIStyle ModLabel {
        get {
            if (modLabel == null) {
                modLabel = new GUIStyle(smallCenter);
                modLabel.normal.textColor = ModColor;
            }
            return modLabel;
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

    // ---------------------------------------------------------------- case (inventory)

    float DrawInventory(float x, float top) {
        ModuleInventory inventory = weapon.Inventory;
        GUI.Label(new Rect(x, top, 70, InventorySlotHeight), "Case\n" + inventory.Count + "/" + inventory.Capacity, small);
        x += 70;
        if (inventoryRects.Length != inventory.Capacity)
            inventoryRects = new Rect[inventory.Capacity];

        Event e = Event.current;
        for (int i = 0; i < inventory.Capacity; i++) {
            Rect rect = new Rect(x, top, InventorySlotWidth, InventorySlotHeight);
            inventoryRects[i] = rect;
            ModuleInstance module = inventory.Get(i);
            bool hot = IsModuleDrag && rect.Contains(mouse);
            bool beingDragged = drag == Drag.InventoryModule && dragFrom == i;
            bool mergeable = hot && module != null && ModuleInventory.CanMerge(DraggedModule, module);

            if (module != null && !beingDragged) {
                ModuleDef def = weapon.Tuning.GetModule(module.kind);
                HudDraw.Fill(rect, module.IsModulator ? ModHeader : EffectHeader);
                HudDraw.Fill(new Rect(rect.x, rect.y, rect.width, 3), RarityInfo.DisplayColor(module.rarity));
                GUI.Label(rect, def.displayName + "\n" + module.rarity + (module.Upgrades(weapon.Tuning) > 0 ? " +" + module.Upgrades(weapon.Tuning) : ""), smallCenter);
            }
            else {
                HudDraw.Fill(rect, new Color(0f, 0f, 0f, 0.35f));
            }
            HudDraw.Outline(rect, mergeable ? new Color(1f, 0.85f, 0.3f) : hot ? DropOk : Dim, mergeable ? 2f : 1f);

            if (CanEdit && module != null && e.type == EventType.MouseDown && rect.Contains(e.mousePosition)) {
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
            x += InventorySlotWidth + 4;
        }

        // Spare synths
        x += 8;
        for (int i = 0; i < inventory.SynthCapacity; i++) {
            Rect rect = new Rect(x, top, InventorySlotWidth + 20, InventorySlotHeight);
            SynthUnit unit = inventory.GetSynth(i);
            HudDraw.Fill(rect, unit != null ? SynthHeader : new Color(0f, 0f, 0f, 0.35f));
            HudDraw.Outline(rect, Dim);
            GUI.Label(rect, unit != null ? unit.name + "\n" + weapon.Tuning.GetShape(unit.shape).displayName + " · " + unit.waveform : "spare synth", smallCenter);
            if (CanEdit && unit != null && e.type == EventType.MouseDown && rect.Contains(e.mousePosition)) {
                if (e.button == 1 && e.shift) {
                    inventory.TakeSynth(i);
                    Flash("Discarded " + unit.name);
                }
                else {
                    SynthUnit playing = SynthUnit.From(weapon.Patch);
                    inventory.TakeSynth(i);
                    unit.ApplyTo(weapon.Patch);
                    inventory.AddSynth(playing);
                    weapon.RackChanged();
                    Flash("Playing " + unit.name);
                }
                e.Use();
            }
            x += rect.width + 4;
        }

        // Spare parts and the salvage bin
        x += 8;
        salvageRect = new Rect(x, top, 104, InventorySlotHeight);
        bool salvageHot = IsModuleDrag && salvageRect.Contains(mouse);
        HudDraw.Fill(salvageRect, new Color(0.3f, 0.2f, 0.15f, salvageHot ? 0.9f : 0.6f));
        HudDraw.Outline(salvageRect, salvageHot ? DropOk : Dim);
        GUI.Label(salvageRect, "salvage bin\nparts: " + inventory.spareParts, smallCenter);
        return x + salvageRect.width;
    }

    // ---------------------------------------------------------------- dragging

    bool IsModuleDrag => drag != Drag.None;

    ModuleInstance DraggedModule {
        get {
            if (drag == Drag.RackModule)
                return weapon.Patch.rack.ModuleAt(dragFrom);
            if (drag == Drag.InventoryModule)
                return weapon.Inventory.Get(dragFrom);
            if (drag == Drag.WheelModule)
                return weapon.Patch.HasWheel ? weapon.Patch.wheel : null;
            return null;
        }
    }

    bool DropAllowed(int gap) {
        Rack rack = weapon.Patch.rack;
        if (drag == Drag.RackModule)
            return rack.Clone().Move(dragFrom, gap);
        if (drag == Drag.InventoryModule || drag == Drag.WheelModule)
            return rack.CanInsert(DraggedModule, gap);
        return false;
    }

    void HandleDragEvents(Event e) {
        if (drag == Drag.None)
            return;
        if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) {
            Drop(e.mousePosition);
            drag = Drag.None;
            e.Use();
        }
    }

    void Drop(Vector2 at) {
        Rack rack = weapon.Patch.rack;
        ModuleInventory inventory = weapon.Inventory;
        SynthPatch patch = weapon.Patch;
        ModuleInstance dragged = DraggedModule;
        if (dragged == null)
            return;
        bool changed = false;

        // Salvage bin
        if (salvageRect.Contains(at)) {
            int parts = ModuleInventory.SalvageValue(dragged);
            if (drag == Drag.InventoryModule)
                inventory.Salvage(dragFrom);
            else if (drag == Drag.RackModule)
                inventory.spareParts += rack.RemoveAt(dragFrom) != null ? parts : 0;
            else if (drag == Drag.WheelModule) {
                patch.wheel = null;
                inventory.spareParts += parts;
            }
            Flash("Salvaged for " + parts + " spare part" + (parts == 1 ? "" : "s"));
            weapon.RackChanged();
            return;
        }

        // Mod Wheel box: modulators only; whatever was there goes back where this came from
        if (wheelRect.Contains(at) && drag != Drag.WheelModule) {
            if (!dragged.IsModulator) {
                Flash("Only an LFO or an Envelope fits the Mod Wheel");
                return;
            }
            ModuleInstance old = patch.HasWheel ? patch.wheel : null;
            if (drag == Drag.InventoryModule) {
                inventory.Take(dragFrom);
                if (old != null)
                    inventory.Put(dragFrom, old);
            }
            else {
                int device = dragFrom;
                if (old != null)
                    rack.Replace(device, old, out _);
                else
                    rack.RemoveAt(device);
            }
            patch.wheel = dragged;
            dragged.wheelTarget = false;
            weapon.RackChanged();
            return;
        }

        int gap = -1;
        for (int g = 0; g <= weapon.Layout.devices.Count && g < gapRects.Length; g++) {
            if (gapRects[g].Contains(at))
                gap = g;
        }
        if (gap < 0 && placeholderRect.Contains(at))
            gap = rack.DeviceCount;

        if (gap >= 0) {
            if (drag == Drag.RackModule)
                changed = rack.Move(dragFrom, gap);
            else if (drag == Drag.InventoryModule)
                changed = RackEditing.Equip(inventory, dragFrom, rack, gap);
            else if (rack.Insert(dragged, gap)) {
                patch.wheel = null;
                changed = true;
            }
            if (!changed)
                Flash(!dragged.IsModulator && gap <= rack.synthIndex
                    ? "Only modulators can go in front of the synth" : rack.IsFull ? "Rack is full (" + rack.Capacity + " modules)" : "Can't go there");
            if (changed)
                weapon.RackChanged();
            return;
        }

        for (int i = 0; i < inventoryRects.Length; i++) {
            if (!inventoryRects[i].Contains(at))
                continue;
            ModuleInstance occupant = inventory.Get(i);
            if (drag == Drag.InventoryModule) {
                if (dragFrom != i && ModuleInventory.CanMerge(dragged, occupant)) {
                    inventory.Merge(dragFrom, i);
                    Flash("Merged into a " + occupant.rarity + " " + weapon.Tuning.GetModule(occupant.kind).displayName);
                }
                else {
                    inventory.Swap(dragFrom, i);
                }
            }
            else if (drag == Drag.RackModule) {
                if (ModuleInventory.CanMerge(dragged, occupant)) {
                    rack.RemoveAt(dragFrom);
                    ModuleInventory.MergeInto(dragged, occupant);
                    Flash("Merged into a " + occupant.rarity + " " + weapon.Tuning.GetModule(occupant.kind).displayName);
                    changed = true;
                }
                else {
                    changed = RackEditing.Stash(rack, dragFrom, inventory, i);
                    if (!changed)
                        Flash("Can't swap that in there");
                }
            }
            else if (drag == Drag.WheelModule) {
                if (occupant == null) {
                    inventory.Put(i, dragged);
                    patch.wheel = null;
                    changed = true;
                }
                else if (occupant.IsModulator) {
                    inventory.Put(i, dragged);
                    patch.wheel = occupant;
                    changed = true;
                }
            }
            if (changed)
                weapon.RackChanged();
            return;
        }

        for (int d = 0; d < weapon.Layout.devices.Count; d++) {
            if (!deviceRects[d].Contains(at) || drag != Drag.InventoryModule)
                continue;
            ModuleInstance target = rack.ModuleAt(d);
            if (ModuleInventory.CanMerge(dragged, target)) {
                inventory.Take(dragFrom);
                ModuleInventory.MergeInto(dragged, target);
                Flash("Merged into a " + target.rarity + " " + weapon.Tuning.GetModule(target.kind).displayName);
                changed = true;
            }
            else {
                changed = RackEditing.SwapIn(inventory, dragFrom, rack, d);
                if (!changed)
                    Flash(rack.IsSynth(d) ? "The synth stays (swap synths from the case)" : "Only modulators can go in front of the synth");
            }
            if (changed)
                weapon.RackChanged();
            return;
        }
    }

    void DrawDragGhost() {
        ModuleInstance module = DraggedModule;
        if (module == null)
            return;
        ModuleDef def = weapon.Tuning.GetModule(module.kind);
        Rect rect = new Rect(mouse.x - 50, mouse.y - 14, 100, 28);
        HudDraw.Fill(rect, module.IsModulator ? ModHeader : EffectHeader);
        HudDraw.Outline(rect, RarityInfo.DisplayColor(module.rarity), 2f);
        GUI.Label(rect, def.displayName, smallCenter);
    }

    // ---------------------------------------------------------------- dev panel

    void DrawDevPanel(Rect area) {
        Faceplate.Panel(area);
        GUILayout.BeginArea(Faceplate.Inset(area, 12f));
        devScroll = GUILayout.BeginScrollView(devScroll);
        GUILayout.Label("DEV (" + devKey + ")", header);
        DrawPlayerCheats();
        bool stages = GUILayout.Toggle(weapon.SignalStages, " Signal Stages rules (" + weapon.Tuning.stageSlots + " slots)", toggle);
        if (stages != weapon.SignalStages)
            weapon.SignalStages = stages;

        GUILayout.Label("Spawn parts", small);
        spawnRarity = (Rarity)GUILayout.SelectionGrid((int)spawnRarity, Enum.GetNames(typeof(Rarity)), 4, button);
        spawnRandom = GUILayout.Toggle(spawnRandom, " Random knob windows (off = centred)", toggle);
        spawnAsPickup = GUILayout.Toggle(spawnAsPickup, " Drop at my feet (hotswap) instead of the case", toggle);
        var kinds = (ModuleKind[])Enum.GetValues(typeof(ModuleKind));
        for (int i = 0; i < kinds.Length; i += 3) {
            GUILayout.BeginHorizontal();
            for (int k = i; k < Mathf.Min(i + 3, kinds.Length); k++) {
                if (GUILayout.Button(kinds[k].ToString(), button))
                    Spawn(kinds[k]);
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.BeginHorizontal();
        spawnDrifting = GUILayout.Toggle(spawnDrifting, " drifting", toggle);
        if (GUILayout.Button("Synth", button))
            SpawnSynth();
        GUILayout.EndHorizontal();
        RunWorkshop.SynthDropsKeepShape = GUILayout.Toggle(RunWorkshop.SynthDropsKeepShape, " Found synths keep my shape", toggle);
        RunWorkshop.RewardDrops = GUILayout.Toggle(RunWorkshop.RewardDrops, " A part drops when a room is cleared", toggle);

        GUILayout.Space(6);
        GUILayout.Label("Workbench rules", small);
        RackRules.DevEditAnywhere = GUILayout.Toggle(RackRules.DevEditAnywhere, " Edit the rack anywhere", toggle);
        RackRules.DevFreeUpgrades = GUILayout.Toggle(RackRules.DevFreeUpgrades, " Widening is free", toggle);
        RackRules.DevFreeSynth = GUILayout.Toggle(RackRules.DevFreeSynth, " Change shape / waveforms by hand", toggle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Bench here", button))
            PlaceBench();
        if (GUILayout.Button("+3 spare parts", button))
            weapon.Inventory.spareParts += 3;
        GUILayout.EndHorizontal();
        bool full = GUILayout.Toggle(RackLayout.DevFullRange, " Every notch open (ignore windows)", toggle);
        if (full != RackLayout.DevFullRange) {
            RackLayout.DevFullRange = full;
            weapon.RackChanged();
        }
        RackModulator.Quantize = !GUILayout.Toggle(!RackModulator.Quantize, " Smooth modulation (off = whole notches)", toggle);
        if (weapon.Patch.synth.drift != null && weapon.Patch.synth.drift.on) {
            bool sync = GUILayout.Toggle(weapon.Patch.synth.drift.keySync, " Drift restarts on every note", toggle);
            if (sync != weapon.Patch.synth.drift.keySync) {
                weapon.Patch.synth.drift.keySync = sync;
                weapon.RackChanged();
            }
        }
        pauseWhileExpanded = GUILayout.Toggle(pauseWhileExpanded, " Pause while the rack is open", toggle);

        GUILayout.Space(6);
        GUILayout.Label("Boss rewards", small);
        bool sub = GUILayout.Toggle(weapon.Patch.subOsc, " Sub-oscillator", toggle);
        if (sub != weapon.Patch.subOsc) {
            weapon.Patch.subOsc = sub;
            weapon.RackChanged();
        }
        GUILayout.BeginHorizontal();
        GUILayout.Label("Extra rack slots " + weapon.Patch.extraSlots + " (rack " + weapon.Patch.rack.Capacity + ")", small);
        if (GUILayout.Button("-", button) && weapon.Patch.extraSlots > 0) {
            weapon.Patch.extraSlots--;
            weapon.RackChanged();
        }
        if (GUILayout.Button("+", button) && Rack.DefaultCapacity + weapon.Patch.extraSlots < Rack.ClassicMaxCapacity) {
            weapon.Patch.extraSlots++;
            weapon.RackChanged();
        }
        GUILayout.EndHorizontal();
        GUILayout.Label("Patch cable: button on each modulator while this panel is open.", tiny);
        if (GUILayout.Button("Clear case", button)) {
            for (int i = 0; i < weapon.Inventory.Capacity; i++)
                weapon.Inventory.Take(i);
        }

        GUILayout.Space(6);
        DrawMusicPlayer();
        GUILayout.EndScrollView();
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
            if (Choice(GUILayoutUtility.GetRect(DevWidth - 40, 22), on, tracks[i].name))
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
        MelodyNote next = sequencer.Peek(ms + lookahead, weapon.ArpeggioReversed);
        int group = melody.GroupAt(ms + lookahead);
        if (group < 0)
            group = sequencer.Group >= 0 ? sequencer.Group : 0;
        var chord = new System.Text.StringBuilder();
        for (int i = 0; i < melody.GroupSize(group); i++) {
            MelodyNote n = melody.Note(group, i);
            bool isNext = n.midiNote == next.midiNote && n.startMs == next.startMs;
            chord.Append(isNext ? "[" + MelodyTrack.NoteName(n.midiNote) + "]" : MelodyTrack.NoteName(n.midiNote)).Append(' ');
        }
        GUILayout.Label("Melody now: " + chord.ToString().TrimEnd() + "   next shot: " + MelodyTrack.NoteName(next.midiNote)
                        + (weapon.ArpeggioReversed ? "  (arp reversed)" : ""), small);
        float hz = weapon.CurrentVoice.pitchHz;
        GUILayout.Label("Weapon: " + (weapon.MelodyHz > 0f ? MelodyTrack.NoteName(Mathf.RoundToInt(69f + 12f * Mathf.Log(weapon.MelodyHz / 440f, 2f))) : "patch") + "  " + hz.ToString("0") + " Hz", tiny);
    }

    Vector2 PlayerSpot(float ahead) {
        Vector2 at = weapon.transform.position;
        return at + weapon.AimDirection * ahead;
    }

    void Spawn(ModuleKind kind) {
        ModuleDef def = weapon.Tuning.GetModule(kind);
        ModuleInstance module = spawnRandom
            ? ModuleInstance.Roll(def, spawnRarity, rng, weapon.Tuning)
            : ModuleInstance.Create(def, spawnRarity, weapon.Tuning);
        if (spawnAsPickup)
            PartPickup.Drop(module, PlayerSpot(1.6f), weapon.Tuning);
        else if (!weapon.Inventory.Add(module))
            Flash("The case is full");
    }

    void SpawnSynth() {
        EnvelopeShapeKind? shape = RunWorkshop.SynthDropsKeepShape ? weapon.Patch.shape : (EnvelopeShapeKind?)null;
        SynthUnit unit = SynthUnit.Roll(rng, weapon.Tuning, shape, spawnDrifting ? 1f : 0f);
        if (spawnAsPickup)
            PartPickup.Drop(unit, PlayerSpot(1.6f));
        else if (!weapon.Inventory.AddSynth(unit))
            Flash("No room for another synth in the case");
    }

    void PlaceBench() {
        Vector2 at = RunWorkshop.FreeSpot(PlayerSpot(2.5f), PlayerSpot(2.5f));
        Workbench.Create(at, null);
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
        small = Faceplate.Label(11, Faceplate.Br5, TextAnchor.MiddleLeft, true);
        smallCenter = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.MiddleCenter, true);
        tiny = Faceplate.Label(11, Faceplate.Tw6, TextAnchor.UpperLeft, true);
        button = Faceplate.Button(11);
        buttonLit = Faceplate.Button(11, true);
        toggle = Faceplate.Toggle(11);
        header = Faceplate.Label(13, Faceplate.Br5);
        chip = Faceplate.Label(12, Faceplate.Br6, TextAnchor.MiddleCenter);
        meta = Faceplate.Label(11, Faceplate.Tw6);
        statName = Faceplate.Readout(10, Faceplate.Tw5);
        lcdText = Faceplate.Readout(12, Faceplate.Le3);
        flash = Faceplate.Label(14, Faceplate.Pe2);
    }
}
