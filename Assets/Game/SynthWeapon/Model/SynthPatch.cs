using System;
using UnityEngine;

// The player's build: the equipped synth (its envelope shape, oscillators' waveforms and knob
// device), the rack of modules around it, the Mod Wheel's modulator and the boss-reward extras.
// The synth can be taken out (left on the ground or in the case): then `noSynth` is set, the
// synth's fields are leftovers nobody plays, and the weapon plays no notes until one goes back in.
[Serializable]
public class SynthPatch
{
    [Tooltip("Name of the equipped synth (synths are found and swapped like modules)")]
    public string synthName = "";
    [Tooltip("Comes with the synth, like a weapon aspect")]
    public EnvelopeShapeKind shape = EnvelopeShapeKind.Pluck;
    public Waveform waveform = Waveform.Sine;
    [Tooltip("Oscillator 2 plays its own waveform instead of doubling oscillator 1")]
    public bool layerHasOwnWaveform;
    public Waveform layerWaveform = Waveform.Saw;

    [Tooltip("No synth is equipped: the weapon is silent until one is played (the fields above are leftovers)")]
    public bool noSynth;
    [Tooltip("Envelope, detune, pulse width and octave knobs, laid out from the shape")]
    public SynthDevice synth = new SynthDevice();
    public Rack rack = new Rack();

    [Header("Mod Wheel (RMB)")]
    [Tooltip("The modulator RMB brings in: an LFO runs while RMB is held, an Envelope plays on RMB. Its target is marked on the device it moves.")]
    public ModuleInstance wheel;

    [Header("Boss rewards")]
    [Tooltip("A weaker second shot under every note; only the first effect in the chain touches it and it stops early")]
    public bool subOsc;
    [Tooltip("Extra rack slots (the +1 slot reward)")]
    public int extraSlots;

    public Waveform LayerWaveform => layerHasOwnWaveform ? layerWaveform : waveform;
    public bool HasSynth => !noSynth;
    // Unity serializes an empty wheel as a default object with no knobs
    public bool HasWheel => ModuleInstance.IsFilled(wheel) && wheel.IsModulator;

    public SynthPatch Clone() {
        var copy = (SynthPatch)MemberwiseClone();
        copy.synth = (synth ?? new SynthDevice()).Clone();
        copy.rack = (rack ?? new Rack()).Clone();
        copy.wheel = HasWheel ? wheel.Clone() : null;
        return copy;
    }

    // Starting gear / tests: tunes a synth knob to (the notch nearest) a value, centring its window there
    public SynthPatch With(string knobId, float value) {
        synth.Request(knobId, value);
        return this;
    }

    public SynthPatch WithModules(params ModuleInstance[] modules) {
        foreach (var module in modules)
            rack.Insert(module, rack.DeviceCount);
        return this;
    }

    // Puts a modulator in the Mod Wheel aimed at a synth knob
    public SynthPatch WithWheel(ModuleInstance modulator, string synthKnob) {
        wheel = modulator;
        ModWheel.AimAtSynth(this, synthKnob);
        return this;
    }
}
