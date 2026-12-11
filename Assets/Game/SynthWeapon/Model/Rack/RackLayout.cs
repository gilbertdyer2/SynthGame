using System.Collections.Generic;
using UnityEngine;

// One device in a resolved rack: its knob defs, the knob states it owns (shared with the
// patch, so edits write straight through) and each knob's live notch this frame (its set notch
// plus whatever modulators, drift or the Mod Wheel add). A module's hidden parameters follow
// the live notch of its one trade-off knob.
public class DeviceSlot
{
    public string name;
    public bool isSynth;
    public ModuleInstance module;   // null for the synth
    public ModuleDef def;           // null for the synth
    public KnobDef[] defs;
    public Knob[] knobs;
    public float[] liveNotch;
    // Live knob values (from liveNotch), kept in step by ResetLive / SetLiveNotch
    public float[] live;
    public Rarity rarity;
    // Position in Rack device order
    public int device;

    readonly SynthTuning tuning;

    public ModuleKind Kind => module != null ? module.kind : ModuleKind.Lfo;
    public bool IsLfo => module != null && module.kind == ModuleKind.Lfo;
    public bool IsEnvelope => module != null && module.kind == ModuleKind.Envelope;
    public bool IsModulator => module != null && module.IsModulator;
    public bool IsEffect => module != null && !module.IsModulator;
    public SynthTuning Tuning => tuning;

    public DeviceSlot(SynthTuning tuning) {
        this.tuning = tuning;
    }

    public int NotchCount(int i) => defs[i].NotchCount(tuning.knobNotches);

    public Vector2Int Window(int i) => knobs[i].Window(defs[i], tuning.knobNotches, RackLayout.DevFullRange);

    public int BaseNotch(int i) {
        Vector2Int w = Window(i);
        return Mathf.Clamp(knobs[i].notch, w.x, w.y);
    }

    public float Base(int i) => defs[i].NotchValue(BaseNotch(i), tuning.knobNotches);

    public float ValueAt(int i, float notch) => defs[i].NotchValue(notch, tuning.knobNotches);

    // Sets the knob's notch (clamped to its window); writes through to the patch
    public void SetNotch(int i, int notch) {
        Vector2Int w = Window(i);
        knobs[i].notch = Mathf.Clamp(notch, w.x, w.y);
        SetLiveNotch(i, knobs[i].notch);
    }

    public void SetLiveNotch(int i, float notch) {
        liveNotch[i] = Mathf.Clamp(notch, 0f, NotchCount(i) - 1);
        live[i] = ValueAt(i, liveNotch[i]);
    }

    public int IndexOf(string id) {
        for (int i = 0; i < defs.Length; i++) {
            if (defs[i].id == id)
                return i;
        }
        return -1;
    }

    // Position of the trade-off knob along its span this frame, 0..1 (modules only)
    public float LiveT {
        get {
            if (defs.Length == 0)
                return 0.5f;
            return liveNotch[0] / Mathf.Max(1f, NotchCount(0) - 1);
        }
    }

    public float BaseT => defs.Length == 0 ? 0.5f : BaseNotch(0) / Mathf.Max(1f, NotchCount(0) - 1);

    // A hidden parameter at the trade-off knob's live position
    public float Param(string id, float fallback) {
        ParamDef p = def != null ? def.Param(id) : null;
        return p != null ? p.Value(LiveT, rarity) : fallback;
    }

    // A knob's live value, or a hidden parameter's if no knob has that id
    public float Live(string id, float fallback) {
        int i = IndexOf(id);
        if (i >= 0 && i < live.Length && (module == null || def.Param(id) == null))
            return live[i];
        return Param(id, i >= 0 ? live[i] : fallback);
    }

    public void ResetLive() {
        for (int i = 0; i < liveNotch.Length; i++)
            SetLiveNotch(i, BaseNotch(i));
    }

    // Which knob a modulator aimed at this device moves: the synth picks one, modules have one
    public int TargetKnob(string synthKnobId) {
        if (defs.Length == 0)
            return -1;
        if (!isSynth)
            return 0;
        int index = IndexOf(synthKnobId);
        return index >= 0 ? index : 0;
    }
}

// A patch's rack resolved against the tuning: every device in signal order with its knob
// defs. Rebuilt whenever the rack's structure changes; knob edits don't need a rebuild.
// The Mod Wheel's modulator (if any) is resolved alongside as `Wheel` (not in `devices`).
public class RackLayout
{
    // Dev option: every knob exposes all its notches regardless of its window
    public static bool DevFullRange;

    // Signal Stages rules (set by the weapon): every Modifier drives the device after it, and
    // one in the last slot wraps around to the first device after the synth
    public bool StageRules { get; set; }

