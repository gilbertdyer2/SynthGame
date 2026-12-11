using System;
using UnityEngine;

// One module the player owns (a drop): its type, rarity and its trade-off knob's window and
// setting. Rarity makes the module's hidden parameters a little stronger (ParamDef.perRarity)
// and lets modulators reach past their target's window (SynthTuning.modReachByRarity).
[Serializable]
public class ModuleInstance
{
    public ModuleKind kind;
    public Rarity rarity;
    public Knob[] knobs = new Knob[0];
    [Tooltip("Modulator in front of the synth: which synth knob it moves (empty = the first)")]
    public string lfoTarget = "";
    [Tooltip("LFO only: its wave, fixed when it drops (0 sine, 1 tri, 2 square, 3 saw)")]
    public int wave;
    [Tooltip("Envelope only: push the knob toward the bottom of its window instead of the top")]
    public bool invert;
    [Tooltip("Patch cable (boss reward): this modulator also moves the device after its target")]
    public bool cable;
    [Tooltip("The Mod Wheel moves this module's knob while RMB is held")]
    public bool wheelTarget;

    public bool IsLfo => kind == ModuleKind.Lfo;

    // Unity serializes empty array/list entries as default objects (an LFO with no knobs); every
    // real LFO has a knob, and knobless kinds (Gate, Feedback) are real
    public static bool IsFilled(ModuleInstance module) {
        return module != null && (module.kind != ModuleKind.Lfo || (module.knobs != null && module.knobs.Length > 0));
    }
    public bool IsModulator => kind == ModuleKind.Lfo || kind == ModuleKind.Envelope;

    // Window centred on each knob's default notch; used for starting gear and tests
    public static ModuleInstance Create(ModuleDef def, Rarity rarity = Rarity.Common, SynthTuning tuning = null) {
        tuning = tuning != null ? tuning : SynthTuning.Fallback;
        var module = new ModuleInstance { kind = def.kind, rarity = rarity, knobs = new Knob[def.knobs.Length] };
        for (int i = 0; i < def.knobs.Length; i++)
            module.knobs[i] = DefaultKnob(def.knobs[i], tuning);
        return module;
    }

    // A drop: each knob's window lands somewhere random on its span and is set to the notch
    // nearest the knob's default; an LFO rolls its wave
    public static ModuleInstance Roll(ModuleDef def, Rarity rarity, System.Random rng, SynthTuning tuning) {
        var module = Create(def, rarity, tuning);
        for (int i = 0; i < def.knobs.Length; i++) {
            KnobDef k = def.knobs[i];
            Knob knob = module.knobs[i];
            int count = k.NotchCount(tuning.knobNotches);
            if (!k.fullRange) {
                knob.lo = rng.Next(0, Mathf.Max(1, count - knob.width + 1));
                knob.notch = Mathf.Clamp(k.DefaultNotch(tuning.knobNotches), knob.lo, knob.Hi);
            }
        }
        if (def.kind == ModuleKind.Lfo)
            module.wave = rng.Next(0, ModuleDef.LfoWaveNames.Length);
        return module;
    }

    public static Knob DefaultKnob(KnobDef def, SynthTuning tuning) {
        int count = def.NotchCount(tuning.knobNotches);
        int width = def.fullRange ? count : tuning.windowNotches;
        return Knob.Centered(def.id, def.DefaultNotch(tuning.knobNotches), width, count);
    }

    public ModuleInstance Clone() {
        var copy = (ModuleInstance)MemberwiseClone();
        copy.knobs = new Knob[knobs.Length];
        for (int i = 0; i < knobs.Length; i++)
            copy.knobs[i] = knobs[i].Clone();
        return copy;
    }

    // Brings the knob list in line with the def (e.g. after a def changed its knob)
    public void Sync(ModuleDef def, SynthTuning tuning) {
        var synced = new Knob[def.knobs.Length];
        for (int i = 0; i < def.knobs.Length; i++) {
            KnobDef k = def.knobs[i];
            Knob existing = Array.Find(knobs ?? new Knob[0], knob => knob != null && knob.id == k.id && knob.LaidOut);
            synced[i] = existing ?? DefaultKnob(k, tuning);
            synced[i].Clamp(k.NotchCount(tuning.knobNotches));
        }
        knobs = synced;
    }

    // How many notches the windows have grown past a fresh copy's (shown as upgrades)
    public int Upgrades(SynthTuning tuning) {
        int total = 0;
        foreach (var knob in knobs) {
            if (knob != null && knob.LaidOut)
                total += Mathf.Max(0, knob.width - tuning.windowNotches);
        }
        return total;
    }
}
