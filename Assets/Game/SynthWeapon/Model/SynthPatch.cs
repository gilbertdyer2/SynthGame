using System;
using UnityEngine;

// The player's build. Everything that affects gameplay is notched; the sound-only
// settings at the bottom are continuous and free to tweak.
[Serializable]
public class SynthPatch
{
    public const int MaxNotch = 3;
    public const int ChainSlots = 2;

    [Tooltip("Fixed for a run, like a weapon aspect")]
    public EnvelopeShapeKind shape = EnvelopeShapeKind.Pluck;
    public Waveform waveform = Waveform.Sine;
    [Tooltip("Meta unlock: oscillator 2 plays its own waveform instead of doubling oscillator 1")]
    public bool layerHasOwnWaveform;
    public Waveform layerWaveform = Waveform.Saw;
    public DetuneNotch detune = DetuneNotch.Clean;

    [Header("Envelope notches")]
    [Range(0, MaxNotch)] public int attackNotch;
    [Range(0, MaxNotch)] public int decayNotch;
    [Range(0, MaxNotch)] public int sustainNotch;
    [Range(0, MaxNotch)] public int releaseNotch;

    [Header("Signal chain (in order)")]
    public SignalModule[] chain = new SignalModule[ChainSlots];

    [Header("Special")]
    public ModTarget modSlot = ModTarget.None;

    [Header("Sound only (no gameplay effect)")]
    [Range(50, 1000)] public float pitchHz = 330;
    [Range(0, 100)] public float pulseWidth = 50;

    public Waveform LayerWaveform => layerHasOwnWaveform ? layerWaveform : waveform;

    public int GetNotch(StageMask stage) {
        switch (stage) {
            case StageMask.Attack:  return attackNotch;
            case StageMask.Decay:   return decayNotch;
            case StageMask.Sustain: return sustainNotch;
            case StageMask.Release: return releaseNotch;
            default:                return 0;
        }
    }

    public void SetNotch(StageMask stage, int value) {
        value = Mathf.Clamp(value, 0, MaxNotch);
        switch (stage) {
            case StageMask.Attack:  attackNotch = value; break;
            case StageMask.Decay:   decayNotch = value; break;
            case StageMask.Sustain: sustainNotch = value; break;
            case StageMask.Release: releaseNotch = value; break;
        }
    }

    public SynthPatch Clone() {
        var copy = (SynthPatch)MemberwiseClone();
        copy.chain = (SignalModule[])(chain ?? new SignalModule[ChainSlots]).Clone();
        return copy;
    }
}
