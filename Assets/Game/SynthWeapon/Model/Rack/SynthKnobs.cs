using System;
using System.Collections.Generic;
using UnityEngine;

// The base synth as a rack device: its knobs (envelope stages the shape exposes, detune,
// pulse width, pitch) and its upgrade level. Waveforms and shape are selectors on the patch.
[Serializable]
public class SynthDevice
{
    public int level;
    public Knob[] knobs = new Knob[0];
    [Tooltip("Shape the knob windows were laid out for; a different shape resets them")]
    public EnvelopeShapeKind laidOutFor;
    [SerializeField] bool laidOut;

    public SynthDevice Clone() {
        var copy = (SynthDevice)MemberwiseClone();
        copy.knobs = new Knob[knobs.Length];
        for (int i = 0; i < knobs.Length; i++)
            copy.knobs[i] = knobs[i].Clone();
        return copy;
    }

    // Matches the knob list to the defs. Values survive unless the shape changed, in which
    // case every knob goes back to the new shape's default (stage ranges differ per shape).
    // Requested values (see Request) are applied here with their window centred on them.
    public void Sync(KnobDef[] defs, EnvelopeShapeKind shape) {
        bool reset = !laidOut || laidOutFor != shape;
        var synced = new Knob[defs.Length];
        for (int i = 0; i < defs.Length; i++) {
            KnobDef k = defs[i];
            Knob existing = Array.Find(knobs ?? new Knob[0], knob => knob != null && knob.id == k.id);
            if (existing != null && existing.center < 0f)
                synced[i] = new Knob { id = k.id, center = k.Fraction(existing.value), value = k.Snap(existing.value) };
            else if (existing != null && !reset)
                synced[i] = existing;
            else
                synced[i] = new Knob { id = k.id, center = k.Fraction(k.defaultValue), value = k.defaultValue };
        }
        knobs = synced;
        laidOutFor = shape;
        laidOut = true;
    }

    // Asks for a knob value before (or after) layout; the next Sync centres the window on it
    public void Request(string id, float value) {
        var list = new List<Knob>(knobs ?? new Knob[0]);
        list.RemoveAll(knob => knob.id == id);
        list.Add(new Knob { id = id, center = -1f, value = value });
        knobs = list.ToArray();
    }
}

public static class SynthKnobs
{
    public const float MaxDetuneCents = 90f;
    // Pitch the synth plays at octave 0 when no music is driving it
    public const float DefaultPitchHz = 330f;
    public const int OctaveRange = 3;

    public static float OctaveFactor(float octave) {
        return Mathf.Pow(2f, octave);
    }

    public static KnobDef[] Defs(EnvelopeShapeDef shape, SynthTuning tuning) {
        var defs = new List<KnobDef>();
        void Stage(StageMask stage, string id, string label, Vector2 range, float value, string format, string unit) {
            if ((shape.knobs & stage) == 0)
                return;
            defs.Add(new KnobDef {
                id = id, label = label, min = range.x, max = range.y, defaultValue = value,
                startWidth = tuning.synthKnobStartWidth, format = format, unit = unit,
            });
        }

        Stage(StageMask.Attack, KnobIds.Attack, "Attack", shape.attackRange, shape.attack, "0.00", " s");
        Stage(StageMask.Decay, KnobIds.Decay, "Decay", shape.decayRange, shape.decay, "0.00", " s");
        Stage(StageMask.Sustain, KnobIds.Sustain, "Sustain", shape.sustainRange, shape.sustain, "0.00", "");
        Stage(StageMask.Release, KnobIds.Release, "Release", shape.releaseRange, shape.release, "0.00", " s");

        defs.Add(new KnobDef {
            id = KnobIds.Detune, label = "Detune", min = 0f, max = MaxDetuneCents, defaultValue = 0f,
            startWidth = tuning.synthKnobStartWidth, format = "0", unit = " ct",
        });
        defs.Add(new KnobDef {
            id = KnobIds.PulseWidth, label = "PW", min = 5f, max = 95f, defaultValue = 50f,
            startWidth = tuning.synthKnobStartWidth, format = "0", unit = "%",
        });
        // Testing aid: which octave the music's notes play in (C4 at +1 plays C5)
        defs.Add(new KnobDef {
            id = KnobIds.Octave, label = "Octave", min = -OctaveRange, max = OctaveRange, defaultValue = 0f, step = 1f,
            fullRange = true, format = "+0;-0;0", unit = "",
        });
        return defs.ToArray();
    }
}
