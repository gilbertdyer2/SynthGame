using System;
using UnityEngine;

// The rack HUD: input, editing rules, drag and drop and the dev panel. What it draws is in
// RackHUD.Views.cs: the synth bar in a fight (bottom centre: the Mod Wheel, then each device
// with its live dial, LEDs that blink as the device touches a note, the synth's envelope) and
// the workbench view (Tab, or by itself at a bench): the chain large, notch dials, patch
// cables, the case. Editing follows RackRules: anywhere for now (with the dev toggle off: in a run
// only at a workbench, anywhere in the practice arena and the tutorial). While editing:
//  - click a notch inside the window (or scroll on the dial) to set it; [+] beside a dial
//    widens its window by a notch for a spare part
//  - drag a module by its header into a gap to reorder it, onto the case to stash it, onto the
//    Mod Wheel to put a modulator there, onto the salvage bin to break it down; drag from the
//    case into a gap to equip, onto a module to swap, onto an identical module (same type and
//    rarity) to merge them a rarity up. Right-click stashes / equips
//  - click a modulator's (or the Mod Wheel's) OUT jack, then a knob's IN jack, to patch it there
//  - click a spare synth in the case (or drag it onto the synth) to play it (yours goes into its
//    place); drag the synth by its header onto the case's synth slots to stash it
//  - drag a module or a synth off the HUD (anywhere that isn't a panel) to leave it on the ground
//    in front of you, as a part to pick up again; without a synth nothing plays
// F1 opens the dev panel down the right third of the screen (and turns on DevMode for the session),
// in foldable groups: player cheats (noclip, no damage, Hide HUD, also F2), rooms (enemies wait in
// the room or spawn in), playing with the music (aim sweep, note and enemy
// quantize, the music player), spawning parts, rack and workbench rules (incl. the Signal Stages
// switch), boss rewards and the tutorial. Hovering a device or a part in the case shows what it
// does in numbers (RackHUD.Hover.cs); the quantize control sits at the bar's right end.
public partial class RackHUD : MonoBehaviour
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
    const float DevMinWidth = 360f;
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

    enum Drag { None, RackModule, InventoryModule, WheelModule, RackSynth, CaseSynth }

    Drag drag;
    int dragFrom;            // rack device or inventory slot
    Vector2 mouse;

    // Hit areas from the last repaint, GUI space
    Rect[] gapRects = new Rect[MaxDevices + 2];
    Rect[] deviceRects = new Rect[MaxDevices + 1];
    Rect[] inventoryRects = new Rect[0];
    Rect[] synthRects = new Rect[0];
    // Every panel drawn this frame: a drag let go outside all of them leaves the part on the ground
    readonly System.Collections.Generic.List<Rect> uiRects = new System.Collections.Generic.List<Rect>();
    Rect placeholderRect, wheelRect, salvageRect;
    Rect blockRect, devRect;
    float guiScale = 1f;
    bool clickBlocked;
    bool wasAtBench;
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
    float devWidth = DevMinWidth;
    // Dev panel groups: open or folded
    readonly bool[] devOpen = { true, true, false, false, false, true, false, false };

    GUIStyle sectionHead, sectionBox;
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
        // The game starts on the synth bar; Tab (or a workbench) opens the rack
        wasAtBench = RackRules.AtBench;
        expanded = false;
    }

    void OnEnable() {
        if (weapon != null)
            weapon.Fired += OnFired;
    }

    void OnDisable() {
        BenchOpen = false;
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
        if (Input.GetKeyDown(devKey)) {
            DevMode.Unlock();
            if (LaunchMenu.Current == null || !LaunchMenu.Current.IsOpen)
                devPanel = !devPanel;
        }
        if (Input.GetKeyDown(hideHudKey))
            HudVisibility.Toggle();
        WatchForNewModules();

        // The rack opens by itself at a workbench and closes again when you leave; anywhere else
        // (practice arena, tutorial) it stays on the synth bar until Tab
        bool atBench = RackRules.AtBench;
        if (atBench != wasAtBench)
            expanded = atBench;
        wasAtBench = atBench;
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

        EnsureViewStyles();
        guiScale = scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));

        Event e = Event.current;
        mouse = e.mousePosition;
        uiRects.Clear();
        BeginHover();
        if (!CanEdit && drag != Drag.None)
            drag = Drag.None;

        // Hide HUD: no strip (the dev panel still opens on F1, to bring it back)
        if (HudVisibility.Hidden) {
            blockRect = Rect.zero;
            BenchOpen = false;
            if (devPanel) {
                devRect = DevRect(width, height, height - Margin);
                DrawDevPanelUnscaled(devRect);
            }
            return;
        }

        if (expanded)
            DrawBench(width, height);
        else
            DrawBar(width, height);

        if (Time.unscaledTime < messageUntil)
            Faceplate.Engraved(new Rect(blockRect.x, blockRect.y - 24, 900, 20), message, flash);

        if (devPanel) {
            // Down the right third, above the synth bar
            devRect = DevRect(width, height, expanded ? height - Margin : Mathf.Min(blockRect.y, height) - Margin);
            uiRects.Add(devRect);
            DrawDevPanelUnscaled(devRect);
        }

        HandleDragEvents(e);
        DrawDragGhost();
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

    // ---------------------------------------------------------------- case (inventory)

    // ---------------------------------------------------------------- dragging

    bool IsModuleDrag => drag == Drag.RackModule || drag == Drag.InventoryModule || drag == Drag.WheelModule;
    bool IsSynthDrag => drag == Drag.RackSynth || drag == Drag.CaseSynth;

    // The synth being dragged: the equipped one or a spare in the case
    SynthUnit DraggedSynth {
        get {
            if (drag == Drag.RackSynth)
                return weapon.Patch.HasSynth ? SynthUnit.From(weapon.Patch) : null;
            if (drag == Drag.CaseSynth)
                return weapon.Inventory.GetSynth(dragFrom);
            return null;
        }
    }

    bool OverUi(Vector2 at) {
        foreach (Rect r in uiRects)
            if (r.Contains(at))
                return true;
        return false;
    }

    // Where a part let go of off the HUD lands: a little way toward the cursor, on free floor
    Vector2 GroundDropSpot() {
        Vector2 feet = weapon.transform.position;
        return RunWorkshop.FreeSpot(PlayerSpot(1.6f), feet, 0.5f);
    }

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
        if (IsSynthDrag) {
            DropSynth(at);
            return;
        }
        Rack rack = weapon.Patch.rack;
        ModuleInventory inventory = weapon.Inventory;
        SynthPatch patch = weapon.Patch;
        ModuleInstance dragged = DraggedModule;
        if (dragged == null)
            return;
        bool changed = false;

        // Off the HUD: onto the ground
        if (!OverUi(at)) {
            if (drag == Drag.InventoryModule)
                inventory.Take(dragFrom);
            else if (drag == Drag.RackModule)
                rack.RemoveAt(dragFrom);
            else if (drag == Drag.WheelModule)
                patch.wheel = null;
            dragged.wheelTarget = false;
            PartPickup.Drop(dragged, GroundDropSpot(), weapon.Tuning);
            Flash("Dropped " + weapon.Tuning.GetModule(dragged.kind).displayName);
            weapon.RackChanged();
            return;
        }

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

    // A synth let go of: onto the synth (or back on its own slot: a click) plays a spare, onto
    // the case's synth slots stashes the playing one, off the HUD leaves it on the ground
    void DropSynth(Vector2 at) {
        SynthPatch patch = weapon.Patch;
        ModuleInventory inventory = weapon.Inventory;
        SynthUnit dragged = DraggedSynth;
        if (dragged == null)
            return;
        int synthDevice = weapon.Layout.SynthIndex;
        bool onSynth = synthDevice >= 0 && synthDevice < deviceRects.Length && deviceRects[synthDevice].Contains(at);
        int onSlot = -1;
        for (int i = 0; i < synthRects.Length; i++)
            if (synthRects[i].Contains(at))
                onSlot = i;

        if (!OverUi(at)) {
            if (drag == Drag.CaseSynth)
                inventory.TakeSynth(dragFrom);
            else
                SynthUnit.TakeFrom(patch);
            PartPickup.Drop(dragged, GroundDropSpot());
            Flash("Dropped " + dragged.name + (patch.HasSynth ? "" : ": no synth, nothing plays"));
        }
        else if (drag == Drag.CaseSynth && (onSynth || onSlot == dragFrom)) {
            inventory.TakeSynth(dragFrom);
            SynthUnit playing = SynthUnit.TakeFrom(patch);
            dragged.ApplyTo(patch);
            if (playing != null)
                inventory.AddSynth(playing);
            Flash("Playing " + dragged.name);
        }
        else if (drag == Drag.RackSynth && onSlot >= 0) {
            SynthUnit spare = inventory.TakeSynth(onSlot);
            SynthUnit.TakeFrom(patch);
            inventory.AddSynth(dragged);
            if (spare != null)
                spare.ApplyTo(patch);
            Flash(spare != null ? "Playing " + spare.name : "Stashed " + dragged.name + ": no synth, nothing plays");
        }
        else {
            return;
        }
        synthKnobShown = -1;
        weapon.RackChanged();
    }

    void DrawDragGhost() {
        SynthUnit synth = DraggedSynth;
        if (synth != null) {
            Rect box = new Rect(mouse.x - 60, mouse.y - 14, 120, 28);
            HudDraw.Fill(box, SynthHeader);
            HudDraw.Outline(box, Faceplate.Le3, 2f);
            GUI.Label(box, synth.name, smallCenter);
            return;
        }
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

    Rect DevRect(float width, float height, float bottom) {
        devWidth = Mathf.Max(DevMinWidth, width / 3f - Margin);
        float top = Margin;
        return new Rect(width - devWidth - Margin, top, devWidth, Mathf.Max(200f, bottom - top));
    }

    // The dev panel is a scrolling layout area, and IMGUI misplaces clicks inside clipped areas
    // under a scaled GUI.matrix (e.g. a maximized game view), so it is drawn in screen pixels:
    // the matrix is reset and its styles and sizes are scaled instead (`ds`)
    float ds = 1f;
    float lastDevScale = -1f;
    GUIStyle[] unscaledStyles;

    void DrawDevPanelUnscaled(Rect scaledArea) {
        Matrix4x4 matrix = GUI.matrix;
        ds = guiScale;
        var area = new Rect(scaledArea.x * ds, scaledArea.y * ds, scaledArea.width * ds, scaledArea.height * ds);
        GUIStyle[] scaled = DevStyles(ds);
        GUIStyle h = header, t = toggle, sm = small, ti = tiny, b = button, bl = buttonLit, sh = sectionHead, sb = sectionBox;
        header = scaled[0]; toggle = scaled[1]; small = scaled[2]; tiny = scaled[3];
        button = scaled[4]; buttonLit = scaled[5]; sectionHead = scaled[6]; sectionBox = scaled[7];
        GUI.matrix = Matrix4x4.identity;
        try {
            DrawDevPanel(area);
        }
        finally {
            GUI.matrix = matrix;
            header = h; toggle = t; small = sm; tiny = ti; button = b; buttonLit = bl; sectionHead = sh; sectionBox = sb;
            ds = 1f;
        }
    }

    GUIStyle[] DevStyles(float scale) {
        if (unscaledStyles != null && Mathf.Approximately(scale, lastDevScale))
            return unscaledStyles;
        lastDevScale = scale;
        GUIStyle S(GUIStyle source) {
            var style = new GUIStyle(source) { fontSize = Mathf.RoundToInt(source.fontSize * scale), fixedHeight = source.fixedHeight * scale };
            if (source != toggle)
                style.padding = new RectOffset(Mathf.RoundToInt(source.padding.left * scale), Mathf.RoundToInt(source.padding.right * scale),
                                               Mathf.RoundToInt(source.padding.top * scale), Mathf.RoundToInt(source.padding.bottom * scale));
            return style;
        }
        unscaledStyles = new[] { S(header), S(toggle), S(small), S(tiny), S(button), S(buttonLit), S(sectionHead), S(sectionBox) };
        return unscaledStyles;
    }

    void DrawDevPanel(Rect area) {
        Faceplate.Panel(area);
        Rect inner = Faceplate.Inset(area, 12f * ds);
        GUILayout.BeginArea(inner);
        devScroll = GUILayout.BeginScrollView(devScroll);
        GUILayout.Label("DEV (" + devKey + ")", header);

        if (Section(0, "Player")) {
            DrawPlayerCheats();
            EndSection();
        }

        if (Section(6, "Rooms")) {
            bool dormant = GameSettings.DormantEnemies;
            bool wait = GUILayout.Toggle(dormant, " Enemies wait in the room (off: every wave spawns in)", toggle);
            if (wait != dormant)
                GameSettings.DormantEnemies = wait;
            EndSection();
        }

        if (Section(1, "Play with the music")) {
            DrawMusicPlay();
            GUILayout.Space(6f * ds);
            DrawMusicPlayer();
            EndSection();
        }

        if (Section(7, "Sound")) {
            DrawSound();
            EndSection();
        }

        if (Section(2, "Spawn parts")) {
            spawnRarity = (Rarity)GUILayout.SelectionGrid((int)spawnRarity, Enum.GetNames(typeof(Rarity)), 4, button);
            spawnRandom = GUILayout.Toggle(spawnRandom, " Random knob windows (off = centred)", toggle);
            spawnAsPickup = GUILayout.Toggle(spawnAsPickup, " Drop at my feet (hotswap) instead of the case", toggle);
            var kinds = (ModuleKind[])Enum.GetValues(typeof(ModuleKind));
            for (int i = 0; i < kinds.Length; i += 4) {
                GUILayout.BeginHorizontal();
                for (int k = i; k < Mathf.Min(i + 4, kinds.Length); k++) {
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
            if (GUILayout.Button("Clear case", button)) {
                for (int i = 0; i < weapon.Inventory.Capacity; i++)
                    weapon.Inventory.Take(i);
            }
            EndSection();
        }

        if (Section(3, "Rack and workbench rules")) {
            bool stages = GUILayout.Toggle(weapon.SignalStages, " Signal Stages rules (" + weapon.Tuning.stageSlots + " slots)", toggle);
            if (stages != weapon.SignalStages)
                weapon.SignalStages = stages;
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
            GUILayout.Label("Patch cable: button on each modulator while this panel is open.", tiny);
            EndSection();
        }

        if (Section(4, "Boss rewards")) {
            bool sub = GUILayout.Toggle(weapon.Patch.subOsc, " Sub-oscillator", toggle);
            if (sub != weapon.Patch.subOsc) {
                weapon.Patch.subOsc = sub;
                weapon.RackChanged();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Extra rack slots " + weapon.Patch.extraSlots + " (rack " + weapon.Patch.rack.Capacity + ")", small);
            if (GUILayout.Button("-", button, GUILayout.Width(32f * ds)) && weapon.Patch.extraSlots > 0) {
                weapon.Patch.extraSlots--;
                weapon.RackChanged();
            }
            if (GUILayout.Button("+", button, GUILayout.Width(32f * ds)) && Rack.DefaultCapacity + weapon.Patch.extraSlots < Rack.ClassicMaxCapacity) {
                weapon.Patch.extraSlots++;
                weapon.RackChanged();
            }
            GUILayout.EndHorizontal();
            EndSection();
        }

        if (CompanionVoice.Instance != null && Section(5, "Tutorial")) {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(CompanionVoice.Instance.PanelOpen ? "Hide music box voice (F3)" : "Music box voice (F3)", button))
                CompanionVoice.Instance.PanelOpen = !CompanionVoice.Instance.PanelOpen;
            if (TutorialDirector.Active != null && GUILayout.Button("Next beat ( ] )", button))
                TutorialDirector.Active.SkipBeat();
            GUILayout.EndHorizontal();
            if (TutorialDirector.Active != null)
                GUILayout.Label("Tutorial: " + TutorialDirector.Active.Current + " · " + TutorialDirector.Active.Step, tiny);
            EndSection();
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // A foldable group: its header strip, then (when open) a darker box the caller fills and
    // closes with EndSection
    bool Section(int index, string title) {
        GUILayout.Space(5f * ds);
        // Lay out what the layout pass saw this frame: the click opens it from the next one
        bool open = devOpen[index];
        if (GUILayout.Button((open ? "−  " : "+  ") + title.ToUpper(), sectionHead))
            devOpen[index] = !open;
        if (open)
            GUILayout.BeginVertical(sectionBox);
        return open;
    }

    static void EndSection() {
        GUILayout.EndVertical();
    }

    // Aim sweep and the two quantize grids
    void DrawMusicPlay() {
        bool sweeping = weapon.AimSweep;   // the sliders follow from the next frame
        weapon.AimSweep = GUILayout.Toggle(weapon.AimSweep, " Aim sweep: turn the aim between notes to steer the melody", toggle);
        GUILayout.Label(sweeping
            ? "Clockwise on screen climbs the melody's tones, anticlockwise falls, still keeps the note (about "
              + weapon.Tuning.aimSweepStepDegrees.ToString("0") + "° a step, up to " + weapon.Tuning.aimSweepMaxSteps + "). RMB is only the Mod Wheel."
            : "Off: each note takes the next note of the melody's chord (RMB runs it backwards).", tiny);
        if (sweeping) {
            // Sensitivity: written into the weapon's tuning (a play-mode copy in the editor)
            SynthTuning t = weapon.Tuning;
            t.aimSweepStepDegrees = DevSlider("Degrees per step", t.aimSweepStepDegrees, 5f, 90f, "0", "°");
            t.aimSweepDeadzone = DevSlider("Dead zone", t.aimSweepDeadzone, 0f, 45f, "0", "°");
            t.aimSweepMaxSteps = Mathf.RoundToInt(DevSlider("Most steps a note", t.aimSweepMaxSteps, 1f, 6f, "0", ""));
            if (GUILayout.Button("Reset sensitivity (35° / 12° / 3)", button)) {
                t.aimSweepStepDegrees = 35f;
                t.aimSweepDeadzone = 12f;
                t.aimSweepMaxSteps = 3;
            }
        }
        GUILayout.Space(4f * ds);
        GUILayout.Label("Note quantize: presses wait for the grid, notes pressed together play together", small);
        weapon.Quantize = GridChoice(weapon.Quantize);
        GUILayout.Label("Enemy quantize: attacks land on the grid (the hit, not the wind-up)", small);
        EnemyBeat.Quantize = GridChoice(EnemyBeat.Quantize);
    }

    // A labelled slider row with its value
    float DevSlider(string label, float value, float min, float max, string format, string unit) {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, small, GUILayout.Width(130f * ds));
        value = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
        GUILayout.Label(value.ToString(format) + unit, small, GUILayout.Width(44f * ds));
        GUILayout.EndHorizontal();
        return value;
    }

    NoteValue GridChoice(NoteValue value) {
        GUILayout.BeginHorizontal();
        float w = (devWidth - 60f) * ds / BeatGrid.Values.Length;
        foreach (NoteValue v in BeatGrid.Values) {
            if (Choice(GUILayoutUtility.GetRect(w, 22f * ds, GUILayout.Width(w)), v == value, BeatGrid.Label(v)))
                value = v;
        }
        GUILayout.EndHorizontal();
        return value;
    }

    static readonly float[] NoclipSpeeds = { 1f, 2f, 4f };

    // Noclip, no damage, Hide HUD
    void DrawPlayerCheats() {
        PlayerController player = weapon.GetComponent<PlayerController>();
        if (player != null) {
            bool wasNoclip = player.Noclip;   // the speed row follows from the next frame
            bool noclip = GUILayout.Toggle(player.Noclip, " Noclip: through walls, no damage, no fights", toggle);
            if (noclip != player.Noclip)
                player.Noclip = noclip;
            if (wasNoclip) {
                GUILayout.BeginHorizontal();
                GUILayout.Label("   speed", small, GUILayout.Width(60f * ds));
                foreach (float speed in NoclipSpeeds) {
                    bool on = Mathf.Approximately(player.NoclipSpeed, speed);
                    if (Choice(GUILayoutUtility.GetRect(50f * ds, 20f * ds), on, "x" + speed.ToString("0")))
                        player.NoclipSpeed = speed;
                }
                GUILayout.EndHorizontal();
            }
            player.GodMode = GUILayout.Toggle(player.GodMode, " No damage", toggle);
        }
        bool hide = GUILayout.Toggle(HudVisibility.Hidden, " Hide HUD (" + hideHudKey + ")", toggle);
        if (hide != HudVisibility.Hidden)
            HudVisibility.Set(hide);
        GUILayout.Space(6f * ds);
    }

    // Dev music player: switch tracks and watch which melody note the next shot will play
    void DrawMusicPlayer() {
        MusicConductor music = MusicConductor.Active;
        if (music == null) {
            GUILayout.Label("No MusicConductor in the scene.", tiny);
            return;
        }

        MusicTrack[] tracks = music.Tracks;
        for (int i = 0; i < tracks.Length; i++) {
            bool on = music.Playing && music.CurrentIndex == i;
            if (Choice(GUILayoutUtility.GetRect((devWidth - 60f) * ds, 22f * ds), on, tracks[i].name))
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
        MelodyNote next = weapon.AimSweep
            ? sequencer.PeekContour(ms + lookahead, weapon.SweepSteps, weapon.LastMidi, weapon.SweepPoolMs)
            : sequencer.Peek(ms + lookahead, weapon.ArpeggioReversed);
        int group = melody.GroupAt(ms + lookahead);
        if (group < 0)
            group = sequencer.Group >= 0 ? sequencer.Group : 0;
        var chord = new System.Text.StringBuilder();
        for (int i = 0; i < melody.GroupSize(group); i++) {
            MelodyNote n = melody.Note(group, i);
            bool isNext = n.midiNote == next.midiNote;
            chord.Append(isNext ? "[" + MelodyTrack.NoteName(n.midiNote) + "]" : MelodyTrack.NoteName(n.midiNote)).Append(' ');
        }
        GUILayout.Label("Melody now: " + chord.ToString().TrimEnd() + "   next shot: " + MelodyTrack.NoteName(next.midiNote)
                        + (weapon.AimSweep ? "  (sweep " + (weapon.SweepSteps >= 0 ? "+" : "") + weapon.SweepSteps + ")" : weapon.ArpeggioReversed ? "  (arp reversed)" : ""), small);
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
        sectionHead = Faceplate.Button(12);
        sectionHead.alignment = TextAnchor.MiddleLeft;
        sectionHead.fixedHeight = 24f;
        sectionHead.padding = new RectOffset(8, 8, 2, 2);
        sectionBox = new GUIStyle { padding = new RectOffset(8, 8, 6, 8), margin = new RectOffset(0, 0, 0, 2) };
        sectionBox.normal.background = SolidTexture(new Color(Faceplate.Tw0.r, Faceplate.Tw0.g, Faceplate.Tw0.b, 0.55f));
    }

    static Texture2D SolidTexture(Color color) {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