    public readonly List<DeviceSlot> devices = new List<DeviceSlot>();
    public DeviceSlot Synth { get; private set; }
    public int SynthIndex { get; private set; }
    public DeviceSlot Wheel { get; private set; }

    public static RackLayout Build(SynthPatch patch, SynthTuning tuning) {
        var layout = new RackLayout();
        Rack rack = patch.rack;
        rack.Validate();

        EnvelopeShapeDef shape = tuning.GetShape(patch.shape);
        KnobDef[] synthDefs = SynthKnobs.Defs(shape, tuning);
        patch.synth.Sync(synthDefs, patch.shape, tuning);

        for (int device = 0; device < rack.DeviceCount; device++) {
            DeviceSlot slot;
            if (rack.IsSynth(device)) {
                slot = new DeviceSlot(tuning) {
                    name = "Synth", isSynth = true, defs = synthDefs, knobs = patch.synth.knobs, rarity = Rarity.Common,
                };
                layout.Synth = slot;
                layout.SynthIndex = device;
            }
            else {
                slot = ModuleSlot(rack.ModuleAt(device), tuning);
            }
            slot.device = device;
            if (slot.liveNotch == null) {
                slot.liveNotch = new float[slot.defs.Length];
                slot.live = new float[slot.defs.Length];
                slot.ResetLive();
            }
            layout.devices.Add(slot);
        }

        if (patch.HasWheel) {
            layout.Wheel = ModuleSlot(patch.wheel, tuning);
            layout.Wheel.device = -1;
        }
        return layout;
    }

    static DeviceSlot ModuleSlot(ModuleInstance module, SynthTuning tuning) {
        ModuleDef def = tuning.GetModule(module.kind);
        module.Sync(def, tuning);
        var slot = new DeviceSlot(tuning) {
            name = def.displayName, module = module, def = def, defs = def.knobs, knobs = module.knobs, rarity = module.rarity,
        };
        slot.liveNotch = new float[slot.defs.Length];
        slot.live = new float[slot.defs.Length];
        slot.ResetLive();
        return slot;
    }

    RackLayout() { }

    // Devices after the synth, in order (the ones that process audio and hits)
    public IEnumerable<DeviceSlot> PostSynth() {
        for (int i = SynthIndex + 1; i < devices.Count; i++)
            yield return devices[i];
    }

    // The first effect after the synth (the only one the sub-oscillator runs through)
    public DeviceSlot FirstEffect {
        get {
            foreach (var slot in PostSynth()) {
                if (slot.IsEffect)
                    return slot;
            }
            return null;
        }
    }

    public DeviceSlot Next(DeviceSlot slot, int steps = 1) {
        if (slot.device < 0)
            return null;
        int i = slot.device + steps;
        return i < devices.Count ? devices[i] : null;
    }

    // Modulators (LFO, Envelope) always; under the stage rules Gate and Clock too
    public bool IsModifier(DeviceSlot slot) {
        return slot.module != null && (slot.IsModulator || (StageRules && StageRoles.IsModifier(slot.Kind)));
    }

    // The device a modifier drives: the next one, or under the stage rules the first device after
    // the synth when the modifier sits in the last slot. Null if there's nothing to drive.
    public DeviceSlot ModTarget(DeviceSlot modifier) {
        if (modifier.device < 0)
            return null;
        int next = modifier.device + 1;
        if (next < devices.Count)
            return devices[next];
        if (!StageRules)
            return null;
        int first = SynthIndex + 1;
        return first < modifier.device ? devices[first] : null;
    }

    // The modifier driving `target`, if any
    public DeviceSlot ModifierOf(DeviceSlot target) {
        foreach (var device in devices) {
            if (device != target && IsModifier(device) && ModTarget(device) == target)
                return device;
        }
        return null;
    }

    // The device the Mod Wheel moves (and which of its knobs), or null
    public DeviceSlot WheelTarget(SynthPatch patch, out int knob) {
        knob = -1;
        if (Wheel == null)
            return null;
        foreach (var device in devices) {
            if (device.isSynth) {
                int i = string.IsNullOrEmpty(patch.synth.wheelKnob) ? -1 : device.IndexOf(patch.synth.wheelKnob);
                if (i >= 0) {
                    knob = i;
                    return device;
                }
            }
            else if (device.module.wheelTarget && device.defs.Length > 0) {
                knob = 0;
                return device;
            }
        }
        return null;
    }

    public void ResetLive() {
        foreach (var device in devices)
            device.ResetLive();
        Wheel?.ResetLive();
    }
}
