using System;
using System.Collections.Generic;
using UnityEngine;

// A synth's built-in LFO (old analog synths drift): it sweeps one synth knob over its window
// and one notch past each end, so the knob visits values the window can't hold. With keySync on
// (an Envelope also drives that knob, or the dev toggle) the drift restarts on every note, so
// its peak lands at the same point of each note.
[Serializable]
public class SynthDrift
{
    public bool on;
    public string knob = "";
    [Tooltip("0 sine, 1 tri, 2 square, 3 saw")]
    public int wave;
    public float rate = 0.6f;
    [Tooltip("Restart the drift's cycle on every note")]
    public bool keySync;

    public SynthDrift Clone() => (SynthDrift)MemberwiseClone();
}

// The base synth as a rack device: its knobs (envelope stages the shape exposes, detune,
// pulse width, octave), each a window of notches like a module's knob, plus its drift and
// whether the Mod Wheel moves one of its knobs. Waveforms and shape are on the patch.
[Serializable]
public class SynthDevice
{
    public Knob[] knobs = new Knob[0];
    [Tooltip("Shape the knob windows were laid out for; a different shape resets them")]
    public EnvelopeShapeKind laidOutFor;
    [SerializeField] bool laidOut;
    public SynthDrift drift = new SynthDrift();
    [Tooltip("Synth knob the Mod Wheel moves while RMB is held (empty = none)")]
    public string wheelKnob = "";
    [SerializeField] List<KnobRequest> requests = new List<KnobRequest>();

    [Serializable]
    struct KnobRequest
    {
        public string id;
        public float value;
    }

    public SynthDevice Clone() {
        var copy = (SynthDevice)MemberwiseClone();
        copy.knobs = new Knob[knobs.Length];
        for (int i = 0; i < knobs.Length; i++)
            copy.knobs[i] = knobs[i].Clone();
        copy.drift = (drift ?? new SynthDrift()).Clone();
        copy.requests = new List<KnobRequest>(requests ?? new List<KnobRequest>());
        return copy;
    }

    // Matches the knob list to the defs. Windows survive unless the shape changed, in which
    // case every knob goes back to a window around the new shape's default. Requested values
    // (see Request) are applied here: a window centred on the nearest notch, set to it.
    public void Sync(KnobDef[] defs, EnvelopeShapeKind shape, SynthTuning tuning) {
        bool reset = !laidOut || laidOutFor != shape;
        var synced = new Knob[defs.Length];
        for (int i = 0; i < defs.Length; i++) {
            KnobDef k = defs[i];
            int count = k.NotchCount(tuning.knobNotches);
            Knob existing = Array.Find(knobs ?? new Knob[0], knob => knob != null && knob.id == k.id && knob.LaidOut);
            int requested = requests != null ? requests.FindIndex(r => r.id == k.id) : -1;
            if (requested >= 0)
                synced[i] = Knob.Centered(k.id, k.NearestNotch(requests[requested].value, tuning.knobNotches),
                                          k.fullRange ? count : tuning.windowNotches, count);
            else if (existing != null && !reset)
                synced[i] = existing;
            else
                synced[i] = ModuleInstance.DefaultKnob(k, tuning);
            synced[i].Clamp(count);
        }
        knobs = synced;
        requests?.Clear();
        laidOutFor = shape;
        laidOut = true;
    }

    // Asks for a knob value before (or after) layout; the next Sync centres the window on it
    public void Request(string id, float value) {
        requests = requests ?? new List<KnobRequest>();
        requests.RemoveAll(r => r.id == id);
        requests.Add(new KnobRequest { id = id, value = value });
    }

    // A found synth: random windows (sound-only knobs keep their whole range), maybe drifting
    public void Roll(KnobDef[] defs, EnvelopeShapeKind shape, System.Random rng, SynthTuning tuning, bool drifting) {
        knobs = new Knob[defs.Length];
        var driftable = new List<string>();
        for (int i = 0; i < defs.Length; i++) {
            KnobDef k = defs[i];
            Knob knob = ModuleInstance.DefaultKnob(k, tuning);
            int count = k.NotchCount(tuning.knobNotches);
            if (!k.fullRange) {
                knob.lo = rng.Next(0, Mathf.Max(1, count - knob.width + 1));
                knob.notch = knob.lo + rng.Next(0, knob.width);
                driftable.Add(k.id);
            }
            knobs[i] = knob;
        }
        laidOutFor = shape;
        laidOut = true;
        drift = new SynthDrift();
        if (drifting && driftable.Count > 0) {
            drift.on = true;
            drift.knob = driftable[rng.Next(0, driftable.Count)];
            drift.wave = rng.Next(0, ModuleDef.LfoWaveNames.Length);
            drift.rate = Mathf.Lerp(0.35f, 1.2f, (float)rng.NextDouble());
        }
    }
}

public static class SynthKnobs
{
    public const float MaxDetuneCents = 90f;
    // Pitch the synth plays at octave 0 when no music is driving it
    public const float DefaultPitchHz = 330f;
    public const int OctaveRange = 3;

    // Detune notches walk up the roughness curve (ToneModel); every other notch is a named DetuneNotch
    public static readonly float[] DetuneNotches = { 0f, 3f, 6f, 12f, 18f, 28f, 40f, 60f, 90f };
    static readonly float[] OctaveNotches = { -3f, -2f, -1f, 0f, 1f, 2f, 3f };

    public static float OctaveFactor(float octave) {
        return Mathf.Pow(2f, octave);
    }

    public static KnobDef[] Defs(EnvelopeShapeDef shape, SynthTuning tuning) {
        var defs = new List<KnobDef>();
        void Stage(StageMask stage, string id, string label, Vector2 range, float value, string format, string unit) {
            if ((shape.knobs & stage) == 0)
                return;
            defs.Add(new KnobDef {
                id = id, label = label, min = range.x, max = range.y, defaultValue = value, format = format, unit = unit,
            });
        }

        Stage(StageMask.Attack, KnobIds.Attack, "Attack", shape.attackRange, shape.attack, "0.00", " s");
        Stage(StageMask.Decay, KnobIds.Decay, "Decay", shape.decayRange, shape.decay, "0.00", " s");
        Stage(StageMask.Sustain, KnobIds.Sustain, "Sustain", shape.sustainRange, shape.sustain, "0.00", "");
        Stage(StageMask.Release, KnobIds.Release, "Release", shape.releaseRange, shape.release, "0.00", " s");

        defs.Add(new KnobDef {
            id = KnobIds.Detune, label = "Detune", min = 0f, max = MaxDetuneCents, defaultValue = 0f,
            notchValues = (float[])DetuneNotches.Clone(), format = "0", unit = " ct",
            lowEnd = "clean, pure", highEnd = "clashing, harsh",
        });
        defs.Add(new KnobDef {
            id = KnobIds.PulseWidth, label = "PW", min = 5f, max = 95f, defaultValue = 50f, format = "0", unit = "%",
        });
        // Testing aid: which octave the music's notes play in (C4 at +1 plays C5)
        defs.Add(new KnobDef {
            id = KnobIds.Octave, label = "Octave", min = -OctaveRange, max = OctaveRange, defaultValue = 0f,
            notchValues = (float[])OctaveNotches.Clone(), fullRange = true, format = "+0;-0;0", unit = "",
        });
        return defs.ToArray();
    }
}
