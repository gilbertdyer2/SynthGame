using System;
using System.Collections.Generic;
using UnityEngine;

// The gameplay side of each effect module, one function per effect. Every effect reads
// its knobs' live values (so LFOs move them) and transforms the hits produced so far.
// Effects that are linear in real audio (Delay, Chorus, Reverb) commute with each other;
// order matters around the non-linear ones (Distortion, Compressor) and the tone path
// (Distortion vs Filter), just like a real signal chain.
public static class RackEffects
{
    public static void ProcessHits(List<HitSpec> hits, DeviceSlot slot, SynthTuning tuning) {
        switch (slot.Kind) {
            case ModuleKind.Delay:      Delay(hits, slot, tuning); break;
            case ModuleKind.Distortion: Distortion(hits, slot); break;
            case ModuleKind.Chorus:     Chorus(hits, slot, tuning); break;
            case ModuleKind.Compressor: Compressor(hits, slot); break;
            case ModuleKind.Reverb:     Reverb(hits, slot); break;
        }
    }

    public static void ProcessTone(ref ToneState tone, DeviceSlot slot, SynthTuning tuning) {
        switch (slot.Kind) {
            case ModuleKind.Distortion: {
                float drive = slot.Live(KnobIds.Drive, 2.5f);
                float mix = slot.Live(KnobIds.Mix, 1f);
                KnobDef def = slot.defs[slot.IndexOf(KnobIds.Drive)];
                tone.harshness += tuning.distortionHarshness * mix * (0.5f + 0.5f * def.Fraction(drive));
                break;
            }
            case ModuleKind.Filter: {
                float cutoff = slot.Live(KnobIds.Cutoff, 1f);
                tone.harshness *= 1f - tuning.filterTaming * (1f - cutoff);
                tone.critBonus += tuning.filterResonanceCrit * slot.Live(KnobIds.Resonance, 0f);
                break;
            }
            case ModuleKind.Chorus:
                tone.harshness += tuning.chorusHarshness * slot.Live(KnobIds.Mix, 0f);
                break;
        }
        tone.harshness = Mathf.Clamp01(tone.harshness);
    }

    public static float SoftClip(float level, float drive) {
        if (drive <= 0f)
            return level;
        return (float)(Math.Tanh(drive * level) / Math.Tanh(drive));
    }

    // Echo r has level × mix × feedback^(r-1); repeats until too quiet to matter
    static void Delay(List<HitSpec> hits, DeviceSlot slot, SynthTuning tuning) {
        float time = slot.Live(KnobIds.Time, 0.18f);
        float feedback = slot.Live(KnobIds.Feedback, 0.4f);
        float mix = slot.Live(KnobIds.Mix, 0.6f);
        int dryCount = hits.Count;
        for (int i = 0; i < dryCount; i++) {
            HitSpec dry = hits[i];
            float level = dry.level * mix;
            for (int repeat = 1; repeat <= tuning.delayMaxRepeats && level >= tuning.delayMinLevel; repeat++) {
                HitSpec echo = dry;
                echo.level = level;
                echo.delay = dry.delay + time * repeat;
                echo.isEcho = true;
                hits.Add(echo);
                level *= feedback;
            }
        }
    }

    static void Distortion(List<HitSpec> hits, DeviceSlot slot) {
        float drive = slot.Live(KnobIds.Drive, 2.5f);
        float mix = slot.Live(KnobIds.Mix, 1f);
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            hit.level = Mathf.Lerp(hit.level, SoftClip(hit.level, drive), mix);
            hits[i] = hit;
        }
    }

    // Each hit becomes `voices` quieter notes fanned across the spread. Total strength grows
    // a little with mix, but each voice is weaker, which is what Distortion/Compressor after it lift.
    static void Chorus(List<HitSpec> hits, DeviceSlot slot, SynthTuning tuning) {
        int voices = Mathf.Max(1, Mathf.RoundToInt(slot.Live(KnobIds.Voices, 2f)));
        float spread = slot.Live(KnobIds.Spread, 12f);
        float mix = slot.Live(KnobIds.Mix, 0.5f);
        if (voices <= 1)
            return;
        float perVoice = (1f + mix * (voices - 1) * tuning.chorusVoiceShare) / voices;
        int count = hits.Count;
        for (int i = 0; i < count; i++) {
            HitSpec source = hits[i];
            for (int v = 0; v < voices; v++) {
                HitSpec voice = source;
                voice.level = source.level * perVoice;
                voice.angle = source.angle + (v - (voices - 1) * 0.5f) * spread;
                voice.isSplit = source.isSplit || v > 0;
                if (v == 0)
                    hits[i] = voice;
                else
                    hits.Add(voice);
            }
        }
    }

    // Levels above the threshold are squashed by the ratio, then everything is raised so a
    // full-level hit stays at full level: quiet hits come up, loud ones don't change
    static void Compressor(List<HitSpec> hits, DeviceSlot slot) {
        float threshold = slot.Live(KnobIds.Threshold, 0.5f);
        float ratio = Mathf.Max(1f, slot.Live(KnobIds.Ratio, 4f));
        float makeup = 1f / (threshold + (1f - threshold) / ratio);
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            float level = hit.level <= threshold ? hit.level : threshold + (hit.level - threshold) / ratio;
            hit.level = Mathf.Min(1f, level * makeup);
            hits[i] = hit;
        }
    }

    static void Reverb(List<HitSpec> hits, DeviceSlot slot) {
        float size = slot.Live(KnobIds.Size, 1.8f);
        float mix = slot.Live(KnobIds.Mix, 0.3f);
        for (int i = 0; i < hits.Count; i++) {
            HitSpec hit = hits[i];
            hit.zoneShare = 1f - (1f - hit.zoneShare) * (1f - mix);
            hit.zoneRadius = Mathf.Max(hit.zoneRadius, size);
            hits[i] = hit;
        }
    }
}
