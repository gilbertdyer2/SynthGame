using System;
using UnityEngine;

// One module the player owns (a drop): its type, rarity, upgrade level and knob states.
[Serializable]
public class ModuleInstance
{
    public ModuleKind kind;
    public Rarity rarity;
    public int level;
    public Knob[] knobs = new Knob[0];
    [Tooltip("LFO only: knob id it modulates on the next device (empty = that device's first knob)")]
    public string lfoTarget = "";

    public bool IsLfo => kind == ModuleKind.Lfo;

    // Centred on the knobs' default values; used for starting gear and tests
    public static ModuleInstance Create(ModuleDef def, Rarity rarity = Rarity.Common) {
        var module = new ModuleInstance { kind = def.kind, rarity = rarity, knobs = new Knob[def.knobs.Length] };
        for (int i = 0; i < def.knobs.Length; i++) {
            KnobDef k = def.knobs[i];
            module.knobs[i] = new Knob { id = k.id, center = k.Fraction(k.defaultValue), value = k.defaultValue };
        }
        return module;
    }

    // A drop: each knob's window lands somewhere random on its span
    public static ModuleInstance Roll(ModuleDef def, Rarity rarity, System.Random rng, SynthTuning tuning) {
        var module = Create(def, rarity);
        for (int i = 0; i < def.knobs.Length; i++) {
            KnobDef k = def.knobs[i];
            Knob knob = module.knobs[i];
            knob.center = (float)rng.NextDouble();
            Vector2 range = knob.Range(k, tuning.KnobWidth(k, rarity, 0));
            knob.value = k.Snap(Mathf.Clamp(k.defaultValue, range.x, range.y));
        }
        return module;
    }

    public ModuleInstance Clone() {
        var copy = (ModuleInstance)MemberwiseClone();
        copy.knobs = new Knob[knobs.Length];
        for (int i = 0; i < knobs.Length; i++)
            copy.knobs[i] = knobs[i].Clone();
        return copy;
    }

    // Brings the knob list in line with the def (e.g. after a def gained a knob)
    public void Sync(ModuleDef def) {
        var synced = new Knob[def.knobs.Length];
        for (int i = 0; i < def.knobs.Length; i++) {
            KnobDef k = def.knobs[i];
            synced[i] = Array.Find(knobs ?? new Knob[0], existing => existing != null && existing.id == k.id)
                     ?? new Knob { id = k.id, center = k.Fraction(k.defaultValue), value = k.defaultValue };
        }
        knobs = synced;
    }
}
