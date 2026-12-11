using System;
using UnityEngine;

// A synth as a part you can find, carry and swap: its envelope shape, oscillators and knob
// windows (plus drift, if it's an old drifting one). The patch holds the equipped synth's
// fields directly; these move a synth in and out of it.
[Serializable]
public class SynthUnit
{
    public string name;
    public EnvelopeShapeKind shape;
    public Waveform waveform;
    public bool layerHasOwnWaveform;
    public Waveform layerWaveform;
    public SynthDevice device = new SynthDevice();

    static readonly string[] Makers = { "Silt", "Bandstand", "Stilt", "Hotpot", "Lantern", "Line Two", "Concourse", "Fog Crown", "Moss", "Tin" };
    static readonly string[] Models = { "Mono", "Duo", "Poly", "Box", "Mk II", "Junior", "Six" };

    public bool Drifting => device != null && device.drift != null && device.drift.on;

    public static bool IsFilled(SynthUnit unit) => unit != null && !string.IsNullOrEmpty(unit.name);

    public SynthUnit Clone() {
        var copy = (SynthUnit)MemberwiseClone();
        copy.device = (device ?? new SynthDevice()).Clone();
        return copy;
    }

    // The synth the patch is playing now
    public static SynthUnit From(SynthPatch patch, string name = null) {
        return new SynthUnit {
            name = string.IsNullOrEmpty(name) ? (string.IsNullOrEmpty(patch.synthName) ? "Starter synth" : patch.synthName) : name,
            shape = patch.shape,
            waveform = patch.waveform,
            layerHasOwnWaveform = patch.layerHasOwnWaveform,
            layerWaveform = patch.layerWaveform,
            device = (patch.synth ?? new SynthDevice()).Clone(),
        };
    }

    // The synth a player starts with (and gets back if a run restarts without one)
    public static SynthUnit Starter() {
        return new SynthUnit { name = "Starter synth", shape = EnvelopeShapeKind.Pluck, waveform = Waveform.Sine, layerWaveform = Waveform.Saw };
    }

    // Takes the equipped synth out of the patch (null when there is none): the patch is left
    // with no synth, the rack, the Mod Wheel and the sub-oscillator stay
    public static SynthUnit TakeFrom(SynthPatch patch) {
        if (!patch.HasSynth)
            return null;
        SynthUnit unit = From(patch);
        patch.noSynth = true;
        patch.synthName = "";
        return unit;
    }

    // Puts this synth into the patch (the rack, the Mod Wheel and the sub-oscillator stay)
    public void ApplyTo(SynthPatch patch) {
        string wheelKnob = patch.synth != null ? patch.synth.wheelKnob : "";
        patch.noSynth = false;
        patch.synthName = name;
        patch.shape = shape;
        patch.waveform = waveform;
        patch.layerHasOwnWaveform = layerHasOwnWaveform;
        patch.layerWaveform = layerWaveform;
        patch.synth = (device ?? new SynthDevice()).Clone();
        // The wheel stays on the synth knob it was on if this synth has that knob too
        patch.synth.wheelKnob = wheelKnob;
    }

    // A synth found in the run: random oscillators and knob windows. keepShape null rolls the shape too.
    public static SynthUnit Roll(System.Random rng, SynthTuning tuning, EnvelopeShapeKind? keepShape, float driftChance) {
        var shapes = (EnvelopeShapeKind[])Enum.GetValues(typeof(EnvelopeShapeKind));
        var waves = (Waveform[])Enum.GetValues(typeof(Waveform));
        var unit = new SynthUnit {
            shape = keepShape ?? shapes[rng.Next(0, shapes.Length)],
            waveform = waves[rng.Next(0, waves.Length)],
            layerHasOwnWaveform = rng.NextDouble() < 0.35,
            layerWaveform = waves[rng.Next(0, waves.Length)],
        };
        bool drifting = rng.NextDouble() < driftChance;
        KnobDef[] defs = SynthKnobs.Defs(tuning.GetShape(unit.shape), tuning);
        unit.device.Roll(defs, unit.shape, rng, tuning, drifting);
        unit.name = (drifting ? "Drifting " : "") + Makers[rng.Next(0, Makers.Length)] + " " + Models[rng.Next(0, Models.Length)];
        return unit;
    }

    public string Summary(SynthTuning tuning) {
        string osc = waveform + (layerHasOwnWaveform ? " + " + layerWaveform : "");
        string text = tuning.GetShape(shape).displayName + " · " + osc;
        if (Drifting)
            text += " · drifts " + device.drift.knob;
        return text;
    }
}
