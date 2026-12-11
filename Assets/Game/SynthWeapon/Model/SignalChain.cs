using System.Collections.Generic;

public struct HitSpec
{
    public EnvelopeEventType source;
    public float damageAtFullLevel;
    // Envelope level the hit was played at; modules can reshape it
    public float level;
    // Seconds to wait before firing (echoes)
    public float delay;
    public bool isEcho;
    // Extra voice split off by a Chorus (no flying voice of its own)
    public bool isSplit;
    // Degrees off the aim direction
    public float angle;
    // Share of the damage that goes into a lingering pool where the note lands (Reverb)
    public float zoneShare;
    public float zoneRadius;
    // Sub-oscillator shot (boss reward): weaker, heavier, short reach
    public bool isSub;
    // Share of the level a Distortion added (shown as its own damage number)
    public float liftShare;

    public float Damage => damageAtFullLevel * level;
}

// Tone as it flows down the chain: starts from the oscillators, effects reshape it in order
public struct ToneState
{
    public float harshness;
    public float critBonus;
    // Range multiplier from effects (Distortion shortens, a closed Filter lengthens)
    public float rangeScale;
}

// Runs hits and tone through the rack's devices after the synth, in order
public static class SignalChain
{
    public static void Process(List<HitSpec> hits, RackLayout layout, SynthTuning tuning) {
        if (layout == null)
            return;
        foreach (var slot in layout.PostSynth()) {
            if (slot.IsEffect)
                RackEffects.ProcessHits(hits, slot, tuning);
        }
    }

    // The sub-oscillator's shots only go through the first effect after the synth
    public static void ProcessFirst(List<HitSpec> hits, RackLayout layout, SynthTuning tuning) {
        DeviceSlot first = layout?.FirstEffect;
        if (first != null)
            RackEffects.ProcessHits(hits, first, tuning);
    }

    public static ToneState ProcessTone(ToneState tone, RackLayout layout, SynthTuning tuning) {
        if (layout == null)
            return tone;
        foreach (var slot in layout.PostSynth()) {
            if (slot.IsEffect)
                RackEffects.ProcessTone(ref tone, slot, tuning);
        }
        return tone;
    }
}
