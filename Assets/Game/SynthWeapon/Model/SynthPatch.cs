using System;
using UnityEngine;

// The player's build: the envelope shape (fixed per run), the oscillators' waveforms, the
// synth device's knobs and the rack of modules around it.
[Serializable]
public class SynthPatch
{
    [Tooltip("Fixed for a run, like a weapon aspect")]
    public EnvelopeShapeKind shape = EnvelopeShapeKind.Pluck;
    public Waveform waveform = Waveform.Sine;
    [Tooltip("Meta unlock: oscillator 2 plays its own waveform instead of doubling oscillator 1")]
    public bool layerHasOwnWaveform;
    public Waveform layerWaveform = Waveform.Saw;

    [Tooltip("Envelope, detune, pulse width and pitch knobs, laid out from the shape")]
    public SynthDevice synth = new SynthDevice();
    public Rack rack = new Rack();

    [Header("Special")]
    public ModTarget modSlot = ModTarget.None;

    public Waveform LayerWaveform => layerHasOwnWaveform ? layerWaveform : waveform;

    public SynthPatch Clone() {
        var copy = (SynthPatch)MemberwiseClone();
        copy.synth = (synth ?? new SynthDevice()).Clone();
        copy.rack = (rack ?? new Rack()).Clone();
        return copy;
    }

    // Starting gear / tests: tunes a synth knob to a value, centring its window there
    public SynthPatch With(string knobId, float value) {
        synth.Request(knobId, value);
        return this;
    }

    public SynthPatch WithModules(params ModuleInstance[] modules) {
        foreach (var module in modules)
            rack.Insert(module, rack.DeviceCount);
        return this;
    }
}
