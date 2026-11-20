using System.Collections.Generic;
using UnityEngine;

// One device in a resolved rack: its knob defs, the knob states it owns (shared with the
// patch, so edits write straight through), its current window widths and `live` values
// (base value plus any LFO modulation this frame).
public class DeviceSlot
{
    public string name;
    public bool isSynth;
    public ModuleInstance module;   // null for the synth
    public ModuleDef def;           // null for the synth
    public KnobDef[] defs;
    public Knob[] knobs;
    public float[] live;
    public int level;
    public int maxLevel;
    public Rarity rarity;
    // Position in Rack device order
    public int device;

    SynthTuning tuning;

    public ModuleKind Kind => module != null ? module.kind : ModuleKind.Lfo;
    public bool IsLfo => module != null && module.IsLfo;
    public bool IsEffect => module != null && !module.IsLfo;

    public DeviceSlot(SynthTuning tuning) {
        this.tuning = tuning;
    }

    public float Width(int i) {
        if (RackLayout.DevFullRange)
            return 1f;
        return tuning.KnobWidth(defs[i], rarity, level);
    }

    public Vector2 Range(int i) {
        if (RackLayout.DevFullRange)
            return new Vector2(defs[i].min, defs[i].max);
        return knobs[i].Range(defs[i], Width(i));
    }

    public float Base(int i) {
        Vector2 range = Range(i);
        return defs[i].Snap(Mathf.Clamp(knobs[i].value, range.x, range.y));
    }

    public void Set(int i, float value) {
        Vector2 range = Range(i);
        knobs[i].value = defs[i].Snap(Mathf.Clamp(value, range.x, range.y));
        live[i] = knobs[i].value;
    }

    public int IndexOf(string id) {
        for (int i = 0; i < defs.Length; i++) {
            if (defs[i].id == id)
                return i;
        }
        return -1;
    }

    public float Live(string id, float fallback) {
        int i = IndexOf(id);
        return i >= 0 ? live[i] : fallback;
    }

    public void ResetLive() {
        for (int i = 0; i < live.Length; i++)
            live[i] = Base(i);
    }
}

// A patch's rack resolved against the tuning: every device in signal order with its knob
// defs. Rebuilt whenever the rack's structure changes; knob edits don't need a rebuild.
public class RackLayout
{
    // Dev option: every knob exposes its whole span regardless of rarity/level
    public static bool DevFullRange;

    // Signal Stages rules (set by the weapon): every Modifier drives the device after it, and
    // one in the last slot wraps around to the first device after the synth
    public bool StageRules { get; set; }

    public readonly List<DeviceSlot> devices = new List<DeviceSlot>();
    public DeviceSlot Synth { get; private set; }
    public int SynthIndex { get; private set; }

    public static RackLayout Build(SynthPatch patch, SynthTuning tuning) {
        var layout = new RackLayout();
        Rack rack = patch.rack;
        rack.Validate();

        EnvelopeShapeDef shape = tuning.GetShape(patch.shape);
        KnobDef[] synthDefs = SynthKnobs.Defs(shape, tuning);
        patch.synth.Sync(synthDefs, patch.shape);
        patch.synth.level = Mathf.Clamp(patch.synth.level, 0, tuning.synthMaxLevel);

        for (int device = 0; device < rack.DeviceCount; device++) {
            DeviceSlot slot;
            if (rack.IsSynth(device)) {
                slot = new DeviceSlot(tuning) {
                    name = "Synth", isSynth = true, defs = synthDefs, knobs = patch.synth.knobs,
                    level = patch.synth.level, maxLevel = tuning.synthMaxLevel, rarity = Rarity.Common,
                };
                layout.Synth = slot;
                layout.SynthIndex = device;
            }
            else {
                ModuleInstance module = rack.ModuleAt(device);
                ModuleDef def = tuning.GetModule(module.kind);
                module.Sync(def);
                module.level = Mathf.Clamp(module.level, 0, tuning.MaxLevel(module.rarity));
                slot = new DeviceSlot(tuning) {
                    name = def.displayName, module = module, def = def, defs = def.knobs, knobs = module.knobs,
                    level = module.level, maxLevel = tuning.MaxLevel(module.rarity), rarity = module.rarity,
                };
            }
            slot.device = device;
            slot.live = new float[slot.defs.Length];
            slot.ResetLive();
            layout.devices.Add(slot);
        }
        return layout;
    }

    // Devices after the synth, in order (the ones that process audio and hits)
    public IEnumerable<DeviceSlot> PostSynth() {
        for (int i = SynthIndex + 1; i < devices.Count; i++)
            yield return devices[i];
    }

    public DeviceSlot Next(DeviceSlot slot) {
        int i = slot.device + 1;
        return i < devices.Count ? devices[i] : null;
    }

    public void ResetLive() {
        foreach (var device in devices)
            device.ResetLive();
    }

    public bool IsModifier(DeviceSlot slot) {
        return slot.module != null && (slot.IsLfo || (StageRules && StageRoles.IsModifier(slot.Kind)));
    }

    // The device a modifier drives: the next one, or under the stage rules the first device after
    // the synth when the modifier sits in the last slot. Null if there's nothing to drive.
    public DeviceSlot ModTarget(DeviceSlot modifier) {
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

    public bool HasModulation {
        get {
            foreach (var device in devices) {
                if (device.IsLfo && ModTarget(device) != null)
                    return true;
            }
            return false;
        }
    }
}
